# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
<#
.SYNOPSIS
Selects the owner's personal Certum code-signing certificate from CurrentUser/My.
.DESCRIPTION
Connect SimplySign first. An optional public thumbprint selects a specific
certificate; no credential, PIN, or private key is stored in the repository.
#>
[CmdletBinding()]
param([string]$Thumbprint = [Environment]::GetEnvironmentVariable('VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT', 'Process'))

$ErrorActionPreference = 'Stop'
if ($Thumbprint -and $Thumbprint -notmatch '\A[0-9a-fA-F]{40}\z') {
    throw 'The selected certificate thumbprint must contain 40 hexadecimal characters.'
}
$now = Get-Date
$matches = @(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object {
    $_.Issuer -match 'Certum' -and $_.Subject -match 'Open Source Developer Umberto Giacobbi' -and
    $_.HasPrivateKey -and $_.NotBefore -le $now -and $_.NotAfter -gt $now -and
    (-not $Thumbprint -or $_.Thumbprint -eq $Thumbprint)
})
if ($matches.Count -ne 1) {
    throw 'Connect SimplySign and select exactly one valid personal Certum code-signing certificate. Set VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT if selection is ambiguous.'
}
return $matches[0]
