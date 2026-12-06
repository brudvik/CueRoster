/*
 * cueroster_waveform: an overview of a music file for the screen, the loudest
 * sample in each of a number of equal slices of the file. The player draws
 * it with the play position, so the operator sees where the music builds,
 * where it is quiet and how far it has come.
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

#define CRA_WF_MAX_BUCKETS 100000

/* Adds one frame's loudest sample to its slice. */
static void cra_wf_add(float* peaks, int buckets, ma_uint64 frame, ma_uint64 total, float level)
{
    ma_uint64 bucket = frame * (ma_uint64)buckets / total;
    if (bucket >= (ma_uint64)buckets) bucket = (ma_uint64)buckets - 1;
    if (level > peaks[bucket]) peaks[bucket] = level;
}

static ma_result cra_wf_decoder(const char* path_utf8, int buckets, float* peaks)
{
    ma_decoder decoder;
    ma_decoder_config config = ma_decoder_config_init(ma_format_f32, 0, 0);
    float chunk[4096];
    ma_uint64 total = 0, frame = 0, read, i;
    ma_uint32 c, channels;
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
    channels = decoder.outputChannels;
    /* The length is needed to know which slice a frame belongs to. */
    if (channels == 0 || channels > 4096 || ma_decoder_get_length_in_pcm_frames(&decoder, &total) != MA_SUCCESS || total == 0) {
        ma_decoder_uninit(&decoder);
        return MA_INVALID_FILE;
    }

    for (;;) {
        ma_uint64 want = (sizeof(chunk) / sizeof(chunk[0])) / channels;
        result = ma_decoder_read_pcm_frames(&decoder, chunk, want, &read);
        for (i = 0; i < read; i++, frame++) {
            float level = 0.0f;
            for (c = 0; c < channels; c++) {
                float sample = fabsf(chunk[i * channels + c]);
                if (sample > level) level = sample;
            }
            cra_wf_add(peaks, buckets, frame, total, level);
        }
        if (result != MA_SUCCESS || read < want) break;
    }
    ma_decoder_uninit(&decoder);
    return MA_SUCCESS;
}

static ma_result cra_wf_os(const char* path_utf8, int buckets, float* peaks)
{
    cra_pcm pcm;
    ma_uint64 i;
    ma_uint32 c;
    ma_result result = cra_os_decode(path_utf8, &pcm);
    if (result != MA_SUCCESS) return result;
    if (pcm.channels == 0 || pcm.frame_count == 0) { cra_pcm_free(&pcm); return MA_INVALID_FILE; }
    for (i = 0; i < pcm.frame_count; i++) {
        float level = 0.0f;
        for (c = 0; c < pcm.channels; c++) {
            float sample = fabsf(pcm.frames[i * pcm.channels + c] / 32768.0f);
            if (sample > level) level = sample;
        }
        cra_wf_add(peaks, buckets, i, pcm.frame_count, level);
    }
    cra_pcm_free(&pcm);
    return MA_SUCCESS;
}

/*
 * Fills `out_peaks` with `buckets` values (1.0 = full scale), the loudest
 * sample of each slice of the file. Slow: it decodes the whole file.
 */
CRA_API int cra_waveform(const char* path_utf8, int buckets, float* out_peaks)
{
    ma_result result;
    if (path_utf8 == NULL || out_peaks == NULL || buckets <= 0 || buckets > CRA_WF_MAX_BUCKETS) return MA_INVALID_ARGS;
    memset(out_peaks, 0, (size_t)buckets * sizeof(float));
    result = cra_wf_decoder(path_utf8, buckets, out_peaks);
    if (result != MA_SUCCESS && result != MA_INVALID_ARGS) {
        memset(out_peaks, 0, (size_t)buckets * sizeof(float));
        result = cra_wf_os(path_utf8, buckets, out_peaks);
    }
    return result;
}
