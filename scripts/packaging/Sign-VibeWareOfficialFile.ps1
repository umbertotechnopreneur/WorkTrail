# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Signs application-owned executables, DLLs and MSI packages with the configured official certificate.
.DESCRIPTION
Adapts the release signer to packaging helpers that invoke a signer with a Path
parameter. Set VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT for the current process.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]]$Path
)

$ErrorActionPreference = 'Stop'
$thumbprint = [Environment]::GetEnvironmentVariable('VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT', 'Process')
if ($thumbprint -notmatch '\A[0-9a-fA-F]{40}\z') {
    throw 'Set VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT to the official release certificate thumbprint.'
}

$signer = Join-Path $PSScriptRoot '../release/Sign-WindowsReleaseFiles.ps1'
& $signer -Path $Path -ExpectedThumbprint $thumbprint
