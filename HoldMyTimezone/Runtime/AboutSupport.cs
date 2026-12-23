// SPDX-License-Identifier: MIT
/* VBWR B
 * Project: HoldMyTimezone | Creator: Umberto Giacobbi
 * Created with AI: OpenAI Codex; local clipboard and support actions
 * Copyright (c) 2026 Umberto Giacobbi | License: MIT (see LICENSE)
 * VBWR E */
using System.Runtime.InteropServices;
using Tools.Widgets;
using Windows.ApplicationModel.DataTransfer;

namespace HoldMyTimezone.Runtime;

/// <summary>Performs optional Windows actions locally without sending diagnostics over the application transport.</summary>
internal static class AboutSupport
{
    /// <summary>Uses the installed MSIX number, with the build manifest as a fallback for packaged apps.</summary>
    internal static string? ReadPackageVersion(string manifestVersion)
    {
        const int insufficientBuffer = 122;
        uint length = 0;
        if (GetCurrentPackageFullName(ref length, IntPtr.Zero) != insufficientBuffer) return null;
        try
        {
            var version = Windows.ApplicationModel.Package.Current.Id.Version;
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }
        catch (Exception error) when (error is InvalidOperationException or COMException)
        {
            return manifestVersion;
        }
    }

    /// <summary>Probes the package-name buffer size without reading the package name.</summary>
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int GetCurrentPackageFullName(ref uint length, IntPtr buffer);

    /// <summary>Copies only the displayed application version on the UI thread.</summary>
    internal static bool TryCopyVersion(string version)
    {
        try
        {
            var data = new DataPackage();
            data.SetText(version);
            Clipboard.SetContent(data);
            Clipboard.Flush();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Prepares a filtered snapshot for inspection without saving a file.</summary>
    internal static Task<VibeWareDiagnostics.SupportPreview> PreviewAsync(CancellationToken token) =>
        Task.Run(() => VibeWareDiagnostics.PrepareSupportArchive(LoggingBootstrapper.SupportAppId), token);

    /// <summary>Saves only the snapshot that the user reviewed.</summary>
    internal static Task<string> SaveAsync(VibeWareDiagnostics.SupportPreview preview, CancellationToken token) =>
        Task.Run(() => VibeWareDiagnostics.SaveSupportArchive(preview), token);

    /// <summary>Requests a draft for the saved file without rebuilding the archive.</summary>
    internal static Task<SupportEmailResult> OpenDraftAsync(string archive, CancellationToken token) =>
        Task.Run(() => VibeWareDiagnostics.OpenEmailDraft("HoldMyTimezone", archive), token);
}
