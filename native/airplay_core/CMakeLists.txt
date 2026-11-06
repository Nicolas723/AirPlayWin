# airplay_core.dll: UxPlay (protocol + GStreamer renderers) as an embeddable DLL.
# Build (MSYS2 UCRT64):  cmake -S native/airplay_core -B build/native -G Ninja && ninja -C build/native
cmake_minimum_required(VERSION 3.13)
project(airplay_core C CXX)

set(UXPLAY_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../../third_party/UxPlay" CACHE PATH "UxPlay source tree (with patches applied)")
if(NOT EXISTS "${UXPLAY_DIR}/uxplay.cpp")
  message(FATAL_ERROR "UxPlay not found at ${UXPLAY_DIR}. See README (clone + apply patches/uxplay-windows-fixes.patch).")
endif()

# Brings in the static libs `airplay` and `renderers` (and their deps).
add_subdirectory("${UXPLAY_DIR}" uxplay EXCLUDE_FROM_ALL)

add_library(airplay_core SHARED
  airplay_core.cpp
  "${UXPLAY_DIR}/uxplay.cpp")
set_target_properties(airplay_core PROPERTIES PREFIX "" CXX_STANDARD 17)
target_compile_definitions(airplay_core PRIVATE APC_BUILD main=uxplay_main)
target_include_directories(airplay_core PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(airplay_core PRIVATE renderers airplay)
# Self-contained MinGW runtime (fewer DLLs to ship)
target_link_options(airplay_core PRIVATE -static-libgcc -static-libstdc++)

# Small console test host
add_executable(apc_test test/apc_test.cpp)
target_include_directories(apc_test PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(apc_test PRIVATE airplay_core)
