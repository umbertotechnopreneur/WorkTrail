# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$CredentialTarget,
    [Parameter(Mandatory)][string]$EnvironmentName,
    [Parameter(Mandatory)][string]$OutputFile
)
$ErrorActionPreference = 'Stop'
$disabled = [string]::Equals([Environment]::GetEnvironmentVariable('VIBEWARE_ERROR_REPORTING'), 'off', [StringComparison]::OrdinalIgnoreCase)
$dsn = if ($disabled) { '' } else { [Environment]::GetEnvironmentVariable($EnvironmentName) }
if (-not $disabled -and [string]::IsNullOrWhiteSpace($dsn) -and $IsWindows) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class SentryBuildCredentialReader {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    private struct Credential {
        public uint Flags, Type;
        public IntPtr Target, Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint BlobSize;
        public IntPtr Blob;
    }
    [DllImport("advapi32.dll", EntryPoint="CredReadW", CharSet=CharSet.Unicode, SetLastError=true, ExactSpelling=true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);
    [DllImport("advapi32.dll", ExactSpelling=true)] private static extern void CredFree(IntPtr credential);
    public static string Read(string target) {
        IntPtr pointer;
        if (!CredRead(target, 1, 0, out pointer)) return null;
        try {
            Credential value = Marshal.PtrToStructure<Credential>(pointer);
            if (value.Blob == IntPtr.Zero || value.BlobSize == 0 || value.BlobSize > 512 || value.BlobSize % 2 != 0) return null;
            return Marshal.PtrToStringUni(value.Blob, (int)value.BlobSize / 2)?.TrimEnd('\0').Trim();
        } finally { CredFree(pointer); }
    }
}
"@
    $dsn = [SentryBuildCredentialReader]::Read($CredentialTarget)
}
if (-not $disabled -and [string]::IsNullOrWhiteSpace($dsn)) {
    throw "Sentry build configuration is missing. Configure the local credential '$CredentialTarget' or the $EnvironmentName environment variable. Set VIBEWARE_ERROR_REPORTING=off only for an intentionally disabled build."
}
if (-not $disabled -and $dsn -notmatch '\Ahttps://[a-f0-9]{32}@o[0-9]+\.ingest(?:\.[a-z]+)?\.sentry\.io/[0-9]+\z') {
    throw "Sentry build configuration in $EnvironmentName or the local credential is invalid."
}
if ($disabled) { $dsn = '' }
$source = "// Generated locally; never commit this file.`ninternal static class SentryBuildConfiguration { internal const string DefaultDsn = `"$dsn`"; }`n"
$path = [IO.Path]::GetFullPath($OutputFile)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path)) | Out-Null
if (-not [IO.File]::Exists($path) -or [IO.File]::ReadAllText($path) -cne $source) {
    [IO.File]::WriteAllText($path, $source, [Text.UTF8Encoding]::new($false))
}
