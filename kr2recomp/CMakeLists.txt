# kr2 - ReXGlue Recompiled Project
#
# The SDK package provides rexglue_project and the rexglue_setup_* functions.

cmake_minimum_required(VERSION 3.25)
project(kr2 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 23)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

if (REXSDK_DIR)
  add_subdirectory("${REXSDK_DIR}" rexglue-sdk)
else ()
  find_package(rexglue 0.14.0 REQUIRED CONFIG)
endif ()
rexglue_project(kr2 OUTPUT_DIR generated/default)

# Host sources. src/main.cpp stays on the executable.
set(KR2_HOST_SOURCES src/kr2_hooks.cpp src/kr2_dlc.cpp)

# OBJECT and never STATIC, an archive drops the REX_EXPORT symbols.
add_library(kr2_common OBJECT ${KR2_HOST_SOURCES})
rexglue_setup_host_library(kr2_common)

if (WIN32)
  add_executable(kr2 WIN32 src/main.cpp)
else ()
  add_executable(kr2 src/main.cpp)
endif ()

rexglue_setup_target(kr2)
target_link_libraries(kr2 PRIVATE kr2_common)
