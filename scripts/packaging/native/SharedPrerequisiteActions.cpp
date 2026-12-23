// Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
#include <windows.h>
#include <msi.h>
#include <msiquery.h>
#include <cwchar>
#include <string>
#include <vector>
#include "SharedWindowsAppRuntime.h"
#include "SharedPythonRuntime.h"

namespace {
bool ReadProperty(MSIHANDLE installer, const wchar_t* name, std::wstring& value) {
    DWORD length = 0;
    wchar_t empty = L'\0';
    const UINT result = MsiGetPropertyW(installer, name, &empty, &length);
    if (result != ERROR_MORE_DATA && result != ERROR_SUCCESS) return false;
    std::vector<wchar_t> buffer(static_cast<size_t>(length) + 1);
    DWORD capacity = static_cast<DWORD>(buffer.size());
    if (MsiGetPropertyW(installer, name, buffer.data(), &capacity) != ERROR_SUCCESS) return false;
    value.assign(buffer.data(), capacity);
    return true;
}
bool ReadVersion(MSIHANDLE installer, const wchar_t* name, vibeware::prerequisites::PackageVersion& result) {
    std::wstring value;
    unsigned int major = 0, minor = 0, build = 0, revision = 0;
    wchar_t trailing = 0;
    if (!ReadProperty(installer, name, value) ||
        swscanf_s(value.c_str(), L"%u.%u.%u.%u%c", &major, &minor, &build, &revision, &trailing, 1u) != 4 ||
        major > 65535 || minor > 65535 || build > 65535 || revision > 65535) return false;
    result = {static_cast<unsigned short>(major), static_cast<unsigned short>(minor),
              static_cast<unsigned short>(build), static_cast<unsigned short>(revision)};
    return true;
}
}

// An immediate custom action runs in the invoking user's context. A caller
// must not use the resulting public property as proof across a privilege or
// account boundary; the target account must be checked before launch as well.
extern "C" __declspec(dllexport) UINT __stdcall VibeWareDetectWindowsAppRuntime(MSIHANDLE installer) {
    using vibeware::prerequisites::DetectWindowsAppRuntime;
    using vibeware::prerequisites::RuntimeState;
    vibeware::prerequisites::RuntimeRequirement requirement{};
    RuntimeState state = RuntimeState::Unknown;
    if (ReadVersion(installer, L"VIBEWARE_WINAPP_VERSION", requirement.minimumRuntime) &&
        ReadVersion(installer, L"VIBEWARE_WINAPP_SINGLETON_VERSION", requirement.minimumSingleton) &&
        ReadProperty(installer, L"VIBEWARE_WINAPP_FRAMEWORK_FAMILY", requirement.frameworkFamily) &&
        ReadProperty(installer, L"VIBEWARE_WINAPP_MAIN_FAMILY", requirement.mainFamily) &&
        ReadProperty(installer, L"VIBEWARE_WINAPP_SINGLETON_FAMILY", requirement.singletonFamily) &&
        ReadProperty(installer, L"VIBEWARE_WINAPP_DDLM_FAMILY", requirement.ddlmFamily)) {
        state = DetectWindowsAppRuntime(requirement);
    }
    const wchar_t* result = state == RuntimeState::Compatible ? L"PRESENT" :
        state == RuntimeState::Missing ? L"MISSING" :
        state == RuntimeState::Conflict ? L"CONFLICT" : L"UNKNOWN";
    return MsiSetPropertyW(installer, L"VIBEWARE_WINAPP_STATUS", result);
}

extern "C" __declspec(dllexport) UINT __stdcall VibeWareDetectPython(MSIHANDLE installer) {
    using vibeware::prerequisites::DetectSharedPython;
    using vibeware::prerequisites::PythonRequirement;
    using vibeware::prerequisites::PythonState;
    std::wstring value;
    unsigned int major = 0, minor = 0, patch = 0;
    wchar_t trailing = 0;
    PythonState state = PythonState::Unknown;
    if (ReadProperty(installer, L"VIBEWARE_PYTHON_VERSION", value) &&
        swscanf_s(value.c_str(), L"%u.%u.%u%c", &major, &minor, &patch, &trailing, 1u) == 3 &&
        major <= 65535 && minor <= 65535 && patch <= 65535) {
#if defined(_M_ARM64)
        constexpr unsigned short machine = IMAGE_FILE_MACHINE_ARM64;
#elif defined(_M_X64)
        constexpr unsigned short machine = IMAGE_FILE_MACHINE_AMD64;
#else
        constexpr unsigned short machine = 0;
#endif
        if constexpr (machine != 0) state = DetectSharedPython(PythonRequirement{static_cast<unsigned short>(major),
            static_cast<unsigned short>(minor), static_cast<unsigned short>(patch), machine});
    }
    const wchar_t* result = state == PythonState::Compatible ? L"PRESENT" :
        state == PythonState::Missing ? L"MISSING" :
        state == PythonState::Conflict ? L"CONFLICT" : L"UNKNOWN";
    return MsiSetPropertyW(installer, L"VIBEWARE_PYTHON_STATUS", result);
}
