# Sign or verify Windows release files using the pinned Certum certificate.
[CmdletBinding(DefaultParameterSetName = 'Sign')]
param(
    [Parameter(Mandatory)]
    [ValidateNotNullOrEmpty()]
    [string[]]$Path,

    [Parameter(Mandatory)]
    [string]$ExpectedThumbprint,

    [Parameter(Mandatory, ParameterSetName = 'Verify')]
    [switch]$VerifyOnly,

    [Parameter(ParameterSetName = 'Sign')]
    [switch]$ReplaceExistingSignature
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if ($ExpectedThumbprint -notmatch '\A[0-9a-fA-F]{40}\z') {
    throw 'ExpectedThumbprint must contain exactly 40 hexadecimal characters.'
}
$ExpectedThumbprint = $ExpectedThumbprint.ToUpperInvariant()
$timestampUrl = 'http://time.certum.pl'

$signToolCommand = Get-Command signtool.exe -CommandType Application -ErrorAction SilentlyContinue |
    Select-Object -First 1
$signTool = if ($signToolCommand) { $signToolCommand.Source } else { $null }
if (-not $signTool -and ${env:ProgramFiles(x86)}) {
    $sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
    $signTool = Get-ChildItem -LiteralPath $sdk -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
        Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64/signtool.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
        Select-Object -First 1
}
if (-not $signTool) {
    throw 'Install Windows SDK SignTool or make signtool.exe available on PATH.'
}

function Confirm-ReleaseSignature {
    param([string]$FilePath, $Signature)

    if ($Signature.Status -ne 'Valid' -or $Signature.SignatureType -ne 'Authenticode') {
        throw "Expected a valid embedded Authenticode signature for '$FilePath'. Windows reported $($Signature.Status) ($($Signature.SignatureType))."
    }
    if ($Signature.SignerCertificate.Thumbprint -ne $ExpectedThumbprint) {
        throw "Signer for '$FilePath' does not match the required certificate $ExpectedThumbprint."
    }
    if ($Signature.SignerCertificate.Issuer -notmatch 'Certum' -or
        $Signature.SignerCertificate.Subject -notmatch 'Open Source Developer Umberto Giacobbi') {
        throw "Signer for '$FilePath' is not the owner's personal Certum certificate."
    }
    if (-not $Signature.TimeStamperCertificate) {
        throw "The signature on '$FilePath' has no timestamp."
    }

    & $signTool verify /pa /all /tw /v $FilePath
    if ($LASTEXITCODE -ne 0) {
        throw "SignTool verification failed for '$FilePath' with exit code $LASTEXITCODE."
    }
}

$storeCertificate = $null
foreach ($releasePath in $Path) {
    $file = Get-Item -LiteralPath $releasePath
    if ($file -isnot [IO.FileInfo] -or $file.Extension -notin @('.exe', '.dll', '.msi')) {
        throw "Specify an application-owned Windows EXE, DLL or MSI file: $releasePath"
    }

    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($VerifyOnly) {
        Confirm-ReleaseSignature -FilePath $file.FullName -Signature $signature
        continue
    }
    if ($signature.Status -ne 'NotSigned') {
        try {
            Confirm-ReleaseSignature -FilePath $file.FullName -Signature $signature
            continue
        } catch {
            if (-not $ReplaceExistingSignature) {
                throw "Preserving the existing signature on '$($file.FullName)'. $($_.Exception.Message) Use -ReplaceExistingSignature to explicitly replace it."
            }
        }
    }

    if (-not $storeCertificate) {
        $storeCertificate = Get-Item -LiteralPath "Cert:/CurrentUser/My/$ExpectedThumbprint" -ErrorAction SilentlyContinue
        if (-not $storeCertificate -or -not $storeCertificate.HasPrivateKey) {
            throw "Connect SimplySign Desktop in this Windows account to use certificate $ExpectedThumbprint."
        }
        if ($storeCertificate.Issuer -notmatch 'Certum' -or
            $storeCertificate.Subject -notmatch 'Open Source Developer Umberto Giacobbi' -or
            @($storeCertificate.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq '1.3.6.1.5.5.7.3.3' }).Count -eq 0) {
            throw 'The selected certificate must be the owner''s personal Certum code-signing certificate.'
        }
        $now = Get-Date
        if ($now -lt $storeCertificate.NotBefore -or $now -gt $storeCertificate.NotAfter) {
            throw "Certificate $ExpectedThumbprint is outside its validity period for signing."
        }
    }

    # Preserve the input if signing or timestamp validation fails.
    $staged = Join-Path $file.DirectoryName ('.release-sign-' + [guid]::NewGuid().ToString('N') + $file.Extension)
    try {
        [IO.File]::Copy($file.FullName, $staged)
        & $signTool sign /s My /sha1 $ExpectedThumbprint /fd SHA256 /tr $timestampUrl /td SHA256 $staged
        if ($LASTEXITCODE -ne 0) {
            throw "SignTool signing failed for '$($file.FullName)' with exit code $LASTEXITCODE."
        }

        Confirm-ReleaseSignature -FilePath $staged -Signature (Get-AuthenticodeSignature -LiteralPath $staged)
        [IO.File]::Replace($staged, $file.FullName, [NullString]::Value)
    } finally {
        [IO.File]::Delete($staged)
    }
}
