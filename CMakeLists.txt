# SPDX-License-Identifier: AGPL-3.0-or-later

cmake_minimum_required(VERSION 3.20)
project(CSharpLoader LANGUAGES CXX)

add_library(csharploader SHARED native/loader.cpp native/texture.cpp)
target_compile_features(csharploader PRIVATE cxx_std_20)
target_include_directories(csharploader PRIVATE
    "${CMAKE_CURRENT_SOURCE_DIR}/includes"
    "${CMAKE_CURRENT_SOURCE_DIR}/includes/tefkernel")
target_link_libraries(csharploader PRIVATE ${CMAKE_DL_LIBS} log)
set_target_properties(csharploader PROPERTIES OUTPUT_NAME loader.android.arm64)
