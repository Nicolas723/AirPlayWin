/*
 * airplay_core.dll - host API implementation.
 * Runs UxPlay's main (renamed uxplay_main via -Dmain=uxplay_main) on a worker thread.
 * License: GPL-3.0 (derived from UxPlay).
 */
#include "airplay_core_events.h"

#include <atomic>
#include <chrono>
#include <condition_variable>
#include <cstdio>
#include <cstring>
#include <mutex>
#include <string>
#include <thread>
#include <vector>

#include <windows.h>
#include <io.h>

/* UxPlay main(), renamed by -Dmain=uxplay_main (C++ linkage) */
int uxplay_main(int argc, char *argv[]);

extern "C" {
int uxplay_request_stop(void);
int uxplay_record_start(const char *path_base);
void uxplay_record_stop(void);
void video_renderer_set_window_handle(uintptr_t handle);
void audio_renderer_set_local_gain(double gain);
int audio_renderer_set_device(const char *device);
}

namespace {
std::mutex g_cb_mutex;
apc_event_cb g_cb = nullptr;
void *g_cb_user = nullptr;

std::mutex g_state_mutex;
std::condition_variable g_state_cv;
std::atomic<bool> g_running{false};
bool g_started_once = false;
std::thread g_thread;

std::mutex g_art_mutex;
std::vector<unsigned char> g_coverart;

std::vector<std::string> g_args;   /* owns argv strings for the receiver's lifetime */
std::vector<char *> g_argv;
}

extern "C" void apc_emit(int type, const char *data) {
    std::lock_guard<std::mutex> lock(g_cb_mutex);
    if (g_cb) {
        g_cb(type, data ? data : "", g_cb_user);
    }
}

extern "C" void apc_set_coverart(const void *data, int len) {
    {
        std::lock_guard<std::mutex> lock(g_art_mutex);
        if (data && len > 0) {
            const unsigned char *p = static_cast<const unsigned char *>(data);
            g_coverart.assign(p, p + len);
        } else {
            g_coverart.clear();
        }
    }
    apc_emit(APC_EV_COVERART, std::to_string(len > 0 ? len : 0).c_str());
}

extern "C" APC_API int apc_copy_coverart(void *buf, int buflen) {
    std::lock_guard<std::mutex> lock(g_art_mutex);
    int size = (int) g_coverart.size();
    if (buf && buflen >= size && size > 0) memcpy(buf, g_coverart.data(), size);
    return size;
}

extern "C" APC_API int apc_version(void) { return 5; }

extern "C" APC_API void apc_set_event_callback(apc_event_cb cb, void *user) {
    std::lock_guard<std::mutex> lock(g_cb_mutex);
    g_cb = cb;
    g_cb_user = user;
}

extern "C" APC_API int apc_set_log_file(const char *path_utf8) {
    if (!path_utf8 || !*path_utf8) return -1;
    int wlen = MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, nullptr, 0);
    std::wstring wpath(wlen, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, path_utf8, -1, &wpath[0], wlen);
    if (!_wfreopen(wpath.c_str(), L"w", stdout)) return -1;
    setvbuf(stdout, nullptr, _IONBF, 0);
    /* send stderr to the same file */
    if (_dup2(_fileno(stdout), _fileno(stderr)) != 0) return -1;
    setvbuf(stderr, nullptr, _IONBF, 0);
    return 0;
}

extern "C" APC_API void apc_set_window(intptr_t hwnd) {
    video_renderer_set_window_handle((uintptr_t) hwnd);
}

extern "C" APC_API int apc_start(int argc, const char **argv) {
    std::lock_guard<std::mutex> lock(g_state_mutex);
    if (g_running || g_started_once) return -1;   /* v1: once per process */
    g_started_once = true;

    g_args.clear();
    g_args.emplace_back("airplay_core");          /* argv[0] */
    for (int i = 0; i < argc; i++) g_args.emplace_back(argv[i] ? argv[i] : "");
    g_argv.clear();
    for (auto &a : g_args) g_argv.push_back(&a[0]);
    g_argv.push_back(nullptr);

    g_running = true;
    g_thread = std::thread([] {
        apc_emit(APC_EV_STARTED, "");
        int rc = uxplay_main((int) g_args.size(), g_argv.data());
        g_running = false;
        g_state_cv.notify_all();
        apc_emit(APC_EV_STOPPED, std::to_string(rc).c_str());
    });
    return 0;
}

extern "C" APC_API int apc_stop(int timeout_ms) {
    if (!g_running) {
        if (g_thread.joinable()) g_thread.join();
        return -1;
    }
    /* the GLib main loop may not exist yet right after start: retry briefly */
    auto deadline = std::chrono::steady_clock::now() + std::chrono::milliseconds(timeout_ms);
    while (g_running && uxplay_request_stop() != 0 && std::chrono::steady_clock::now() < deadline) {
        std::this_thread::sleep_for(std::chrono::milliseconds(50));
    }
    std::unique_lock<std::mutex> lock(g_state_mutex);
    if (!g_state_cv.wait_until(lock, deadline, [] { return !g_running.load(); })) {
        return 1;
    }
    lock.unlock();
    if (g_thread.joinable()) g_thread.join();
    return 0;
}

extern "C" APC_API void apc_set_local_volume(double gain) {
    audio_renderer_set_local_gain(gain);
}

extern "C" APC_API int apc_set_audio_device(const char *device_id_utf8) {
    if (!g_running) return -3;
    return audio_renderer_set_device(device_id_utf8);
}

extern "C" APC_API int apc_record_start(const char *path_base_utf8) {
    if (!g_running) return -3;
    return uxplay_record_start(path_base_utf8);
}

extern "C" APC_API void apc_record_stop(void) {
    if (g_running) uxplay_record_stop();
}

extern "C" APC_API int apc_is_running(void) { return g_running ? 1 : 0; }
