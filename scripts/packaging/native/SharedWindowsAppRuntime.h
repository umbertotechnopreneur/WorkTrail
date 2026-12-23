// Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
#pragma once
#include <windows.h>
#include <roapi.h>
#include <string>
#include <tuple>
#include <winrt/Windows.Management.Deployment.h>
#include <winrt/Windows.ApplicationModel.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.System.h>

namespace vibeware::prerequisites {
enum class RuntimeState { Missing, Compatible, Conflict, Unknown };
struct PackageVersion { unsigned short major, minor, build, revision; };
struct RuntimeRequirement {
    PackageVersion minimumRuntime;
    PackageVersion minimumSingleton;
    std::wstring frameworkFamily, mainFamily, singletonFamily, ddlmFamily;
};
inline bool AtLeast(const winrt::Windows::ApplicationModel::PackageVersion& actual,
                    const PackageVersion& minimum) noexcept {
    // The owner requested a major-only prerequisite check. This identifies
    // an installed release; it does not establish API-level compatibility.
    return actual.Major == minimum.major;
}
// The caller supplies package families and major versions from the official
// WindowsAppSDK-VersionInfo.json for this product and architecture. As requested
// by the owner, minor and patch compatibility are not checked here.
// Detection applies to the calling user; it is not transferable across tokens.
inline RuntimeState DetectWindowsAppRuntime(const RuntimeRequirement& required) noexcept {
    if (required.frameworkFamily.empty() || required.mainFamily.empty() ||
        required.singletonFamily.empty() || required.ddlmFamily.empty()) return RuntimeState::Unknown;
    USHORT processMachine = 0, nativeMachine = 0;
    if (!IsWow64Process2(GetCurrentProcess(), &processMachine, &nativeMachine)) return RuntimeState::Unknown;
#if defined(_M_ARM64)
    if (nativeMachine != IMAGE_FILE_MACHINE_ARM64) return RuntimeState::Unknown;
#elif defined(_M_X64)
    if (nativeMachine != IMAGE_FILE_MACHINE_AMD64) return RuntimeState::Unknown;
#else
    return RuntimeState::Unknown;
#endif
    const HRESULT apartment = RoInitialize(RO_INIT_MULTITHREADED);
    if (FAILED(apartment) && apartment != RPC_E_CHANGED_MODE) return RuntimeState::Unknown;
    struct Guard { HRESULT result; ~Guard() { if (SUCCEEDED(result)) RoUninitialize(); } } guard{apartment};
    try {
        using winrt::Windows::Management::Deployment::PackageManager;
        using winrt::Windows::Management::Deployment::PackageTypes;
        using winrt::Windows::System::ProcessorArchitecture;
        bool framework = false, main = false, singleton = false, ddlm = false;
        const auto suffixPosition = required.ddlmFamily.rfind(L'-');
        const std::wstring ddlmPrefix = L"Microsoft.WinAppRuntime.DDLM." +
            std::to_wstring(required.minimumRuntime.major) + L".";
        if (suffixPosition == std::wstring::npos ||
            _wcsnicmp(required.ddlmFamily.c_str(), ddlmPrefix.c_str(), ddlmPrefix.size()) != 0)
            return RuntimeState::Unknown;
        const auto ddlmSuffix = required.ddlmFamily.substr(suffixPosition);
        for (const auto& package : PackageManager().FindPackagesForUserWithPackageTypes(
                 L"", PackageTypes::Main | PackageTypes::Framework)) {
            const auto identity = package.Id();
            if (identity.PublisherId() != L"8wekyb3d8bbwe") continue;
            const auto architecture = identity.Architecture();
#if defined(_M_ARM64)
            const bool compatibleArch = architecture == ProcessorArchitecture::Arm64 || architecture == ProcessorArchitecture::Neutral;
#else
            const bool compatibleArch = architecture == ProcessorArchitecture::X64 || architecture == ProcessorArchitecture::Neutral;
#endif
            if (!compatibleArch) continue;
            const std::wstring family(identity.FamilyName());
            const bool healthy = package.Status().VerifyIsOK();
            const auto version = identity.Version();
            if (_wcsicmp(family.c_str(), required.frameworkFamily.c_str()) == 0) {
                framework = framework || (healthy && AtLeast(version, required.minimumRuntime));
            } else if (_wcsicmp(family.c_str(), required.mainFamily.c_str()) == 0) {
                main = main || (healthy && AtLeast(version, required.minimumRuntime));
            } else if (_wcsicmp(family.c_str(), required.singletonFamily.c_str()) == 0) {
                singleton = singleton || (healthy && AtLeast(version, required.minimumSingleton));
            } else if (_wcsnicmp(family.c_str(), ddlmPrefix.c_str(), ddlmPrefix.size()) == 0 &&
                       family.size() >= ddlmSuffix.size() &&
                       _wcsicmp(family.c_str() + family.size() - ddlmSuffix.size(), ddlmSuffix.c_str()) == 0) {
                ddlm = ddlm || (healthy && AtLeast(version, required.minimumRuntime));
            }
        }
        if (framework && main && singleton && ddlm) return RuntimeState::Compatible;
        // The official installer may add or repair absent package components.
        return RuntimeState::Missing;
    } catch (...) { return RuntimeState::Unknown; }
}
}
