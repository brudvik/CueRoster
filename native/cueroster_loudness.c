/*
 * cueroster_loudness: measures how loud a music file is, so CueRoster can
 * play every team's music at the same loudness.
 *
 * The measure is integrated loudness per ITU-R BS.1770-4 / EBU R128, in LUFS:
 * the signal is K-weighted (a high shelf that models the head, and a high-pass
 * that ignores rumble), cut into 400 ms blocks overlapping by 75 %, and
 * averaged over the blocks that are not silence (absolute gate at -70 LUFS)
 * and not much quieter than the rest (relative gate 10 LU below). The sample
 * peak is measured too, so a quiet track is never raised until it clips.
 *
 * Files miniaudio cannot decode (AAC) are decoded with cueroster_osdecode.
 */
#include "cueroster_osdecode.h"

#include <math.h>
#include <stdlib.h>
#include <string.h>

#if defined(_WIN32)
  #define CRA_API __declspec(dllexport)
  #include <windows.h>
#else
  #define CRA_API __attribute__((visibility("default")))
#endif

#define CRA_LN_MAX_CHANNELS 8
#define CRA_LN_PI 3.14159265358979323846

/* A biquad filter section (direct form I), state per channel. */
typedef struct cra_biquad { double b0, b1, b2, a1, a2; double x1[CRA_LN_MAX_CHANNELS], x2[CRA_LN_MAX_CHANNELS], y1[CRA_LN_MAX_CHANNELS], y2[CRA_LN_MAX_CHANNELS]; } cra_biquad;

typedef struct cra_meter
{
    ma_uint32 channels;
    cra_biquad shelf, highpass;
    double weight[CRA_LN_MAX_CHANNELS];
    ma_uint64 step_frames;          /* 100 ms */
    ma_uint64 in_step;              /* frames in the current 100 ms step */
    double step_sum;                /* weighted energy of the current step */
    double recent[4];               /* the last four steps make a 400 ms block */
    ma_uint64 steps;
    double* blocks;                 /* mean energy of each 400 ms block */
    size_t block_count, block_capacity;
    double peak;
    ma_uint64 frames;               /* frames fed so far */
    ma_uint64 first_sound;          /* first frame above the silence level */
    ma_uint64 last_sound;           /* last frame above it */
    int heard;                      /* whether any frame was above it */
    int failed;
} cra_meter;

/* About -60 dBFS: quieter than this counts as silence at the start or end. */
#define CRA_LN_SILENCE 0.001

/* Filter coefficients for any sample rate, as derived in libebur128. */
static void cra_meter_init(cra_meter* m, ma_uint32 channels, ma_uint32 rate)
{
    double K, Vh, Vb, a0, f0, Q, G;
    ma_uint32 c;
    memset(m, 0, sizeof(*m));
    m->channels = channels > CRA_LN_MAX_CHANNELS ? CRA_LN_MAX_CHANNELS : channels;
    m->step_frames = rate / 10;

    f0 = 1681.974450955533; G = 3.999843853973347; Q = 0.7071752369554196;
    K = tan(CRA_LN_PI * f0 / rate);
    Vh = pow(10.0, G / 20.0);
    Vb = pow(Vh, 0.4996667741545416);
    a0 = 1.0 + K / Q + K * K;
    m->shelf.b0 = (Vh + Vb * K / Q + K * K) / a0;
    m->shelf.b1 = 2.0 * (K * K - Vh) / a0;
    m->shelf.b2 = (Vh - Vb * K / Q + K * K) / a0;
    m->shelf.a1 = 2.0 * (K * K - 1.0) / a0;
    m->shelf.a2 = (1.0 - K / Q + K * K) / a0;

    f0 = 38.13547087602444; Q = 0.5003270373238773;
    K = tan(CRA_LN_PI * f0 / rate);
    a0 = 1.0 + K / Q + K * K;
    m->highpass.b0 = 1.0; m->highpass.b1 = -2.0; m->highpass.b2 = 1.0;
    m->highpass.a1 = 2.0 * (K * K - 1.0) / a0;
    m->highpass.a2 = (1.0 - K / Q + K * K) / a0;

    /* In 5.1 (L R C LFE Ls Rs) the surrounds count 1.41 and the LFE not at all. */
    for (c = 0; c < m->channels; c++) m->weight[c] = 1.0;
    if (m->channels == 6) { m->weight[3] = 0.0; m->weight[4] = 1.41; m->weight[5] = 1.41; }
}

static double cra_biquad_run(cra_biquad* f, ma_uint32 c, double x)
{
    double y = f->b0 * x + f->b1 * f->x1[c] + f->b2 * f->x2[c] - f->a1 * f->y1[c] - f->a2 * f->y2[c];
    f->x2[c] = f->x1[c]; f->x1[c] = x;
    f->y2[c] = f->y1[c]; f->y1[c] = y;
    return y;
}

/* Feeds one frame of `channels` samples. */
static void cra_meter_frame(cra_meter* m, const float* frame, ma_uint32 channels)
{
    ma_uint32 c;
    int audible = 0;
    for (c = 0; c < m->channels && c < channels; c++) {
        double x = frame[c];
        double y = cra_biquad_run(&m->highpass, c, cra_biquad_run(&m->shelf, c, x));
        if (fabs(x) > m->peak) m->peak = fabs(x);
        if (fabs(x) > CRA_LN_SILENCE) audible = 1;
        m->step_sum += m->weight[c] * y * y;
    }

    if (audible) {
        if (!m->heard) { m->first_sound = m->frames; m->heard = 1; }
        m->last_sound = m->frames;
    }
    m->frames++;

    if (++m->in_step < m->step_frames) return;
    m->recent[m->steps % 4] = m->step_sum / (double)m->step_frames;
    m->steps++;
    m->in_step = 0;
    m->step_sum = 0.0;
    if (m->steps < 4) return;

    if (m->block_count == m->block_capacity) {
        size_t grown_capacity = m->block_capacity ? m->block_capacity * 2 : 1024;
        double* grown = (double*)realloc(m->blocks, grown_capacity * sizeof(double));
        if (grown == NULL) { m->failed = 1; return; }
        m->blocks = grown;
        m->block_capacity = grown_capacity;
    }
    m->blocks[m->block_count++] = (m->recent[0] + m->recent[1] + m->recent[2] + m->recent[3]) / 4.0;
}

static double cra_lufs(double energy) { return -0.691 + 10.0 * log10(energy); }

/* The gated mean; returns MA_INVALID_FILE when everything is silence. */
static ma_result cra_meter_result(const cra_meter* m, double* out_lufs)
{
    double sum = 0.0, threshold;
    size_t i, n = 0;
    const double absolute = pow(10.0, (-70.0 + 0.691) / 10.0);
    for (i = 0; i < m->block_count; i++) if (m->blocks[i] > absolute) { sum += m->blocks[i]; n++; }
    if (n == 0) return MA_INVALID_FILE;

    threshold = sum / (double)n * pow(10.0, -10.0 / 10.0);
    sum = 0.0; n = 0;
    for (i = 0; i < m->block_count; i++) {
        if (m->blocks[i] > absolute && m->blocks[i] > threshold) { sum += m->blocks[i]; n++; }
    }
    if (n == 0) return MA_INVALID_FILE;
    *out_lufs = cra_lufs(sum / (double)n);
    return MA_SUCCESS;
}

/* Feeds a whole file decoded by miniaudio. */
static ma_result cra_measure_decoder(const char* path_utf8, cra_meter* m)
{
    ma_decoder decoder;
    ma_decoder_config config = ma_decoder_config_init(ma_format_f32, 0, 0);
    float chunk[4096];
    ma_uint64 read, i;
    ma_result result;
#if defined(_WIN32)
    int length = MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, NULL, 0);
    wchar_t* wide = length > 0 ? (wchar_t*)malloc((size_t)length * sizeof(wchar_t)) : NULL;
    if (wide == NULL) return MA_INVALID_ARGS;
    MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, wide, length);
    result = ma_decoder_init_file_w(wide, &config, &decoder);
    free(wide);
#else
    result = ma_decoder_init_file(path_utf8, &config, &decoder);
#endif
    if (result != MA_SUCCESS) return result;
    /* A rate under 10 Hz would make the 100 ms step zero frames long. */
    if (decoder.outputChannels == 0 || decoder.outputChannels > 4096 || decoder.outputSampleRate < 10) {
        ma_decoder_uninit(&decoder);
        return MA_INVALID_FILE;
    }

    cra_meter_init(m, decoder.outputChannels, decoder.outputSampleRate);
    for (;;) {
        ma_uint64 want = (sizeof(chunk) / sizeof(chunk[0])) / decoder.outputChannels;
        result = ma_decoder_read_pcm_frames(&decoder, chunk, want, &read);
        for (i = 0; i < read; i++) cra_meter_frame(m, chunk + i * decoder.outputChannels, decoder.outputChannels);
        if (result != MA_SUCCESS || read < want) break;
    }
    ma_decoder_uninit(&decoder);
    return MA_SUCCESS;
}

/* Feeds a whole file decoded by the operating system (16-bit PCM). */
static ma_result cra_measure_os(const char* path_utf8, cra_meter* m)
{
    cra_pcm pcm;
    float frame[CRA_LN_MAX_CHANNELS];
    ma_uint64 i;
    ma_uint32 c, channels;
    ma_result result = cra_os_decode(path_utf8, &pcm);
    if (result != MA_SUCCESS) return result;
    if (pcm.channels == 0 || pcm.sample_rate < 10) { cra_pcm_free(&pcm); return MA_INVALID_FILE; }

    cra_meter_init(m, pcm.channels, pcm.sample_rate);
    channels = pcm.channels > CRA_LN_MAX_CHANNELS ? CRA_LN_MAX_CHANNELS : pcm.channels;
    for (i = 0; i < pcm.frame_count; i++) {
        for (c = 0; c < channels; c++) frame[c] = pcm.frames[i * pcm.channels + c] / 32768.0f;
        cra_meter_frame(m, frame, channels);
    }
    cra_pcm_free(&pcm);
    return MA_SUCCESS;
}

/*
 * Measures a file's integrated loudness in LUFS, its sample peak (1.0 = full
 * scale) and how many milliseconds are silent before the music starts and
 * after it ends. Fails with MA_INVALID_FILE for silence.
 */
CRA_API int cra_measure_loudness(const char* path_utf8, double* out_lufs, double* out_peak,
                                 ma_uint64* out_lead_ms, ma_uint64* out_tail_ms)
{
    cra_meter meter;
    ma_result result;
    ma_uint64 rate;
    if (path_utf8 == NULL || out_lufs == NULL || out_peak == NULL || out_lead_ms == NULL || out_tail_ms == NULL) {
        return MA_INVALID_ARGS;
    }

    result = cra_measure_decoder(path_utf8, &meter);
    if (result != MA_SUCCESS && result != MA_INVALID_ARGS) result = cra_measure_os(path_utf8, &meter);
    if (result != MA_SUCCESS) return result;

    result = meter.failed ? MA_OUT_OF_MEMORY : cra_meter_result(&meter, out_lufs);
    *out_peak = meter.peak;
    rate = meter.step_frames * 10;
    *out_lead_ms = rate > 0 && meter.heard ? meter.first_sound * 1000 / rate : 0;
    *out_tail_ms = rate > 0 && meter.heard ? (meter.frames - 1 - meter.last_sound) * 1000 / rate : 0;
    free(meter.blocks);
    return result;
}
