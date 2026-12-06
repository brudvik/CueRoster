/*
 * cueroster_osdecode: decoding with the operating system's own decoders, for
 * formats miniaudio does not decode itself: AAC, usually in .m4a files.
 *
 * Why the operating system: AAC decoders are patent-encumbered and large.
 * Windows (Media Foundation) and macOS (Audio Toolbox) ship one, so using
 * theirs adds no third-party code and no licence questions. Linux has none
 * built in; there these functions return MA_NOT_IMPLEMENTED and the .NET side
 * converts the file with ffmpeg if it is installed.
 *
 * Why decode the whole file into memory: the sound then plays from memory,
 * so the audio thread never waits on the disk or on a decoder, and seeking
 * is exact. A three-minute stereo track takes about 30 MB as 16-bit PCM; the
 * player keeps at most a few tracks loaded at once.
 */
#ifndef CUEROSTER_OSDECODE_H
#define CUEROSTER_OSDECODE_H

#ifndef MA_NO_ENCODING
  #define MA_NO_ENCODING      /* must match cueroster_audio.c, which builds miniaudio */
#endif
#include "miniaudio/miniaudio.h"

/* Interleaved 16-bit PCM decoded from a file. */
typedef struct cra_pcm
{
    ma_int16* frames;       /* malloc'd; free with cra_pcm_free */
    ma_uint32 channels;
    ma_uint32 sample_rate;
    ma_uint64 frame_count;
} cra_pcm;

/* Decodes a whole file. On success the caller owns `out` and frees it. */
ma_result cra_os_decode(const char* path_utf8, cra_pcm* out);

/* Reads a file's playing time in milliseconds without decoding it all. */
ma_result cra_os_length(const char* path_utf8, ma_uint64* out_ms);

/* Releases decoded PCM. Safe to call twice or on a zeroed struct. */
void cra_pcm_free(cra_pcm* pcm);

/*
 * Decodes `path_utf8` with cra_os_decode and initialises `sound` to play it
 * from `buffer`. Both `buffer` and `pcm` must stay alive as long as `sound`;
 * on failure everything is released again.
 */
ma_result cra_os_sound_init(ma_engine* engine, const char* path_utf8, ma_uint32 flags,
                            ma_sound* sound, ma_audio_buffer* buffer, cra_pcm* pcm);

#endif
