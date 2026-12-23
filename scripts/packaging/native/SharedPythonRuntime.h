// Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
#pragma once
#include <windows.h>
#include <winver.h>
#include <string>
#include <vector>
#include <initializer_list>
#include <algorithm>
#include <cwctype>

namespace vibeware::prerequisites {
enum class PythonState { Missing, Compatible, Conflict, Unknown };
struct PythonRequirement { unsigned short major, minor, minimumPatch, machine; };

inline bool ReadRegistryText(HKEY key, const wchar_t* name, std::wstring& text) {
    DWORD type = 0, bytes = 0;
    if (RegQueryValueExW(key, name, nullptr, &type, nullptr, &bytes) != ERROR_SUCCESS ||
        (type != REG_SZ && type != REG_EXPAND_SZ) || bytes < sizeof(wchar_t) || bytes > 65536) return false;
    std::vector<wchar_t> data(bytes / sizeof(wchar_t) + 1, L'\0');
    if (RegQueryValueExW(key, name, nullptr, &type, reinterpret_cast<BYTE*>(data.data()), &bytes) != ERROR_SUCCESS) return false;
    data.back() = L'\0';
    text.assign(data.data());
    if (type == REG_EXPAND_SZ) {
        const DWORD length = ExpandEnvironmentStringsW(text.c_str(), nullptr, 0);
        if (!length || length > 32768) return false;
        std::vector<wchar_t> expanded(length);
        if (!ExpandEnvironmentStringsW(text.c_str(), expanded.data(), length)) return false;
        text.assign(expanded.data());
    }
    return !text.empty();
}

inline bool CompatiblePythonFile(const std::wstring& path, const PythonRequirement& required) {
    if (path.size() < 4 || path[1] != L':' || (path[2] != L'\\' && path[2] != L'/') ||
        _wcsicmp(path.c_str() + path.size() - 4, L".exe") != 0) return false;
    std::wstring lowerPath(path);
    std::transform(lowerPath.begin(), lowerPath.end(), lowerPath.begin(), [](wchar_t ch) {
        return static_cast<wchar_t>(towlower(ch));
    });
    if (lowerPath.find(L"\\windowsapps\\") != std::wstring::npos ||
        lowerPath.find(L"/windowsapps/") != std::wstring::npos) return false;
    const DWORD attributes = GetFileAttributesW(path.c_str());
    if (attributes == INVALID_FILE_ATTRIBUTES || (attributes & (FILE_ATTRIBUTE_DIRECTORY | FILE_ATTRIBUTE_REPARSE_POINT))) return false;
    DWORD ignored = 0;
    const DWORD length = GetFileVersionInfoSizeW(path.c_str(), &ignored);
    if (!length || length > 1024 * 1024) return false;
    std::vector<BYTE> version(length);
    if (!GetFileVersionInfoW(path.c_str(), 0, length, version.data())) return false;
    VS_FIXEDFILEINFO* info = nullptr; UINT infoLength = 0;
    if (!VerQueryValueW(version.data(), L"\\", reinterpret_cast<void**>(&info), &infoLength) ||
        infoLength < sizeof(VS_FIXEDFILEINFO) || info->dwSignature != 0xFEEF04BD ||
        HIWORD(info->dwFileVersionMS) != required.major) return false;
    HANDLE file = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
                              nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (file == INVALID_HANDLE_VALUE) return false;
    IMAGE_DOS_HEADER dos{}; DWORD read = 0; bool valid = false;
    if (ReadFile(file, &dos, sizeof(dos), &read, nullptr) && read == sizeof(dos) &&
        dos.e_magic == IMAGE_DOS_SIGNATURE && dos.e_lfanew >= static_cast<LONG>(sizeof(dos))) {
        LARGE_INTEGER offset{}; offset.QuadPart = dos.e_lfanew;
        DWORD signature = 0; IMAGE_FILE_HEADER pe{};
        if (SetFilePointerEx(file, offset, nullptr, FILE_BEGIN) &&
            ReadFile(file, &signature, sizeof(signature), &read, nullptr) && read == sizeof(signature) &&
            signature == IMAGE_NT_SIGNATURE && ReadFile(file, &pe, sizeof(pe), &read, nullptr) &&
            read == sizeof(pe) && pe.Machine == required.machine) valid = true;
    }
    CloseHandle(file);
    return valid;
}

// PEP 514 current-user and machine registrations; major-only detection does
// not guarantee that this interpreter can load the application's native wheels.
inline PythonState DetectSharedPython(const PythonRequirement& required) noexcept {
  try {
    const DWORD overrideLength = GetEnvironmentVariableW(L"THERMALRIGHT_VIBEWARE_PYTHON", nullptr, 0);
    if (overrideLength > 32768) return PythonState::Unknown;
    if (overrideLength) {
        std::vector<wchar_t> configured(overrideLength);
        if (!GetEnvironmentVariableW(L"THERMALRIGHT_VIBEWARE_PYTHON", configured.data(), overrideLength)) return PythonState::Unknown;
        return CompatiblePythonFile(configured.data(), required) ? PythonState::Compatible : PythonState::Conflict;
    }
    const std::wstring major = std::to_wstring(required.major);
    bool unknown = false;
    for (HKEY hive : {HKEY_CURRENT_USER, HKEY_LOCAL_MACHINE}) {
        for (REGSAM view : {KEY_WOW64_64KEY, KEY_WOW64_32KEY}) {
            HKEY root = nullptr;
            const LSTATUS opened = RegOpenKeyExW(hive, L"Software\\Python\\PythonCore", 0, KEY_READ | view, &root);
            if (opened == ERROR_FILE_NOT_FOUND) continue;
            if (opened != ERROR_SUCCESS) { unknown = true; continue; }
            for (DWORD index = 0;; ++index) {
                wchar_t name[256]{}; DWORD length = ARRAYSIZE(name);
                const LSTATUS item = RegEnumKeyExW(root, index, name, &length, nullptr, nullptr, nullptr, nullptr);
                if (item == ERROR_NO_MORE_ITEMS) break;
                if (item != ERROR_SUCCESS) { unknown = true; break; }
                HKEY registration = nullptr;
                if (RegOpenKeyExW(root, name, 0, KEY_READ | view, &registration) != ERROR_SUCCESS) { unknown = true; continue; }
                std::wstring declared;
                const bool hasVersion = ReadRegistryText(registration, L"SysVersion", declared);
                const std::wstring tag(name);
                const bool matches = hasVersion ? (declared == major || declared.rfind(major + L".", 0) == 0) :
                    (tag == major || tag.rfind(major + L".", 0) == 0 || tag.rfind(major + L"-", 0) == 0);
                if (matches) {
                    HKEY install = nullptr;
                    if (RegOpenKeyExW(registration, L"InstallPath", 0, KEY_READ | view, &install) == ERROR_SUCCESS) {
                        std::wstring executable;
                        if (!ReadRegistryText(install, L"ExecutablePath", executable) && ReadRegistryText(install, nullptr, executable)) {
                            if (executable.back() != L'\\') executable += L'\\';
                            executable += L"python.exe";
                        }
                        const bool compatible = !executable.empty() && CompatiblePythonFile(executable, required);
                        RegCloseKey(install);
                        if (compatible) { RegCloseKey(registration); RegCloseKey(root); return PythonState::Compatible; }
                    }
                }
                RegCloseKey(registration);
            }
            RegCloseKey(root);
        }
    }
    // Also reuse a Python exposed on the caller's PATH, without executing it.
    // Ignore relative entries and Store aliases; do not search the working directory.
    const DWORD pathLength = GetEnvironmentVariableW(L"PATH", nullptr, 0);
    if (pathLength > 32768) unknown = true;
    else if (pathLength) {
        std::vector<wchar_t> value(pathLength);
        if (!GetEnvironmentVariableW(L"PATH", value.data(), pathLength)) unknown = true;
        else {
            const std::wstring path(value.data());
            size_t start = 0;
            while (start <= path.size()) {
                const size_t end = path.find(L';', start);
                std::wstring directory = path.substr(start, end == std::wstring::npos ? end : end - start);
                if (directory.size() >= 2 && directory.front() == L'"' && directory.back() == L'"')
                    directory = directory.substr(1, directory.size() - 2);
                if (directory.size() >= 3 && directory[1] == L':' && (directory[2] == L'\\' || directory[2] == L'/')) {
                    if (directory.back() != L'\\' && directory.back() != L'/') directory += L'\\';
                    if (CompatiblePythonFile(directory + L"python.exe", required)) return PythonState::Compatible;
                }
                if (end == std::wstring::npos) break;
                start = end + 1;
            }
        }
    }
    if (unknown) return PythonState::Unknown;
    return PythonState::Missing;
  } catch (...) { return PythonState::Unknown; }
}
}
