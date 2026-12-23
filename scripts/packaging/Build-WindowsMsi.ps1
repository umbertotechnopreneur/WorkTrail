[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$WixPath,
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$IntermediateDirectory,
    [ValidateSet('x64', 'arm64')][string]$Architecture = 'x64',
    [switch]$SkipSigning,
    [string]$SignerPath,
    [switch]$SuppressValidation,
    [string[]]$Extensions = @(),
    [hashtable]$SetupOptions
)
$ErrorActionPreference = 'Stop'
if ($SkipSigning -and $SignerPath) { throw 'Choose either SkipSigning or an explicit SignerPath.' }
if ($SetupOptions) { throw 'The standalone setup bootstrapper has not been integrated; create the MSI only.' }
$compiler = (Resolve-Path -LiteralPath $WixPath).Path
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$outputPath = [IO.Path]::GetFullPath($Output)
$buildDirectory = [IO.Path]::GetFullPath($IntermediateDirectory)
if (Test-Path -LiteralPath $outputPath) { throw "Installer already exists: $outputPath" }

<#
.SYNOPSIS
Run the selected pinned WiX tool and surface tool failures to the caller.
#>
function Invoke-MsiCompiler([string[]]$Arguments) {
    if ([IO.Path]::GetExtension($compiler) -eq '.dll') {
        & dotnet --roll-forward Major $compiler @Arguments
    } else {
        & $compiler @Arguments
    }
    if ($LASTEXITCODE -ne 0) { throw 'Windows Installer compilation or validation failed.' }
}

# Use only already-installed extension DLLs. Installing extensions needs separate consent.
[IO.Directory]::CreateDirectory($buildDirectory) | Out-Null
Push-Location -LiteralPath $buildDirectory
try {
    foreach ($extension in $extensions) {
        if (-not [IO.Path]::IsPathFullyQualified($extension) -or -not (Test-Path -LiteralPath $extension -PathType Leaf)) {
            throw "Provide an existing WiX extension DLL path: $extension"
        }
    }
    $arguments = @('build', $sourcePath, '-arch', $Architecture, '-o', $outputPath, '-pdbtype', 'none', '-intermediatefolder', $buildDirectory)
    # WiX 5's standalone `wix build` does not run ICE validation; that is a
    # separate `wix msi validate` command. Do not pass the WiX 3-only -sval.
    foreach ($extension in $extensions) {
        $arguments += '-ext', $extension
    }
    Invoke-MsiCompiler $arguments
} finally {
    Pop-Location
}
if (-not (Test-Path -LiteralPath $outputPath -PathType Leaf)) {
    throw 'Windows Installer compilation did not produce a package.'
}
$installer = New-Object -ComObject WindowsInstaller.Installer
$summary = $installer.SummaryInformation($outputPath, 0)
$template = $summary.Property(7)
if (($template -split ';')[0] -ne $Architecture) {
    throw "MSI template '$template' does not match the requested architecture '$Architecture'."
}
if (-not $SkipSigning) {
    if ($SignerPath) {
        & $SignerPath -Path $outputPath
    } else {
        throw 'Provide the authorized development or release signing script.'
    }
}
Write-Output "MSI: $outputPath"
if ($SetupOptions) {
    # Keep the MSI as a separate artifact and let the caller provide isolated setup staging.
    $SetupOptions.WixPath = $compiler
    $SetupOptions.Architecture = $Architecture
    $SetupOptions.MsiPath = $outputPath
    & (Join-Path $PSScriptRoot 'New-VibeWareSetup.ps1') @SetupOptions
}
