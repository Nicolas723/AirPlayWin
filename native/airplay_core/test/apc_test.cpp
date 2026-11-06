// Console smoke test for airplay_core.dll: starts the receiver, prints events,
// stops after N seconds (default 10) or on Enter.
#include "airplay_core.h"
#include <cstdio>
#include <cstdlib>
#include <thread>
#include <chrono>

static void on_event(int type, const char *data, void *) {
    std::printf("[EVENT %d] %s\n", type, data);
    std::fflush(stdout);
}

int main(int argc, char **argv) {
    int seconds = argc > 1 ? std::atoi(argv[1]) : 10;
    std::printf("apc_version=%d\n", apc_version());
    apc_set_event_callback(on_event, nullptr);
    apc_set_log_file("apc_test_core.log");   // keep receiver log out of the console
    const char *args[] = {"-n", "AirPlay-Test", "-nh", "-vd", "d3d11h264dec", "-vc", "d3d11convert", "-vs", "d3d11videosink"};
    if (apc_start(sizeof(args) / sizeof(args[0]), args) != 0) {
        std::fprintf(stderr, "apc_start failed\n");
        return 1;
    }
    for (int i = 0; i < seconds * 10 && apc_is_running(); i++)
        std::this_thread::sleep_for(std::chrono::milliseconds(100));
    int rc = apc_stop(5000);
    std::fprintf(stderr, "apc_stop -> %d, running=%d\n", rc, apc_is_running());
    return rc == 0 ? 0 : 2;
}
