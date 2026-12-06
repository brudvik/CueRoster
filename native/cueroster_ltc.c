/*
 * cueroster_ltc: SMPTE linear timecode (LTC) made live as sound, for lighting
 * desks that run their own cue list on time. It plays on its own engine
 * (best on a sound output used for nothing else) as an endless mono source.
 *
 * Each frame is 80 bits: hours, minutes, seconds and frames in BCD, then a
 * fixed sync word. Bits are sent biphase mark: the level flips at the start
 * of every bit, and once more in the middle of a 1. A soft edge (a one-pole
 * filter) keeps the square wave from ringing in the interface.
 *
 * The UI thread sets the position and whether it runs; the audio thread
 * takes a new setting at the next buffer. The setting is one 64-bit word
 * (version, running, frame) swapped atomically, so the audio thread can never
 * see half of it, on any processor. Stopped, it sends silence: a desk stops too.
 */
#include "cueroster_master.h"

#include <math.h>
#include <stdlib.h>
#include <string.h>

#if defined(_WIN32)
  #define CRA_API __declspec(dllexport)
#else
  #define CRA_API __attribute__((visibility("default")))
#endif

#define CRA_LTC_BITS 80

/* Atomic 64-bit store and load, full barriers (Interlocked on MSVC, __atomic elsewhere). */
#if defined(_MSC_VER)
  #include <intrin.h>
  #define CRA_STORE64(p, v) (void)_InterlockedExchange64((volatile __int64*)(p), (__int64)(v))
  #define CRA_LOAD64(p) ((ma_uint64)_InterlockedCompareExchange64((volatile __int64*)(p), 0, 0))
#else
  #define CRA_STORE64(p, v) __atomic_store_n((p), (v), __ATOMIC_SEQ_CST)
  #define CRA_LOAD64(p) __atomic_load_n((p), __ATOMIC_SEQ_CST)
#endif

/* The setting word: version in the top 32 bits, running in bit 31, the frame below (24 h at 30 fps fits in 22 bits). */
#define CRA_LTC_FRAME_MASK 0x7FFFFFFFull

typedef struct cra_ltc
{
    ma_data_source_base base;     /* first: miniaudio treats the struct as a data source */
    ma_sound sound;
    int sound_ready;
    ma_uint32 sample_rate;
    int fps;
    float level;

    /* Written by the UI thread, taken by the audio thread when it changes. */
    ma_uint64 want;
    ma_uint32 set_count;          /* the UI thread's own count, the next version */

    /* The audio thread's own state. */
    ma_uint64 taken;
    int running;
    ma_uint64 frame;              /* the frame being sent, counted from 00:00:00:00 */
    unsigned char bits[CRA_LTC_BITS];
    double bit_pos;               /* how far into the frame, in bits */
    float polarity;
    float edge;                   /* the filtered output */
} cra_ltc;

/* Writes `value` into `count` bits from `first`, least significant first. */
static void cra_ltc_put(unsigned char* bits, int first, int count, int value)
{
    int i;
    for (i = 0; i < count; i++) bits[first + i] = (unsigned char)((value >> i) & 1);
}

/* Fills the 80 bits of frame `frame_count` (wrapping at 24 hours). */
static void cra_ltc_fill(int fps, ma_uint64 frame_count, unsigned char* bits)
{
    static const unsigned char sync[16] = { 0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 1 };
    ma_uint64 total = frame_count % ((ma_uint64)24 * 3600 * (ma_uint64)fps);
    int f = (int)(total % (ma_uint64)fps);
    int seconds = (int)(total / (ma_uint64)fps);
    int s = seconds % 60, m = (seconds / 60) % 60, h = seconds / 3600;
    int i, ones = 0, polarity_bit = fps == 25 ? 59 : 27;

    memset(bits, 0, CRA_LTC_BITS);
    cra_ltc_put(bits, 0, 4, f % 10);  cra_ltc_put(bits, 8, 2, f / 10);
    cra_ltc_put(bits, 16, 4, s % 10); cra_ltc_put(bits, 24, 3, s / 10);
    cra_ltc_put(bits, 32, 4, m % 10); cra_ltc_put(bits, 40, 3, m / 10);
    cra_ltc_put(bits, 48, 4, h % 10); cra_ltc_put(bits, 56, 2, h / 10);
    memcpy(bits + 64, sync, sizeof sync);

    /* An even number of ones makes every frame start on the same level. */
    for (i = 0; i < CRA_LTC_BITS; i++) ones += bits[i];
    if (ones % 2 != 0) bits[polarity_bit] = 1;
}

static ma_result cra_ltc_read(ma_data_source* source, void* out, ma_uint64 frame_count, ma_uint64* frames_read)
{
    cra_ltc* ltc = (cra_ltc*)source;
    float* samples = (float*)out;
    double step = (double)CRA_LTC_BITS * ltc->fps / ltc->sample_rate;   /* bits per sample */
    float smoothing = 1.0f - expf(-1.0f / (15e-6f * (float)ltc->sample_rate));   /* about a 30 µs edge */
    ma_uint64 i;

    ma_uint64 want = CRA_LOAD64(&ltc->want);
    if (want != ltc->taken) {
        ltc->taken = want;
        ltc->running = (int)((want >> 31) & 1u);
        ltc->frame = want & CRA_LTC_FRAME_MASK;
        ltc->bit_pos = 0.0;
        ltc->polarity = 1.0f;
        cra_ltc_fill(ltc->fps, ltc->frame, ltc->bits);
    }

    for (i = 0; i < frame_count; i++) {
        float target = 0.0f;
        if (ltc->running) {
            double before = ltc->bit_pos;
            ltc->bit_pos += step;
            if (ltc->bit_pos >= CRA_LTC_BITS) {
                ltc->bit_pos -= CRA_LTC_BITS;
                ltc->frame++;
                cra_ltc_fill(ltc->fps, ltc->frame, ltc->bits);
                ltc->polarity = -ltc->polarity;           /* the start of bit 0 */
            } else if ((int)ltc->bit_pos != (int)before) {
                ltc->polarity = -ltc->polarity;           /* the start of a bit */
            } else if (ltc->bits[(int)ltc->bit_pos] && before - floor(before) < 0.5 && ltc->bit_pos - floor(ltc->bit_pos) >= 0.5) {
                ltc->polarity = -ltc->polarity;           /* the middle of a 1 */
            }
            target = ltc->polarity * ltc->level;
        }
        ltc->edge += (target - ltc->edge) * smoothing;
        samples[i] = ltc->edge;
    }

    if (frames_read != NULL) *frames_read = frame_count;
    return MA_SUCCESS;
}

static ma_result cra_ltc_seek(ma_data_source* source, ma_uint64 frame) { (void)source; (void)frame; return MA_SUCCESS; }

static ma_result cra_ltc_format(ma_data_source* source, ma_format* format, ma_uint32* channels, ma_uint32* rate, ma_channel* map, size_t map_cap)
{
    cra_ltc* ltc = (cra_ltc*)source;
    *format = ma_format_f32;
    *channels = 1;
    *rate = ltc->sample_rate;
    if (map != NULL && map_cap > 0) map[0] = MA_CHANNEL_MONO;
    return MA_SUCCESS;
}

static ma_result cra_ltc_cursor(ma_data_source* source, ma_uint64* cursor) { (void)source; *cursor = 0; return MA_SUCCESS; }

/* Endless: no length. */
static ma_result cra_ltc_length(ma_data_source* source, ma_uint64* length) { (void)source; *length = 0; return MA_NOT_IMPLEMENTED; }

static ma_data_source_vtable cra_ltc_vtable = { cra_ltc_read, cra_ltc_seek, cra_ltc_format, cra_ltc_cursor, cra_ltc_length, NULL, 0 };

/*
 * Starts timecode on `engine` at `fps` (24, 25 or 30) and `level` (0–1),
 * stopped (silent) until cra_ltc_set. Writes the handle to `out_ltc`.
 */
CRA_API int cra_ltc_create(cra_engine* engine, int fps, float level, cra_ltc** out_ltc)
{
    ma_data_source_config config = ma_data_source_config_init();
    ma_result result;
    cra_ltc* ltc;

    if (engine == NULL || out_ltc == NULL || (fps != 24 && fps != 25 && fps != 30) || !(level > 0.0f && level <= 1.0f)) return MA_INVALID_ARGS;
    *out_ltc = NULL;
    ltc = (cra_ltc*)calloc(1, sizeof(cra_ltc));
    if (ltc == NULL) return MA_OUT_OF_MEMORY;
    ltc->fps = fps;
    ltc->level = level;
    ltc->sample_rate = ma_engine_get_sample_rate(&engine->engine);
    ltc->polarity = 1.0f;

    config.vtable = &cra_ltc_vtable;
    result = ma_data_source_init(&config, &ltc->base);
    if (result == MA_SUCCESS) result = ma_sound_init_from_data_source(&engine->engine, &ltc->base, MA_SOUND_FLAG_NO_SPATIALIZATION, NULL, &ltc->sound);
    if (result == MA_SUCCESS) { ltc->sound_ready = 1; result = ma_sound_start(&ltc->sound); }
    if (result != MA_SUCCESS) {
        if (ltc->sound_ready) ma_sound_uninit(&ltc->sound);
        ma_data_source_uninit(&ltc->base);
        free(ltc);
        return result;
    }

    *out_ltc = ltc;
    return MA_SUCCESS;
}

/* Runs from frame `frame` (counted from 00:00:00:00), or stops when `running` is 0. */
CRA_API int cra_ltc_set(cra_ltc* ltc, int running, ma_uint64 frame)
{
    if (ltc == NULL) return MA_INVALID_ARGS;
    ltc->set_count++;             /* a new version, so the same frame set again restarts from it */
    CRA_STORE64(&ltc->want, ((ma_uint64)ltc->set_count << 32) | ((ma_uint64)(running != 0) << 31) | (frame & CRA_LTC_FRAME_MASK));
    return MA_SUCCESS;
}

/* Stops timecode and releases it. Safe with NULL. Destroy it before its engine. */
CRA_API void cra_ltc_destroy(cra_ltc* ltc)
{
    if (ltc == NULL) return;
    ma_sound_uninit(&ltc->sound);
    ma_data_source_uninit(&ltc->base);
    free(ltc);
}

/* Writes the 80 bits of a frame to `out_bits` (one per byte), so tests can check the layout. */
CRA_API int cra_ltc_frame_bits(int fps, int hours, int minutes, int seconds, int frames, unsigned char* out_bits)
{
    if (out_bits == NULL || (fps != 24 && fps != 25 && fps != 30)) return MA_INVALID_ARGS;
    cra_ltc_fill(fps, ((ma_uint64)hours * 3600 + (ma_uint64)minutes * 60 + (ma_uint64)seconds) * (ma_uint64)fps + (ma_uint64)frames, out_bits);
    return MA_SUCCESS;
}
