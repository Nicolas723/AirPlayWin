/*
 * airplay_core.dll - public C API
 *
 * Wraps the UxPlay AirPlay receiver (protocol + GStreamer renderers) so a host
 * application (the C# AirPlayWin app) can embed it.
 *
 * Threading: apc_start() runs the receiver on its own thread. The event callback
 * is invoked from internal receiver threads, never from the caller's thread, so
 * the host must marshal to its UI thread. Strings passed to the callback are
 * UTF-8 and only valid for the duration of the call.
 *
 * Limitation (v1): the receiver uses process-wide state, so it can be started
 * once per process. To change settings, restart the host process.
 *
 * License: GPL-3.0 (derived from UxPlay).
 */
#ifndef AIRPLAY_CORE_H
#define AIRPLAY_CORE_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

#if defined(APC_BUILD)
#define APC_API __declspec(dllexport)
#else
#define APC_API __declspec(dllimport)
#endif

/* Event types delivered to apc_event_cb. Fields in `data` are tab-separated. */
enum apc_event_type {
    APC_EV_STARTED             = 1,  /* ""                          receiver is advertising */
    APC_EV_STOPPED             = 2,  /* "<exit code>"               receiver thread ended   */
    APC_EV_CLIENT_CONNECTED    = 3,  /* "<name>\t<model>\t<deviceid>"                       */
    APC_EV_CLIENT_DISCONNECTED = 4,  /* ""                          last connection closed  */
    APC_EV_MIRROR_START        = 5,  /* "<width>\t<height>\t<h264|h265>"                    */
    APC_EV_MIRROR_STOP         = 6,  /* ""                                                  */
    APC_EV_AUDIO_START         = 7,  /* "<ct>"  2=ALAC (music) 4=AAC 8=AAC-ELD (mirroring)  */
    APC_EV_METADATA            = 8,  /* "<title>\t<artist>\t<album>"                        */
    APC_EV_VOLUME              = 9,  /* "<0.000..1.000>"                                    */
    APC_EV_COVERART            = 10, /* "<size bytes>" (0 = no art); fetch with apc_copy_coverart */
    APC_EV_PROGRESS            = 11, /* "<position s>\t<duration s>"                        */
    APC_EV_AUDIO_FLUSH         = 12, /* ""   playback paused, seeking or changing track     */
    APC_EV_DACP                = 13, /* "<dacp id>\t<active-remote>"  remote-control credentials */
    APC_EV_AUDIO_ACTIVITY      = 14, /* "<position s|-1>\t<ct>"  audio packets flowing (max 4/s) */
    APC_EV_PIN                 = 15, /* "<4-digit pin>"  show it so the user can type it on the iPhone */
    APC_EV_RECORDING           = 16, /* "<1|0>\t<path base>"  recording started / stopped   */
    APC_EV_VIDEO_PLAY          = 17, /* "<url>"  AirPlay video (HLS, e.g. YouTube) started      */
    APC_EV_VIDEO_STOP          = 18  /* ""       AirPlay video ended                             */
};

typedef void (*apc_event_cb)(int type, const char *data, void *user);

/* Returns the API version (bump on breaking changes). */
APC_API int  apc_version(void);

/* Register the event callback (call before apc_start). */
APC_API void apc_set_event_callback(apc_event_cb cb, void *user);

/* Redirect the receiver's stdout/stderr log to a file (UTF-8 path). Optional. */
APC_API int  apc_set_log_file(const char *path_utf8);

/* Window (HWND) where mirrored video is rendered. 0 = receiver opens its own window.
 * Must be called before apc_start(). */
APC_API void apc_set_window(intptr_t hwnd);

/* Start the receiver with UxPlay command-line style arguments (without argv[0]),
 * e.g. {"-n","AirPlay-PC","-nh","-vd","d3d11h264dec"}. Non-blocking.
 * Returns 0 on success, -1 if already started. */
APC_API int  apc_start(int argc, const char **argv);

/* Ask the receiver to stop and wait up to timeout_ms for it to finish.
 * Returns 0 if stopped, 1 on timeout, -1 if not running. */
APC_API int  apc_stop(int timeout_ms);

/* Copy the latest cover art image (JPEG/PNG bytes) into buf.
 * Returns the image size; if buf is NULL or buflen is too small nothing is copied. */
APC_API int  apc_copy_coverart(void *buf, int buflen);

/* Receiver-side output volume, 0.0 .. 1.0 linear gain (applied on top of the sender's volume).
 * Can be called any time, also before apc_start(). */
APC_API void apc_set_local_volume(double gain);

/* Switch the audio output live (requires the receiver to use wasapi2sink).
 * device_id_utf8 = IMMDevice id "{0.0.0.00000000}.{guid}", NULL or "" = follow the Windows default.
 * Returns the number of pipelines updated, -3 if not running. */
APC_API int  apc_set_audio_device(const char *device_id_utf8);

/* Record the current mirror session to "<path_base_utf8>.1.H264[.AAC].mp4".
 * Returns 0 = ok, -1 = already recording, -2 = nothing to record (no mirror stream), -3 = not running,
 * -4 = the recording pipeline could not be created (see the core log). */
APC_API int  apc_record_start(const char *path_base_utf8);

/* Stop recording (finalizes the file). No-op if not recording. */
APC_API void apc_record_stop(void);

/* 1 while the receiver thread is running. */
APC_API int  apc_is_running(void);

#ifdef __cplusplus
}
#endif

#endif /* AIRPLAY_CORE_H */
