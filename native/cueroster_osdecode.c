/*
 * cueroster_osdecode: see cueroster_osdecode.h for what and why.
 * One implementation per operating system, chosen at compile time.
 */
#include "cueroster_osdecode.h"

#include <stdlib.h>
#include <string.h>

#if defined(_WIN32) || defined(__APPLE__)   /* Linux decodes nothing here */

/* At most 2 GB of PCM (over three hours of stereo): files come from other
 * computers, and their headers may claim any length. */
#define CRA_PCM_MAX_BYTES ((ma_uint64)2 << 30)
#define CRA_MIN(a, b) ((a) < (b) ? (a) : (b))
#define CRA_PCM_HEADER_FRAMES(rate) ((ma_uint64)(rate) * 60 * 30)  /* trust a header up to 30 min */

/* Grows `pcm` to hold at least `frames` frames, within CRA_PCM_MAX_BYTES. */
static ma_result cra_pcm_reserve(cra_pcm* pcm, ma_uint64* capacity, ma_uint64 frames)
{
    ma_int16* grown;
    ma_uint64 wanted = *capacity;
    ma_uint64 limit = CRA_PCM_MAX_BYTES / ((ma_uint64)pcm->channels * sizeof(ma_int16));
    if (frames <= *capacity) return MA_SUCCESS;
    if (frames > limit) return MA_OUT_OF_MEMORY;
    while (wanted < frames) wanted = wanted < 4096 ? 4096 : (wanted > limit / 2 ? limit : wanted * 2);
    grown = (ma_int16*)realloc(pcm->frames, (size_t)(wanted * pcm->channels * sizeof(ma_int16)));
    if (grown == NULL) return MA_OUT_OF_MEMORY;
    pcm->frames = grown;
    *capacity = wanted;
    return MA_SUCCESS;
}

#endif

void cra_pcm_free(cra_pcm* pcm)
{
    if (pcm == NULL) return;
    free(pcm->frames);
    memset(pcm, 0, sizeof(*pcm));
}

#if defined(_WIN32)
/* ---- Windows: Media Foundation source reader --------------------------- */
#define COBJMACROS
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#pragma comment(lib, "mfplat.lib")
#pragma comment(lib, "mfreadwrite.lib")
#pragma comment(lib, "mfuuid.lib")
#pragma comment(lib, "ole32.lib")

#define CRA_AUDIO_STREAM ((DWORD)MF_SOURCE_READER_FIRST_AUDIO_STREAM)

/* COM and Media Foundation for the current call; undone by cra_mf_end. */
typedef struct cra_mf { IMFSourceReader* reader; BOOL com; BOOL mf; } cra_mf;

static void cra_mf_end(cra_mf* mf)
{
    if (mf->reader) IMFSourceReader_Release(mf->reader);
    if (mf->mf) MFShutdown();
    /* Only undo COM if this call started it: the thread may already use it. */
    if (mf->com) CoUninitialize();
}

/* Opens a reader that delivers interleaved 16-bit PCM from the first audio stream. */
static ma_result cra_mf_open(const char* path_utf8, cra_mf* mf, cra_pcm* format, LONGLONG* duration)
{
    IMFMediaType* type = NULL;
    PROPVARIANT value;
    wchar_t* wide;
    int length;
    HRESULT hr;

    memset(mf, 0, sizeof(*mf));
    hr = CoInitializeEx(NULL, COINIT_MULTITHREADED);
    mf->com = SUCCEEDED(hr);                       /* RPC_E_CHANGED_MODE: COM is already up */
    if (FAILED(MFStartup(MF_VERSION, MFSTARTUP_LITE))) { cra_mf_end(mf); return MA_ERROR; }
    mf->mf = TRUE;

    length = MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, NULL, 0);
    wide = length > 0 ? (wchar_t*)malloc((size_t)length * sizeof(wchar_t)) : NULL;
    if (wide == NULL) { cra_mf_end(mf); return MA_INVALID_ARGS; }
    MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, wide, length);
    hr = MFCreateSourceReaderFromURL(wide, NULL, &mf->reader);
    free(wide);
    if (FAILED(hr)) { cra_mf_end(mf); return MA_INVALID_FILE; }

    /* Ask for PCM; Media Foundation inserts the decoder. */
    hr = IMFSourceReader_SetStreamSelection(mf->reader, (DWORD)MF_SOURCE_READER_ALL_STREAMS, FALSE);
    if (SUCCEEDED(hr)) hr = IMFSourceReader_SetStreamSelection(mf->reader, CRA_AUDIO_STREAM, TRUE);
    if (SUCCEEDED(hr)) hr = MFCreateMediaType(&type);
    if (SUCCEEDED(hr)) hr = IMFMediaType_SetGUID(type, &MF_MT_MAJOR_TYPE, &MFMediaType_Audio);
    if (SUCCEEDED(hr)) hr = IMFMediaType_SetGUID(type, &MF_MT_SUBTYPE, &MFAudioFormat_PCM);
    if (SUCCEEDED(hr)) hr = IMFMediaType_SetUINT32(type, &MF_MT_AUDIO_BITS_PER_SAMPLE, 16);
    if (SUCCEEDED(hr)) hr = IMFSourceReader_SetCurrentMediaType(mf->reader, CRA_AUDIO_STREAM, NULL, type);
    if (type) { IMFMediaType_Release(type); type = NULL; }
    if (SUCCEEDED(hr)) hr = IMFSourceReader_GetCurrentMediaType(mf->reader, CRA_AUDIO_STREAM, &type);
    if (SUCCEEDED(hr)) hr = IMFMediaType_GetUINT32(type, &MF_MT_AUDIO_NUM_CHANNELS, &format->channels);
    if (SUCCEEDED(hr)) hr = IMFMediaType_GetUINT32(type, &MF_MT_AUDIO_SAMPLES_PER_SECOND, &format->sample_rate);
    if (type) IMFMediaType_Release(type);
    if (FAILED(hr) || format->channels == 0 || format->sample_rate == 0) { cra_mf_end(mf); return MA_INVALID_FILE; }

    /* The duration is in 100-nanosecond units. */
    PropVariantInit(&value);
    *duration = 0;
    if (SUCCEEDED(IMFSourceReader_GetPresentationAttribute(
            mf->reader, (DWORD)MF_SOURCE_READER_MEDIASOURCE, &MF_PD_DURATION, &value))) {
        *duration = (LONGLONG)value.uhVal.QuadPart;
    }
    PropVariantClear(&value);
    return MA_SUCCESS;
}

ma_result cra_os_length(const char* path_utf8, ma_uint64* out_ms)
{
    cra_mf mf;
    cra_pcm format = { 0 };
    LONGLONG duration;
    ma_result result;
    if (path_utf8 == NULL || out_ms == NULL) return MA_INVALID_ARGS;
    result = cra_mf_open(path_utf8, &mf, &format, &duration);
    if (result != MA_SUCCESS) return result;
    cra_mf_end(&mf);
    if (duration <= 0) return MA_INVALID_FILE;
    *out_ms = (ma_uint64)(duration / 10000);
    return MA_SUCCESS;
}

ma_result cra_os_decode(const char* path_utf8, cra_pcm* out)
{
    cra_mf mf;
    LONGLONG duration;
    ma_uint64 capacity = 0;
    ma_result result;
    if (path_utf8 == NULL || out == NULL) return MA_INVALID_ARGS;
    memset(out, 0, sizeof(*out));
    result = cra_mf_open(path_utf8, &mf, out, &duration);
    if (result != MA_SUCCESS) return result;

    /* Reserve the expected size up front (plus a little) to avoid copying. */
    result = cra_pcm_reserve(out, &capacity,
        CRA_MIN((ma_uint64)(duration / 10000) * out->sample_rate / 1000, CRA_PCM_HEADER_FRAMES(out->sample_rate)) + 4096);
    while (result == MA_SUCCESS) {
        IMFSample* sample = NULL;
        IMFMediaBuffer* buffer = NULL;
        DWORD flags = 0, bytes = 0;
        BYTE* data = NULL;
        if (FAILED(IMFSourceReader_ReadSample(mf.reader, CRA_AUDIO_STREAM, 0, NULL, &flags, NULL, &sample))) {
            result = MA_ERROR; break;
        }
        if (sample == NULL) { if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break; continue; }
        if (SUCCEEDED(IMFSample_ConvertToContiguousBuffer(sample, &buffer))
            && SUCCEEDED(IMFMediaBuffer_Lock(buffer, &data, NULL, &bytes))) {
            ma_uint64 frames = bytes / (out->channels * sizeof(ma_int16));
            result = cra_pcm_reserve(out, &capacity, out->frame_count + frames);
            if (result == MA_SUCCESS) {
                memcpy(out->frames + out->frame_count * out->channels, data, (size_t)(frames * out->channels * sizeof(ma_int16)));
                out->frame_count += frames;
            }
            IMFMediaBuffer_Unlock(buffer);
        }
        if (buffer) IMFMediaBuffer_Release(buffer);
        IMFSample_Release(sample);
        if (flags & MF_SOURCE_READERF_ENDOFSTREAM) break;
    }

    cra_mf_end(&mf);
    if (result == MA_SUCCESS && out->frame_count == 0) result = MA_INVALID_FILE;
    if (result != MA_SUCCESS) cra_pcm_free(out);
    return result;
}

#elif defined(__APPLE__)
/* ---- macOS: Audio Toolbox extended audio file -------------------------- */
#include <AudioToolbox/AudioToolbox.h>

/* Opens the file and sets the client format to interleaved 16-bit PCM. */
static ma_result cra_at_open(const char* path_utf8, ExtAudioFileRef* file, cra_pcm* format, SInt64* frames)
{
    AudioStreamBasicDescription source, client;
    UInt32 size = sizeof(source);
    CFURLRef url = CFURLCreateFromFileSystemRepresentation(
        NULL, (const UInt8*)path_utf8, (CFIndex)strlen(path_utf8), false);
    OSStatus status;
    if (url == NULL) return MA_INVALID_ARGS;
    status = ExtAudioFileOpenURL(url, file);
    CFRelease(url);
    if (status != noErr) return MA_INVALID_FILE;

    status = ExtAudioFileGetProperty(*file, kExtAudioFileProperty_FileDataFormat, &size, &source);
    size = sizeof(*frames);
    if (status == noErr) status = ExtAudioFileGetProperty(*file, kExtAudioFileProperty_FileLengthFrames, &size, frames);
    if (status != noErr || source.mChannelsPerFrame == 0) { ExtAudioFileDispose(*file); return MA_INVALID_FILE; }

    memset(&client, 0, sizeof(client));
    client.mSampleRate = source.mSampleRate;
    client.mFormatID = kAudioFormatLinearPCM;
    client.mFormatFlags = kAudioFormatFlagIsSignedInteger | kAudioFormatFlagIsPacked;
    client.mBitsPerChannel = 16;
    client.mChannelsPerFrame = source.mChannelsPerFrame;
    client.mFramesPerPacket = 1;
    client.mBytesPerFrame = client.mBytesPerPacket = 2 * source.mChannelsPerFrame;
    status = ExtAudioFileSetProperty(*file, kExtAudioFileProperty_ClientDataFormat, sizeof(client), &client);
    if (status != noErr) { ExtAudioFileDispose(*file); return MA_INVALID_FILE; }

    format->channels = source.mChannelsPerFrame;
    format->sample_rate = (ma_uint32)source.mSampleRate;
    if (format->channels == 0 || format->sample_rate == 0) { ExtAudioFileDispose(*file); return MA_INVALID_FILE; }
    return MA_SUCCESS;
}

ma_result cra_os_length(const char* path_utf8, ma_uint64* out_ms)
{
    ExtAudioFileRef file;
    cra_pcm format = { 0 };
    SInt64 frames = 0;
    ma_result result;
    if (path_utf8 == NULL || out_ms == NULL) return MA_INVALID_ARGS;
    result = cra_at_open(path_utf8, &file, &format, &frames);
    if (result != MA_SUCCESS) return result;
    ExtAudioFileDispose(file);
    if (frames <= 0) return MA_INVALID_FILE;
    *out_ms = (ma_uint64)frames * 1000 / format.sample_rate;
    return MA_SUCCESS;
}

ma_result cra_os_decode(const char* path_utf8, cra_pcm* out)
{
    ExtAudioFileRef file;
    SInt64 frames = 0;
    ma_uint64 capacity = 0;
    ma_result result;
    if (path_utf8 == NULL || out == NULL) return MA_INVALID_ARGS;
    memset(out, 0, sizeof(*out));
    result = cra_at_open(path_utf8, &file, out, &frames);
    if (result != MA_SUCCESS) return result;

    result = cra_pcm_reserve(out, &capacity, CRA_MIN((ma_uint64)frames, CRA_PCM_HEADER_FRAMES(out->sample_rate)) + 4096);
    while (result == MA_SUCCESS) {
        AudioBufferList list;
        UInt32 count = 4096;
        result = cra_pcm_reserve(out, &capacity, out->frame_count + count);
        if (result != MA_SUCCESS) break;
        list.mNumberBuffers = 1;
        list.mBuffers[0].mNumberChannels = out->channels;
        list.mBuffers[0].mDataByteSize = count * out->channels * (UInt32)sizeof(ma_int16);
        list.mBuffers[0].mData = out->frames + out->frame_count * out->channels;
        if (ExtAudioFileRead(file, &count, &list) != noErr) { result = MA_ERROR; break; }
        if (count == 0) break;
        out->frame_count += count;
    }

    ExtAudioFileDispose(file);
    if (result == MA_SUCCESS && out->frame_count == 0) result = MA_INVALID_FILE;
    if (result != MA_SUCCESS) cra_pcm_free(out);
    return result;
}

#else
/* ---- elsewhere: no built-in decoder; the .NET side falls back to ffmpeg -- */
ma_result cra_os_length(const char* path_utf8, ma_uint64* out_ms)
{
    (void)path_utf8; (void)out_ms;
    return MA_NOT_IMPLEMENTED;
}

ma_result cra_os_decode(const char* path_utf8, cra_pcm* out)
{
    (void)path_utf8;
    if (out != NULL) memset(out, 0, sizeof(*out));
    return MA_NOT_IMPLEMENTED;
}
#endif

ma_result cra_os_sound_init(ma_engine* engine, const char* path_utf8, ma_uint32 flags,
                            ma_sound* sound, ma_audio_buffer* buffer, cra_pcm* pcm)
{
    ma_audio_buffer_config config;
    ma_result result = cra_os_decode(path_utf8, pcm);
    if (result != MA_SUCCESS) return result;

    /* The buffer refers to the decoded frames without copying them. */
    config = ma_audio_buffer_config_init(ma_format_s16, pcm->channels, pcm->frame_count, pcm->frames, NULL);
    config.sampleRate = pcm->sample_rate;
    result = ma_audio_buffer_init(&config, buffer);
    if (result != MA_SUCCESS) { cra_pcm_free(pcm); return result; }

    /* Streaming flags mean nothing for a memory buffer; keep the others. */
    result = ma_sound_init_from_data_source(engine, buffer, flags & ~(ma_uint32)MA_SOUND_FLAG_STREAM, NULL, sound);
    if (result != MA_SUCCESS) { ma_audio_buffer_uninit(buffer); cra_pcm_free(pcm); }
    return result;
}
