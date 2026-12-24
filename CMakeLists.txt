cmake_minimum_required(VERSION 3.25)
project(rockband1 VERSION 0.8.0 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

if(CMAKE_CXX_COMPILER_ID MATCHES "Clang" AND CMAKE_SYSTEM_PROCESSOR MATCHES "^(x86_64|AMD64)$")
    add_compile_options(-march=x86-64-v2 -Wno-c++98-compat -Wno-c++98-compat-pedantic)
endif()

set(REXSDK_DIR "${CMAKE_CURRENT_SOURCE_DIR}/thirdparty/rexglue-sdk" CACHE PATH
    "Path to the rexglue-sdk source tree" FORCE)
if(WIN32)
    set(REXGLUE_USE_D3D12 ON CACHE BOOL "Enable the D3D12 graphics backend")
endif()
set(REXGLUE_USE_VULKAN ON CACHE BOOL "Enable the Vulkan graphics backend")

include(generated/rexglue.cmake)

add_executable(rockband1 WIN32
    src/main.cpp
    src/diagnostics.cpp
    src/math_compat.cpp
    src/guitar_input.cpp
    src/input_lock.cpp
    src/physical_input.cpp
    src/network_compat.cpp
    src/audio_sync.cpp
    src/precise_sleep.cpp
    src/gpu_wait.cpp
    src/native_x_renderer_rb1.cpp
    src/cheats.cpp
)
if(WIN32)
    enable_language(RC)
    set_source_files_properties(src/app.rc PROPERTIES
        OBJECT_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/launcher-src/Assets/rockband.ico"
    )
    target_sources(rockband1 PRIVATE src/app.rc)
    target_include_directories(rockband1 PRIVATE
        "$<$<COMPILE_LANGUAGE:RC>:${CMAKE_CURRENT_SOURCE_DIR}/launcher-src/Assets>"
    )
endif()
rexglue_setup_target(rockband1 GPU_PLUGINS xenos)

add_subdirectory(native_x_renderer)
target_link_libraries(rockband1 PRIVATE native_x_renderer)
native_x_renderer_copy_runtime(rockband1)
target_include_directories(rockband1 PRIVATE "${REXSDK_DIR}/thirdparty/imgui")

add_library(rb1-input SHARED src/controller_bridge.cpp)
target_link_libraries(rb1-input PRIVATE SDL3::SDL3-static)
target_compile_definitions(rb1-input PRIVATE NOMINMAX WIN32_LEAN_AND_MEAN)
target_link_libraries(rockband1 PRIVATE rb1-input dxgi psapi)

target_link_options(rockband1 PRIVATE /DEBUG /OPT:REF /OPT:ICF)

# Optional packet replay regression test. Run with "stress" for the full queue.
add_executable(rb1-register-test EXCLUDE_FROM_ALL tests/register_record.cpp)
target_link_libraries(rb1-register-test PRIVATE native_x_renderer native_x_renderer_sdk)
target_compile_definitions(rb1-register-test PRIVATE NOMINMAX WIN32_LEAN_AND_MEAN)
