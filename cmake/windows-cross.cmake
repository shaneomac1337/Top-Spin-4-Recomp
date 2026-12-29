# Builds the Windows x64 port on Linux: the pinned Clang and lld with the Windows SDK and MSVC
# files scripts/bootstrap.ps1 copies into .tools/windows-sdk. Used by scripts/build.ps1 and
# scripts/build-xenosrecomp.ps1 through scripts/Use-CrossToolchain.ps1, which writes
# overlay.yaml: the SDK's headers and libraries name each other in any letter case, so Clang and
# lld read them through a case-insensitive overlay.

set(CMAKE_SYSTEM_NAME Windows)
set(CMAKE_SYSTEM_VERSION 10.0)
set(CMAKE_SYSTEM_PROCESSOR AMD64)

get_filename_component(_ts4_tools "${CMAKE_CURRENT_LIST_DIR}/../.tools" ABSOLUTE)
set(_ts4_llvm "${_ts4_tools}/llvm-21.1.8-linux/bin")
set(_ts4_sdk "${_ts4_tools}/windows-sdk")
set(_ts4_msvc "${_ts4_sdk}/msvc")
set(_ts4_kits "${_ts4_sdk}/kits")
file(GLOB _ts4_version LIST_DIRECTORIES true RELATIVE "${_ts4_kits}/Include" "${_ts4_kits}/Include/10.*")
list(LENGTH _ts4_version _ts4_count)
if(NOT _ts4_count EQUAL 1)
    message(FATAL_ERROR "Expected one Windows SDK version in ${_ts4_kits}/Include (run scripts/bootstrap.ps1)")
endif()

set(CMAKE_C_COMPILER "${_ts4_llvm}/clang")
set(CMAKE_CXX_COMPILER "${_ts4_llvm}/clang++")
set(CMAKE_LINKER "${_ts4_llvm}/lld-link")
set(CMAKE_AR "${_ts4_llvm}/llvm-ar")
set(CMAKE_RANLIB "${_ts4_llvm}/llvm-ranlib")
set(CMAKE_MT "${_ts4_llvm}/llvm-mt")
set(CMAKE_RC_COMPILER "${_ts4_llvm}/llvm-rc")
set(CMAKE_C_COMPILER_TARGET x86_64-pc-windows-msvc)
set(CMAKE_CXX_COMPILER_TARGET x86_64-pc-windows-msvc)
set(CMAKE_ASM_COMPILER_TARGET x86_64-pc-windows-msvc)

# The compiler version Clang reads from cl.exe on Windows; the MSVC 14.44 toolset's.
set(_ts4_compile "-march=x86-64-v2 -fms-compatibility-version=19.44 -Xclang -ivfsoverlay -Xclang \"${_ts4_sdk}/overlay.yaml\"")
set(CMAKE_RC_FLAGS_INIT "-I \"${_ts4_sdk}/rc-include\"")
foreach(_ts4_dir "${_ts4_msvc}/include" "${_ts4_kits}/Include/${_ts4_version}/ucrt"
        "${_ts4_kits}/Include/${_ts4_version}/shared" "${_ts4_kits}/Include/${_ts4_version}/um"
        "${_ts4_kits}/Include/${_ts4_version}/winrt")
    string(APPEND _ts4_compile " -Xclang -internal-isystem -Xclang \"${_ts4_dir}\"")
    string(APPEND CMAKE_RC_FLAGS_INIT " -I \"${_ts4_dir}\"")
endforeach()
set(CMAKE_C_FLAGS_INIT "${_ts4_compile}")
set(CMAKE_CXX_FLAGS_INIT "${_ts4_compile}")

set(_ts4_link "-Xlinker /vfsoverlay:\"${_ts4_sdk}/overlay.yaml\"")
foreach(_ts4_dir "${_ts4_msvc}/lib/x64" "${_ts4_kits}/Lib/${_ts4_version}/ucrt/x64"
        "${_ts4_kits}/Lib/${_ts4_version}/um/x64")
    string(APPEND _ts4_link " -Xlinker /libpath:\"${_ts4_dir}\"")
endforeach()
foreach(_ts4_kind EXE SHARED MODULE)
    set(CMAKE_${_ts4_kind}_LINKER_FLAGS_INIT "${_ts4_link}")
endforeach()

# scripts/build-xenosrecomp.ps1 links its version resource this way.
if(TOPSPIN4_EXE_LINKER_FLAGS)
    string(APPEND CMAKE_EXE_LINKER_FLAGS_INIT " ${TOPSPIN4_EXE_LINKER_FLAGS}")
endif()

# Programs come from this PC, headers and libraries never do.
set(CMAKE_FIND_ROOT_PATH "${_ts4_msvc}" "${_ts4_kits}")
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)
