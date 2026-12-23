# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Signs application-owned executables, DLLs and MSI packages with the configured official certificate.
.DESCRIPTION
Adapts the release signer to packaging helpers that invoke a signer with a Path
parameter. Connect SimplySign; set VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT
for the current process only if more than one matching certificate exists.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$Path
)

$ErrorActionPreference = 'Stop'
$certificate = & (Join-Path $PSScriptRoot 'Get-VibeWareOfficialCertificate.ps1')
try { $thumbprint = $certificate.Thumbprint } finally { $certificate.Dispose() }
$signer = Join-Path $PSScriptRoot '../release/Sign-WindowsReleaseFiles.ps1'
& $signer -Path $Path -ExpectedThumbprint $thumbprint
