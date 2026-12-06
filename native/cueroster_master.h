/*
 * cueroster_master: the master bus of an engine, run on the audio thread
 * after miniaudio has mixed every sound: a three-band equaliser for the
 * hall's speakers, a master volume, and level meters for the screen.
 */
#ifndef CUEROSTER_MASTER_H
#define CUEROSTER_MASTER_H

#include "cueroster_osdecode.h"   /* miniaudio, with the same build options */

#define CRA_METER_CHANNELS 2

typedef struct cra_master
{
    ma_uint32 channels;           /* 0 until the engine is ready: the callback then does nothing */
    ma_uint32 sample_rate;
    ma_loshelf2 low;
    ma_peak2 mid;
    ma_hishelf2 high;
    int filters_ready;
    int flat;                     /* all bands at 0 dB: the filters are skipped */
    int applied_version;          /* the settings version the filters were made for */

    /*
     * Written by the UI thread, read by the audio thread. A float or int is
     * written in one go on every platform CueRoster runs on; the worst a race
     * can do is apply new settings one buffer (a few ms) late, which no one
     * hears. A lock would risk a glitch on the audio thread instead.
     */
    volatile float want_low, want_mid, want_high;
    volatile int want_version;
    volatile float volume;

    /* Collected by the audio thread since the UI last read them. */
    volatile float peak[CRA_METER_CHANNELS];
    volatile float energy[CRA_METER_CHANNELS];
    volatile ma_uint32 frames;
} cra_master;

typedef struct cra_engine { ma_engine engine; cra_master master; } cra_engine;

/* The ma_engine onProcess callback: equaliser, volume, meters. */
void cra_master_process(void* user, float* frames, ma_uint64 frame_count);

/* Hooks the bus into an engine's config before the engine starts; volume 1, flat. */
void cra_master_prepare(ma_engine_config* config, cra_master* master);

/* Starts the bus once the engine's format is known. */
void cra_master_start(cra_master* master, ma_uint32 channels, ma_uint32 sample_rate);

/* Releases the filters, after the engine has stopped. */
void cra_master_free(cra_master* master);

#endif
