# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
#requires -Version 7.0
<#
.SYNOPSIS
Creates a development-signed per-user MSI from this repository's framework-dependent publish.
.DESCRIPTION
Use already-installed WiX, extension DLLs, C++ tools and Windows App Runtime metadata.
This command does not restore, download or install dependencies, run tests, or install the MSI.
The .NET 10 and Windows App Runtime prerequisites are detected and remain separate installs.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][version]$Version,
    [Parameter(Mandatory)][ValidateSet('x64', 'arm64')][string]$Architecture,
    [Parameter(Mandatory)][string]$WixPath,
    [Parameter(Mandatory)][string[]]$WixExtensions,
    [Parameter(Mandatory)][string]$WindowsAppRuntimeMetadataPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'The MSI must be built on Windows.' }
$repo = (Resolve-Path -LiteralPath (Split-Path -Parent $PSScriptRoot)).Path
$artifacts = [IO.Path]::GetFullPath((Join-Path $repo 'artifacts'))
$publish = (Resolve-Path -LiteralPath $PublishDirectory).Path
$prefix = $artifacts.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (-not $publish.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The publish directory must be inside this project artifacts directory.'
}
foreach ($extension in $WixExtensions) {
    if (-not [IO.Path]::IsPathFullyQualified($extension) -or -not (Test-Path -LiteralPath $extension -PathType Leaf)) {
        throw "Provide an existing WiX extension DLL: $extension"
    }
}
if ($WixExtensions.Count -lt 2) { throw 'Provide the existing WiX Netfx and UI extension DLLs.' }
$metadataPath = (Resolve-Path -LiteralPath $WindowsAppRuntimeMetadataPath).Path
$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
$runtimeVersion = '{0}.{1}.{2}' -f $metadata.Release.Major, $metadata.Release.Minor, $metadata.Release.Patch
$certificate = & (Join-Path $PSScriptRoot 'packaging/Get-VibeWareDevelopmentCertificate.ps1') -Publisher 'CN=Umberto Giacobbi'
try { $thumbprint = $certificate.Thumbprint } finally { $certificate.Dispose() }
$signer = Join-Path $PSScriptRoot 'packaging/Sign-VibeWareDevelopmentFile.ps1'
$exe = Join-Path $publish 'HoldMyTimezone.exe'
$signature = Get-AuthenticodeSignature -LiteralPath $exe
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $thumbprint) {
    throw 'The publish executable must be signed with the shared development certificate.'
}
$arch = $Architecture.ToLowerInvariant()
$output = Join-Path $artifacts "installers/local/$arch/HoldMyTimezone-$Version-$arch.msi"
$temporaryRoot = Join-Path $artifacts 'packaging'
[void][IO.Directory]::CreateDirectory($temporaryRoot)
$temporary = [IO.Path]::GetFullPath((Join-Path $temporaryRoot ('action-' + [guid]::NewGuid().ToString('N'))))
if (-not $temporary.StartsWith($temporaryRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'The prerequisite staging directory must remain inside project artifacts.'
}
[void][IO.Directory]::CreateDirectory($temporary)
try {
    $action = & (Join-Path $PSScriptRoot 'packaging/Build-SharedPrerequisiteActions.ps1') `
        -Architecture $arch -OutputDirectory $temporary -ExpectedThumbprint $thumbprint -SignerPath $signer | Select-Object -Last 1
    & (Join-Path $PSScriptRoot 'release/Build-PortableMsi.ps1') `
        -Source $publish -Output $output -Name 'HoldMyTimezone' -Version $Version -Architecture $arch `
        -Executable 'HoldMyTimezone.exe' -UpgradeCode 'c43498fe-7a86-4390-b608-7bf02dcc6935' `
        -WixPath $WixPath -DotNetRuntimeIcon (Join-Path $repo 'HoldMyTimezone/Assets/HoldMyTimezoneIcon.ico') `
        -HomeUrl 'https://umbertogiacobbi.biz/' -WindowsAppRuntimeVersion $runtimeVersion `
        -WindowsAppRuntimeMetadataPath $metadataPath -PrerequisiteActionDll $action `
        -ExpectedThumbprint $thumbprint -SignerPath $signer -Extensions $WixExtensions -DevelopmentSigning
} finally {
    $item = Get-Item -LiteralPath $temporary -Force -ErrorAction SilentlyContinue
    if ($item -and -not $item.LinkType -and $item.FullName -eq $temporary -and $item.Parent.FullName -eq $temporaryRoot) {
        Remove-Item -LiteralPath $temporary -Recurse -Force
    }
}
