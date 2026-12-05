cmake_minimum_required(VERSION 3.25)
project(rockband1 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
include(generated/rexglue.cmake)

add_executable(rockband1 WIN32
    src/main.cpp
    src/math_compat.cpp
    src/guitar_input.cpp
    src/input_lock.cpp
    src/physical_input.cpp
    src/network_compat.cpp
    src/precise_sleep.cpp
    src/gpu_wait.cpp
)
rexglue_setup_target(rockband1 GPU_PLUGINS xenos)

add_library(rb1-input SHARED src/controller_bridge.cpp)
target_link_libraries(rb1-input PRIVATE SDL3::SDL3-static)
target_compile_definitions(rb1-input PRIVATE NOMINMAX WIN32_LEAN_AND_MEAN)
target_link_libraries(rockband1 PRIVATE rb1-input)

target_link_options(rockband1 PRIVATE /DEBUG /OPT:REF /OPT:ICF)
