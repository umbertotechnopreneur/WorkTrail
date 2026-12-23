# Build a per-user MSI from a verified portable publish directory.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Name,
    [Parameter(Mandatory)][version]$Version,
    [Parameter(Mandatory)][ValidateSet('x64','arm64')][string]$Architecture,
    [Parameter(Mandatory)][string]$Executable,
    [Parameter(Mandatory)][guid]$UpgradeCode,
    [ValidateRange(1, 99999)][int]$MinimumWindowsBuild = 22000,
    [Parameter(Mandatory)][string]$WixPath,
    [string]$DotNetRuntimeIcon,
    [string]$HomeUrl,
    [string]$WindowsAppRuntimeVersion,
    [string]$WindowsAppRuntimeMetadataPath,
    [string]$PrerequisiteActionDll,
    [ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedThumbprint,
    [string]$SignerPath,
    [string[]]$Extensions = @(),
    [switch]$SuppressValidation,
    [hashtable]$SetupOptions,
    [switch]$DevelopmentSigning
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$payload = (Resolve-Path -LiteralPath $Source).Path
$target = [IO.Path]::GetFullPath($Output)
if ([IO.Path]::GetRelativePath($payload, $target) -notmatch '^\.\.([\\/]|$)' -and
    [IO.Path]::GetPathRoot($payload) -eq [IO.Path]::GetPathRoot($target)) {
    throw 'Place the installer output outside its payload.'
}
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
$artifactRoot = [IO.Path]::GetFullPath((Join-Path $repo 'artifacts'))
$workRoot = Join-Path $artifactRoot 'packaging'
[void][IO.Directory]::CreateDirectory($workRoot)
$work = [IO.Directory]::CreateDirectory((Join-Path $workRoot ('portable-msi-' + [guid]::NewGuid().ToString('N'))))
try {
    $sourceFile = Join-Path $work.FullName 'Package.wxs'
    $arch = $Architecture.ToLowerInvariant()
    $generatorArgs = @("$repo/scripts/ci/create-app-msi.py", 'portable', $Version.ToString(), $payload, $sourceFile,
        '--architecture', $arch, '--name', $Name, '--executable', $Executable,
        '--upgrade-code', $UpgradeCode.ToString(), '--minimum-build', $MinimumWindowsBuild)
    if ($DotNetRuntimeIcon) {
        $generatorArgs += @('--dotnet-runtime-icon', (Resolve-Path -LiteralPath $DotNetRuntimeIcon).Path)
    }
    if ($HomeUrl) { $generatorArgs += @('--home-url', $HomeUrl) }
    python -B @generatorArgs
    if ($LASTEXITCODE) { throw "Failed to generate installer source for $Name." }
    if ($WindowsAppRuntimeVersion) {
        if ($WindowsAppRuntimeVersion -notmatch '^2\.\d+\.\d+$') { throw 'Expected Windows App Runtime 2.x metadata version.' }
        if (!$PrerequisiteActionDll -or !$ExpectedThumbprint) { throw 'Provide the matching signed prerequisite action and certificate thumbprint.' }
        if (!$WindowsAppRuntimeMetadataPath) {
            $profileRoot = [Environment]::GetFolderPath('UserProfile')
            $WindowsAppRuntimeMetadataPath = Join-Path $profileRoot ".nuget/packages/microsoft.windowsappsdk.runtime/$WindowsAppRuntimeVersion/WindowsAppSDK-VersionInfo.json"
        }
        & "$repo/scripts/packaging/Add-VibeWareWinAppDetection.ps1" -Source $sourceFile -ActionDll $PrerequisiteActionDll `
            -MetadataPath $WindowsAppRuntimeMetadataPath -Architecture $arch -ExpectedThumbprint $ExpectedThumbprint -DevelopmentSigning:$DevelopmentSigning
    }
    & "$repo/scripts/packaging/Build-WindowsMsi.ps1" -Architecture $arch -WixPath $WixPath -Source $sourceFile -Output $target -IntermediateDirectory $work.FullName -SetupOptions $SetupOptions -SignerPath $SignerPath -Extensions $Extensions -SuppressValidation:$SuppressValidation
} finally {
    if ($work.Parent.FullName -ne $workRoot -or $work.Name -notlike 'portable-msi-*' -or $work.LinkType) {
        throw "Unexpected staging directory: $($work.FullName)"
    }
    Remove-Item -LiteralPath $work.FullName -Recurse -Force
}
