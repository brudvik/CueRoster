/*
 * cueroster_master: equaliser, master volume and level meters on the mixed
 * output of an engine. See cueroster_master.h for the threading rules.
 *
 * The equaliser is deliberately simple, like the one on a small mixing desk:
 * a low shelf (100 Hz), a broad mid band (1 kHz) and a high shelf (8 kHz),
 * each -12 to +12 dB. It is meant to tame a boomy hall or dull speakers, not
 * to remix the music, so the bands and their width are fixed.
 */
#include "cueroster_master.h"

#include <math.h>

#if defined(_WIN32)
  #define CRA_API __declspec(dllexport)
#else
  #define CRA_API __attribute__((visibility("default")))
#endif

#define CRA_EQ_LOW_HZ   100.0
#define CRA_EQ_MID_HZ   1000.0
#define CRA_EQ_HIGH_HZ  8000.0
#define CRA_EQ_MID_Q    0.7       /* about two octaves wide */
#define CRA_EQ_SLOPE    1.0
#define CRA_EQ_MAX_DB   12.0

static double cra_clamp_db(double db)
{
    if (!(db == db)) return 0.0;  /* NaN */
    return db < -CRA_EQ_MAX_DB ? -CRA_EQ_MAX_DB : db > CRA_EQ_MAX_DB ? CRA_EQ_MAX_DB : db;
}

/* Makes or remakes the filters for the wanted gains; runs on the audio thread. */
static void cra_master_apply(cra_master* m)
{
    double low = cra_clamp_db(m->want_low), mid = cra_clamp_db(m->want_mid), high = cra_clamp_db(m->want_high);
    ma_loshelf2_config lc = ma_loshelf2_config_init(ma_format_f32, m->channels, m->sample_rate, low, CRA_EQ_SLOPE, CRA_EQ_LOW_HZ);
    ma_peak2_config mc = ma_peak2_config_init(ma_format_f32, m->channels, m->sample_rate, mid, CRA_EQ_MID_Q, CRA_EQ_MID_HZ);
    ma_hishelf2_config hc = ma_hishelf2_config_init(ma_format_f32, m->channels, m->sample_rate, high, CRA_EQ_SLOPE, CRA_EQ_HIGH_HZ);
    m->applied_version = m->want_version;
    m->flat = low == 0.0 && mid == 0.0 && high == 0.0;
    if (!m->filters_ready) {
        /* The first time only: the filters keep their state on later changes, so a change never clicks. */
        if (ma_loshelf2_init(&lc, NULL, &m->low) != MA_SUCCESS) return;
        if (ma_peak2_init(&mc, NULL, &m->mid) != MA_SUCCESS) { ma_loshelf2_uninit(&m->low, NULL); return; }
        if (ma_hishelf2_init(&hc, NULL, &m->high) != MA_SUCCESS) {
            ma_peak2_uninit(&m->mid, NULL);
            ma_loshelf2_uninit(&m->low, NULL);
            return;
        }
        m->filters_ready = 1;
        return;
    }

    ma_loshelf2_reinit(&lc, &m->low);
    ma_peak2_reinit(&mc, &m->mid);
    ma_hishelf2_reinit(&hc, &m->high);
}

void cra_master_prepare(ma_engine_config* config, cra_master* master)
{
    master->volume = 1.0f;
    config->onProcess = cra_master_process;
    config->pProcessUserData = master;
}

void cra_master_free(cra_master* master)
{
    if (!master->filters_ready) return;
    ma_hishelf2_uninit(&master->high, NULL);
    ma_peak2_uninit(&master->mid, NULL);
    ma_loshelf2_uninit(&master->low, NULL);
    master->filters_ready = 0;
}

void cra_master_start(cra_master* master, ma_uint32 channels, ma_uint32 sample_rate)
{
    master->sample_rate = sample_rate;
    master->want_version++;           /* the audio thread makes the filters at its next buffer */
    master->channels = channels;      /* last: from now on the callback runs */
}

void cra_master_process(void* user, float* frames, ma_uint64 frame_count)
{
    cra_master* m = (cra_master*)user;
    ma_uint32 channels, c;
    ma_uint64 i;
    float volume, peak[CRA_METER_CHANNELS] = { 0 }, energy[CRA_METER_CHANNELS] = { 0 };

    if (m == NULL || m->channels == 0 || frames == NULL) return;
    channels = m->channels;
    if (m->applied_version != m->want_version) cra_master_apply(m);
    if (m->filters_ready && !m->flat) {
        /* miniaudio's biquads read each frame before writing it, so in place is safe. */
        ma_loshelf2_process_pcm_frames(&m->low, frames, frames, frame_count);
        ma_peak2_process_pcm_frames(&m->mid, frames, frames, frame_count);
        ma_hishelf2_process_pcm_frames(&m->high, frames, frames, frame_count);
    }

    volume = m->volume;
    for (i = 0; i < frame_count; i++) {
        for (c = 0; c < channels; c++) {
            float* sample = &frames[i * channels + c];
            ma_uint32 meter = c < CRA_METER_CHANNELS ? c : CRA_METER_CHANNELS - 1;
            float level;
            if (volume != 1.0f) *sample *= volume;
            level = fabsf(*sample);
            if (level > peak[meter]) peak[meter] = level;
            if (c < CRA_METER_CHANNELS) energy[meter] += *sample * *sample;
        }
    }

    for (c = 0; c < CRA_METER_CHANNELS; c++) {
        ma_uint32 from = c < channels ? c : 0;     /* mono shows the same level on both meters */
        if (peak[from] > m->peak[c]) m->peak[c] = peak[from];
        m->energy[c] += energy[from];
    }
    m->frames += (ma_uint32)frame_count;
}

/*
 * Sets the equaliser in dB per band (clamped to +-12; 0 is flat). The audio
 * thread picks the change up at its next buffer.
 */
CRA_API int cra_engine_set_eq(cra_engine* engine, float low_db, float mid_db, float high_db)
{
    if (engine == NULL) return MA_INVALID_ARGS;
    engine->master.want_low = low_db;
    engine->master.want_mid = mid_db;
    engine->master.want_high = high_db;
    engine->master.want_version++;
    return MA_SUCCESS;
}

/* Sets the master volume: 1 is unchanged, 0 silent, at most 2 (+6 dB). */
CRA_API int cra_engine_set_master_volume(cra_engine* engine, float volume)
{
    if (engine == NULL || !(volume >= 0.0f)) return MA_INVALID_ARGS;
    engine->master.volume = volume > 2.0f ? 2.0f : volume;
    return MA_SUCCESS;
}

/*
 * Reads the levels since the last call, per meter (left, right): the sample
 * peak and the RMS, both 1.0 at full scale, and starts collecting again.
 */
CRA_API int cra_engine_levels(cra_engine* engine, float* out_peak, float* out_rms)
{
    cra_master* m;
    ma_uint32 frames, c;
    if (engine == NULL || out_peak == NULL || out_rms == NULL) return MA_INVALID_ARGS;
    m = &engine->master;
    frames = m->frames;
    for (c = 0; c < CRA_METER_CHANNELS; c++) {
        out_peak[c] = m->peak[c];
        out_rms[c] = frames > 0 ? sqrtf(m->energy[c] / (float)frames) : 0.0f;
        m->peak[c] = 0.0f;
        m->energy[c] = 0.0f;
    }
    m->frames = 0;
    return MA_SUCCESS;
}
