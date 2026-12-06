/*
 * cueroster_audio: a small, stable C interface over miniaudio for CueRoster.
 *
 * Why a wrapper instead of binding miniaudio directly from C#:
 * miniaudio's structs are large and their layout differs per platform and
 * build options. Here the structs stay inside C; C# only sees opaque handles
 * and plain numbers, so the .NET side never depends on struct layouts.
 *
 * All text is UTF-8. On Windows paths are converted to UTF-16 before opening,
 * so file names with characters such as "æøå" work everywhere.
 *
 * Every function returns 0 (MA_SUCCESS) on success or a negative miniaudio
 * result code, unless documented otherwise. Times are in milliseconds.
 */

#define MINIAUDIO_IMPLEMENTATION
#define MA_NO_ENCODING        /* playback only: no recording or encoding needed */
#include "miniaudio/miniaudio.h"
#include "cueroster_master.h"     /* equaliser, volume and meters; AAC through the OS */

#include <stdlib.h>
#include <string.h>

#if defined(_WIN32)
  #define CRA_API __declspec(dllexport)
  #include <windows.h>
#else
  #define CRA_API __attribute__((visibility("default")))
#endif

#define CRA_INVALID_ARGS MA_INVALID_ARGS
#define CRA_MAX_DEVICES  64

/* A sound streams from disk, or plays from `buffer` when the OS decoded it. */
typedef struct cra_sound
{
    ma_sound sound;
    ma_uint32 sample_rate;
    ma_audio_buffer buffer;
    cra_pcm pcm;
} cra_sound;

/* ---- helpers ------------------------------------------------------------ */

#if defined(_WIN32)
/* Converts UTF-8 to a newly allocated UTF-16 string; the caller frees it. */
static wchar_t* cra_to_wide(const char* utf8)
{
    int length = MultiByteToWideChar(CP_UTF8, 0, utf8, -1, NULL, 0);
    wchar_t* wide;
    if (length <= 0) return NULL;
    wide = (wchar_t*)malloc((size_t)length * sizeof(wchar_t));
    if (wide != NULL) MultiByteToWideChar(CP_UTF8, 0, utf8, -1, wide, length);
    return wide;
}
#endif

static ma_uint64 cra_frames_to_ms(ma_uint64 frames, ma_uint32 sample_rate)
{
    return sample_rate == 0 ? 0 : (frames * 1000) / sample_rate;
}

/* Enumerates playback devices into a caller-provided array. */
static ma_result cra_enumerate(ma_context* context, ma_device_info** infos, ma_uint32* count)
{
    ma_result result = ma_context_init(NULL, 0, NULL, context);
    if (result != MA_SUCCESS) return result;
    result = ma_context_get_devices(context, infos, count, NULL, NULL);
    if (result != MA_SUCCESS) ma_context_uninit(context);
    return result;
}

/* ---- devices ------------------------------------------------------------ */

/* Returns the number of playback devices, or a negative result code. */
CRA_API int cra_device_count(void)
{
    ma_context context;
    ma_device_info* infos;
    ma_uint32 count;
    ma_result result = cra_enumerate(&context, &infos, &count);
    if (result != MA_SUCCESS) return result;
    ma_context_uninit(&context);
    return (int)count;
}

/* Copies the name of playback device `index` into `buffer` (UTF-8, always
 * terminated). Returns 1 instead of MA_SUCCESS for the system default device. */
CRA_API int cra_device_name(int index, char* buffer, int buffer_size)
{
    ma_context context;
    ma_device_info* infos;
    ma_uint32 count;
    ma_result result;
    if (buffer == NULL || buffer_size <= 0 || index < 0) return CRA_INVALID_ARGS;
    result = cra_enumerate(&context, &infos, &count);
    if (result != MA_SUCCESS) return result;
    if ((ma_uint32)index >= count) { ma_context_uninit(&context); return CRA_INVALID_ARGS; }
    {
        /* miniaudio names are at most 255 bytes; pass a 256-byte buffer to avoid truncation. */
        size_t length = strlen(infos[index].name);
        if (length > (size_t)buffer_size - 1) length = (size_t)buffer_size - 1;
        memcpy(buffer, infos[index].name, length);
        buffer[length] = '\0';
        result = infos[index].isDefault ? 1 : MA_SUCCESS;
    }
    ma_context_uninit(&context);
    return result;
}

/* ---- engine ------------------------------------------------------------- */

/*
 * Creates an engine on playback device `device_index`, or on the system
 * default device when it is negative. Writes the handle to `out_engine`.
 */
CRA_API int cra_engine_create(int device_index, cra_engine** out_engine)
{
    ma_engine_config config = ma_engine_config_init();
    ma_context context;
    ma_device_info* infos = NULL;
    ma_uint32 count = 0;
    ma_device_id device_id;
    ma_result result;
    cra_engine* engine;

    if (out_engine == NULL) return CRA_INVALID_ARGS;
    *out_engine = NULL;

    if (device_index >= 0) {
        result = cra_enumerate(&context, &infos, &count);
        if (result != MA_SUCCESS) return result;
        if ((ma_uint32)device_index >= count) { ma_context_uninit(&context); return CRA_INVALID_ARGS; }
        device_id = infos[device_index].id;   /* copy: infos is freed with the context */
        ma_context_uninit(&context);
        config.pPlaybackDeviceID = &device_id;
    }

    engine = (cra_engine*)calloc(1, sizeof(cra_engine));
    if (engine == NULL) return MA_OUT_OF_MEMORY;
    cra_master_prepare(&config, &engine->master);
    result = ma_engine_init(&config, &engine->engine);
    if (result != MA_SUCCESS) { free(engine); return result; }
    cra_master_start(&engine->master, ma_engine_get_channels(&engine->engine), ma_engine_get_sample_rate(&engine->engine));

    *out_engine = engine;
    return MA_SUCCESS;
}

/* Stops all sound and releases the engine. Safe to call with NULL. */
CRA_API void cra_engine_destroy(cra_engine* engine)
{
    if (engine == NULL) return;
    ma_engine_uninit(&engine->engine);
    cra_master_free(&engine->master);
    free(engine);
}

/* 1 while the device runs; 0 once it stopped by itself, e.g. when unplugged. */
CRA_API int cra_engine_is_running(cra_engine* engine)
{
    return engine ? ma_device_get_state(ma_engine_get_device(&engine->engine)) == ma_device_state_started : 0;
}

/* ---- sounds ------------------------------------------------------------- */

/*
 * Loads a sound from a file, streamed from disk (music is long; streaming
 * keeps memory low and starts instantly). The sound starts stopped.
 */
CRA_API int cra_sound_load(cra_engine* engine, const char* path_utf8, cra_sound** out_sound)
{
    const ma_uint32 flags = MA_SOUND_FLAG_STREAM | MA_SOUND_FLAG_NO_SPATIALIZATION;
    ma_result result;
    cra_sound* sound;

    if (engine == NULL || path_utf8 == NULL || out_sound == NULL) return CRA_INVALID_ARGS;
    *out_sound = NULL;
    sound = (cra_sound*)calloc(1, sizeof(cra_sound));
    if (sound == NULL) return MA_OUT_OF_MEMORY;

#if defined(_WIN32)
    {
        wchar_t* wide = cra_to_wide(path_utf8);
        if (wide == NULL) { free(sound); return CRA_INVALID_ARGS; }
        result = ma_sound_init_from_file_w(&engine->engine, wide, flags, NULL, NULL, &sound->sound);
        free(wide);
    }
#else
    result = ma_sound_init_from_file(&engine->engine, path_utf8, flags, NULL, NULL, &sound->sound);
#endif
    /* Not a format miniaudio knows (such as AAC): try the OS decoders. */
    if (result != MA_SUCCESS)
        result = cra_os_sound_init(&engine->engine, path_utf8, flags, &sound->sound, &sound->buffer, &sound->pcm);
    if (result != MA_SUCCESS) { free(sound); return result; }

    result = ma_sound_get_data_format(&sound->sound, NULL, NULL, &sound->sample_rate, NULL, 0);
    if (result != MA_SUCCESS) { ma_sound_uninit(&sound->sound); free(sound); return result; }

    *out_sound = sound;
    return MA_SUCCESS;
}

/* Releases a sound. Safe to call with NULL. */
CRA_API void cra_sound_destroy(cra_sound* sound)
{
    if (sound == NULL) return;
    ma_sound_uninit(&sound->sound);
    if (sound->pcm.frames != NULL) {
        ma_audio_buffer_uninit(&sound->buffer);
        cra_pcm_free(&sound->pcm);
    }
    free(sound);
}

CRA_API int cra_sound_start(cra_sound* sound) { return sound ? ma_sound_start(&sound->sound) : CRA_INVALID_ARGS; }
CRA_API int cra_sound_stop(cra_sound* sound)  { return sound ? ma_sound_stop(&sound->sound) : CRA_INVALID_ARGS; }

/* Returns 1 while playing, 0 when stopped or paused. */
CRA_API int cra_sound_is_playing(cra_sound* sound) { return sound ? (int)ma_sound_is_playing(&sound->sound) : 0; }

/* Returns 1 when playback has reached the end of the file. */
CRA_API int cra_sound_at_end(cra_sound* sound) { return sound ? (int)ma_sound_at_end(&sound->sound) : 0; }

/* Moves the play position to `position_ms` from the start of the file. */
CRA_API int cra_sound_seek(cra_sound* sound, ma_uint64 position_ms)
{
    if (sound == NULL) return CRA_INVALID_ARGS;
    return ma_sound_seek_to_pcm_frame(&sound->sound, position_ms * sound->sample_rate / 1000);
}

/* Writes the current play position to `out_ms`. */
CRA_API int cra_sound_position(cra_sound* sound, ma_uint64* out_ms)
{
    ma_uint64 frames;
    ma_result result;
    if (sound == NULL || out_ms == NULL) return CRA_INVALID_ARGS;
    result = ma_sound_get_cursor_in_pcm_frames(&sound->sound, &frames);
    if (result == MA_SUCCESS) *out_ms = cra_frames_to_ms(frames, sound->sample_rate);
    return result;
}

/* Writes the total length of the file to `out_ms`. */
CRA_API int cra_sound_length(cra_sound* sound, ma_uint64* out_ms)
{
    ma_uint64 frames;
    ma_result result;
    if (sound == NULL || out_ms == NULL) return CRA_INVALID_ARGS;
    result = ma_sound_get_length_in_pcm_frames(&sound->sound, &frames);
    if (result == MA_SUCCESS) *out_ms = cra_frames_to_ms(frames, sound->sample_rate);
    return result;
}

/* Sets the volume immediately; 1.0 is unchanged, 0.0 is silent. */
CRA_API int cra_sound_set_volume(cra_sound* sound, float volume)
{
    if (sound == NULL) return CRA_INVALID_ARGS;
    ma_sound_set_volume(&sound->sound, volume);
    return MA_SUCCESS;
}

/* Fades from `from` (the current fade level when negative) to `volume`; the level multiplies the volume. */
CRA_API int cra_sound_fade(cra_sound* sound, float from, float volume, ma_uint64 duration_ms)
{
    if (sound == NULL) return CRA_INVALID_ARGS;
    ma_sound_set_fade_in_milliseconds(&sound->sound, from, volume, duration_ms);
    return MA_SUCCESS;
}

/* ---- probing ------------------------------------------------------------ */

/*
 * Reads the playing time of a file without opening an audio device, so
 * music can be imported on a computer without sound hardware (or in CI).
 */
CRA_API int cra_probe_length(const char* path_utf8, ma_uint64* out_ms)
{
    ma_decoder decoder;
    ma_uint64 frames;
    ma_result result;
    if (path_utf8 == NULL || out_ms == NULL) return CRA_INVALID_ARGS;

#if defined(_WIN32)
    {
        wchar_t* wide = cra_to_wide(path_utf8);
        if (wide == NULL) return CRA_INVALID_ARGS;
        result = ma_decoder_init_file_w(wide, NULL, &decoder);
        free(wide);
    }
#else
    result = ma_decoder_init_file(path_utf8, NULL, &decoder);
#endif
    if (result != MA_SUCCESS) return cra_os_length(path_utf8, out_ms);

    result = ma_decoder_get_length_in_pcm_frames(&decoder, &frames);
    if (result == MA_SUCCESS) *out_ms = cra_frames_to_ms(frames, decoder.outputSampleRate);
    ma_decoder_uninit(&decoder);
    return result;
}
