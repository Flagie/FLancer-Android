cmake_minimum_required(VERSION 3.15)
project(flancernatives C CXX)
set(CMAKE_C_STANDARD 99)
set(CMAKE_CXX_STANDARD 17)
add_subdirectory(../../extern/lancerdecode lancerdecode)

add_subdirectory(../../extern/thorncompiler thorncompiler)

# Android tidak punya Fontconfig: font sistem dimatikan, FreeType/HarfBuzz ikut dibangun
set(BT_BUILD_DEMO OFF CACHE BOOL "" FORCE)
set(BT_ENABLE_SYSTEMFONTS OFF CACHE BOOL "" FORCE)
set(BT_BUILD_FTHB ON CACHE BOOL "" FORCE)
add_subdirectory(../../extern/blurgtext blurgtext)

# cimgui harus sesudah blurgtext
list(PREPEND CMAKE_MODULE_PATH "${CMAKE_CURRENT_LIST_DIR}/cmake")
add_subdirectory(../../src/cimgui_ext cimgui)
add_dependencies(cimgui FTHB)
