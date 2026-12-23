#requires -Version 7.0
# VBWR B
#
# Project: HoldMyTimezone
# Repository: https://github.com/umbertotechnopreneur/HoldMyTimezone
# Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
#
# VibeWare: Human intent, AI execution, and plenty of tokens
# Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
#
# Modified with AI: OpenAI Codex; added this header on 2026-10-10.
# Human guidance: Umberto Giacobbi; requested VibeWare branding.
#
# Copyright (c) 2026 Umberto Giacobbi
# License: MIT - see LICENSE
# SPDX-License-Identifier: MIT
#
# VBWR E

<#
.SYNOPSIS
Unified HoldMyTimezone repository utility entrypoint.

.DESCRIPTION
Runs repository build, test, packaging, installer, validation, asset, and helper
tasks from one agent-friendly CLI. With no arguments, opens an interactive
control center using the repository preflight, banner, footer, and menu flow.

.EXAMPLE
pwsh -NoProfile -File .\scripts\HoldMyTimezone.ps1

.EXAMPLE
pwsh -NoProfile -File .\scripts\HoldMyTimezone.ps1 -Action Test -Platform x64

.EXAMPLE
pwsh -NoProfile -File .\scripts\HoldMyTimezone.ps1 -Action CreateInstaller -Platform x64

.EXAMPLE
pwsh -NoProfile -File .\scripts\HoldMyTimezone.ps1 -Action CreateInstaller -Platform ARM64 -ReleaseVersion 1.2.3 -Unsigned -PackageOutputPath artifacts\releases\1.2.3\ARM64\packages -InstallerOutputPath artifacts\releases\1.2.3\HoldMyTimezone-1.2.3-ARM64-unsigned.msix

.EXAMPLE
pwsh -NoProfile -File .\scripts\HoldMyTimezone.ps1 -Action InstallDebugMsix -Platform x64 -ReleaseVersion 1.2.3.4
#>
[CmdletBinding()]
param(
    [ValidateSet(
        'Menu',
        'Preflight',
        'Restore',
        'Build',
        'Test',
        'ValidateStoreListing',
        'GenerateAssets',
        'PublishUnpackaged',
        'PackageMsix',
        'InstallDebugMsix',
        'CreateInstaller',
        'ProtectSecret',
        'ProtectSecretYubiKey',
        'BuildInfo'
    )]
    [string]$Action = 'Menu',

    [ValidateSet('x64', 'ARM64')]
    [string]$Platform = 'x64',

    [ValidateSet('Debug', 'Release', 'Debug-Unpackaged', 'Release-Unpackaged')]
    [string]$Configuration = 'Debug-Unpackaged',

    [switch]$WarnAsError,
    [switch]$AsJson,
    [switch]$SkipRestore,
    [switch]$SkipPackageBuild,
    [switch]$Help,
    [string]$ListingPath,
    [ValidateSet('Msix', 'Zip')]
    [string]$InstallerFormat = 'Msix',
    [string]$InstallerOutputPath,
    [string]$PackageOutputPath,
    [string]$PublishOutputPath,
    [ValidateSet('Local', 'Release')]
    [string]$SigningChannel = 'Local',
    [string]$ReleaseVersion = $env:HOLDMYTIMEZONE_RELEASE_VERSION,
    [switch]$Unsigned,
    [ValidateSet('Menu', 'Preflight', 'Protect', 'Reveal', 'Copy', 'PrintAndCopy', 'Inspect', 'SetupSlot', 'MigrateCredentialXml')]
    [string]$SecretToolAction = 'Menu',
    [string]$SecretPath,
    [string]$CredentialXmlPath,
    [string]$SecretName,
    [ValidateSet('1', '2')]
    [string]$Slot = '2',
    [switch]$Force,
    [switch]$SkipPause,
    [string]$VersionStatePath,
    [string]$OutputPath,
    [string]$PackageManifestPath,
    [string]$PackageManifestOutputPath,
    [string]$RuntimeIdentifier,
    [string]$PackageCertificateThumbprint,

    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$PassThruArguments = @()
)

#region Initialization

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:StartedAt = Get-Date
$script:ScriptName = Split-Path -Leaf $PSCommandPath
$script:RepositoryRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$script:InteractiveMode = $Action -eq 'Menu' -and $MyInvocation.BoundParameters.Count -eq 0 -and @($PassThruArguments).Count -eq 0
$script:PackageOutputDirectory = $null

if ($PSBoundParameters.ContainsKey('ReleaseVersion') -and [string]::IsNullOrEmpty($ReleaseVersion)) {
    throw 'ReleaseVersion must not be empty when supplied.'
}

if (-not [string]::IsNullOrEmpty($ReleaseVersion)) {
    if ($ReleaseVersion -cnotmatch '^(?<major>0|[1-9][0-9]{0,4})\.(?<minor>0|[1-9][0-9]{0,4})\.(?<patch>0|[1-9][0-9]{0,4})(?:\.(?<revision>0|[1-9][0-9]{0,4}))?$' -or
        [int]$Matches.major -gt 65534 -or [int]$Matches.minor -gt 65534 -or [int]$Matches.patch -gt 65534 -or
        (-not [string]::IsNullOrEmpty($Matches['revision']) -and [int]$Matches['revision'] -gt 65534) -or
        ([int]$Matches.major -eq 0 -and $Action -notin @('PublishUnpackaged', 'BuildInfo'))) {
        throw 'ReleaseVersion must be X.Y.Z or X.Y.Z.W with each component in the MSIX range and without leading zeros.'
    }

    if ($Action -notin @('PackageMsix', 'InstallDebugMsix', 'CreateInstaller', 'PublishUnpackaged', 'BuildInfo')) {
        throw 'ReleaseVersion is supported only for PackageMsix, InstallDebugMsix, CreateInstaller, PublishUnpackaged, and BuildInfo.'
    }
}

if ($Unsigned -and -not [string]::IsNullOrWhiteSpace($PackageCertificateThumbprint)) {
    throw 'Unsigned packaging cannot use PackageCertificateThumbprint.'
}

if ($Unsigned -and $Action -notin @('PackageMsix', 'CreateInstaller')) {
    throw 'Unsigned is supported only for PackageMsix and CreateInstaller.'
}

if ($SkipPackageBuild -and [string]::IsNullOrWhiteSpace($PackageOutputPath)) {
    throw 'SkipPackageBuild requires an explicit PackageOutputPath.'
}

#endregion

#region Console and initialization helpers

function Test-RunningInIdeTerminal {
    <#
    .SYNOPSIS
    Detects an IDE terminal while allowing the standalone Windows Terminal path.
    #>

    if ($env:WT_SESSION -or $env:WT_PROFILE_ID) {
        return $false
    }

    if ($env:TERM_PROGRAM -eq 'vscode' -or $env:VSCODE_PID -or $env:VSCODE_INJECTION) {
        return $true
    }

    return $false
}

function Clear-TerminalFull {
    <#
    .SYNOPSIS
    Clears terminal content and scrollback, with best-effort fallbacks for unsupported hosts.
    #>

    [CmdletBinding()]
    param()

    try {
        if (-not [Console]::IsOutputRedirected) {
            Write-Host "`e[3J`e[H`e[2J" -NoNewline
        }
        else {
            try {
                Clear-Host
            }
            catch {
            }
        }
    }
    catch {
        try {
            Clear-Host
        }
        catch {
        }
    }
}

function Initialize-SharedBootstrap {
    <#
    .SYNOPSIS
    Configures console encoding and optionally clears the interactive screen.
    #>

    [CmdletBinding()]
    param([switch]$ClearScreen)

    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    $OutputEncoding = [System.Text.Encoding]::UTF8

    if ($ClearScreen) {
        Clear-TerminalFull
    }
}

function Get-BannerLine {
    <#
    .SYNOPSIS
    Fits banner text within the requested width by truncating and padding it.
    #>

    param(
        [string]$Text,
        [int]$Width = 76
    )

    $trimmed = $Text.Trim()
    if ($trimmed.Length -gt ($Width - 4)) {
        $trimmed = $trimmed.Substring(0, $Width - 4)
    }

    return ('| ' + $trimmed.PadRight($Width - 4) + ' |')
}

function Show-Banner {
    <#
    .SYNOPSIS
    Prints the utility title and subtitle inside the shared console banner.
    #>

    [CmdletBinding()]
    param(
        [string]$Title = 'Shared PowerShell Utility',
        [string]$Subtitle = ''
    )

    $width = 76
    $border = '+' + ('-' * ($width - 2)) + '+'

    Write-Host $border -ForegroundColor DarkCyan
    Write-Host (Get-BannerLine -Text $Title -Width $width) -ForegroundColor Cyan
    if (-not [string]::IsNullOrWhiteSpace($Subtitle)) {
        Write-Host (Get-BannerLine -Text $Subtitle -Width $width) -ForegroundColor Gray
    }

    Write-Host $border -ForegroundColor DarkCyan
    Write-Host ''
}

function Write-Section {
    <#
    .SYNOPSIS
    Prints a section heading for an interactive operation.
    #>

    param([Parameter(Mandatory)][string]$Title)

    Write-Host $Title -ForegroundColor Yellow
    Write-Host (('-' * [Math]::Max($Title.Length, 12))) -ForegroundColor DarkGray
}

function Show-Footer {
    <#
    .SYNOPSIS
    Prints the completion status and elapsed time for the current operation.
    #>

    [CmdletBinding()]
    param(
        [string]$ScriptName = 'Script',
        [string]$Status = 'COMPLETED',
        [datetime]$StartTime = (Get-Date),
        [datetime]$EndTime = (Get-Date)
    )

    $elapsed = $EndTime - $StartTime
    $line = ('=' * 76)
    Write-Host ''
    Write-Host $line -ForegroundColor DarkGray
    Write-Host ("[{0}] {1}" -f $Status, $ScriptName) -ForegroundColor Green
    Write-Host ("Started: {0}" -f $StartTime.ToString('yyyy-MM-dd HH:mm:ss')) -ForegroundColor Gray
    Write-Host ("Ended:   {0}" -f $EndTime.ToString('yyyy-MM-dd HH:mm:ss')) -ForegroundColor Gray
    Write-Host ("Elapsed: {0:mm\:ss}" -f $elapsed) -ForegroundColor Gray
    Write-Host $line -ForegroundColor DarkGray
}

function Show-FooterError {
    <#
    .SYNOPSIS
    Prints the failure details and elapsed time for the current operation.
    #>

    [CmdletBinding()]
    param(
        [string]$ScriptName = 'Script',
        [string]$ErrorMessage = 'Unknown error',
        [datetime]$StartTime = (Get-Date),
        [datetime]$EndTime = (Get-Date)
    )

    $elapsed = $EndTime - $StartTime
    $line = ('=' * 76)
    Write-Host ''
    Write-Host $line -ForegroundColor DarkRed
    Write-Host ("[FAILED] {0}" -f $ScriptName) -ForegroundColor Red
    Write-Host $ErrorMessage -ForegroundColor Yellow
    Write-Host ("Started: {0}" -f $StartTime.ToString('yyyy-MM-dd HH:mm:ss')) -ForegroundColor Gray
    Write-Host ("Ended:   {0}" -f $EndTime.ToString('yyyy-MM-dd HH:mm:ss')) -ForegroundColor Gray
    Write-Host ("Elapsed: {0:mm\:ss}" -f $elapsed) -ForegroundColor Gray
    Write-Host $line -ForegroundColor DarkRed
}

function Read-MenuChoice {
    <#
    .SYNOPSIS
    Repeats the prompt until the user selects an allowed menu entry.
    #>

    param(
        [string]$Prompt = 'Select',
        [string[]]$AllowedChoices = @()
    )

    while ($true) {
        $choice = Read-Host $Prompt
        if ($AllowedChoices.Count -eq 0 -or $choice -in $AllowedChoices) {
            return $choice
        }

        Write-Host ("Valid choices: {0}" -f ($AllowedChoices -join ', ')) -ForegroundColor Yellow
    }
}

function Wait-ForEnter {
    <#
    .SYNOPSIS
    Pauses interactive output until the user is ready to continue.
    #>

    param([string]$Prompt = 'Press Enter to continue')

    [void](Read-Host $Prompt)
}

function Write-MenuItem {
    <#
    .SYNOPSIS
    Prints one menu key and its action label.
    #>

    param(
        [Parameter(Mandatory)][string]$Key,
        [Parameter(Mandatory)][string]$Label
    )

    Write-Host ("[{0}] {1}" -f $Key, $Label) -ForegroundColor White
}

function Invoke-CommonPreflight {
    <#
    .SYNOPSIS
    Checks the host and repository prerequisites needed by the command-line utilities.
    #>

    [CmdletBinding()]
    param(
        [string]$Title = 'Preflight',
        [string[]]$RequiredCommands = @(),
        [string[]]$RequiredFiles = @(),
        [switch]$RequireClipboard,
        [scriptblock]$ValidationScript
    )

    $checks = [System.Collections.Generic.List[object]]::new()
    $checks.Add([pscustomobject]@{
        Check = 'PowerShell'
        Status = if ($PSVersionTable.PSVersion.Major -ge 7) {
            'OK'
        } else {
            'FAIL'
        }
        Details = ("Detected {0}" -f $PSVersionTable.PSVersion)
    })

    foreach ($commandName in $RequiredCommands) {
        $command = Get-Command -Name $commandName -ErrorAction SilentlyContinue | Select-Object -First 1
        $checks.Add([pscustomobject]@{
            Check = "Command: $commandName"
            Status = if ($command) {
                'OK'
            } else {
                'FAIL'
            }
            Details = if ($command) {
                $command.Source
            } else {
                'Not found'
            }
        })
    }

    foreach ($filePath in $RequiredFiles) {
        $exists = Test-Path -LiteralPath $filePath -PathType Leaf
        $checks.Add([pscustomobject]@{
            Check = "File: $(Split-Path -Leaf $filePath)"
            Status = if ($exists) {
                'OK'
            } else {
                'FAIL'
            }
            Details = $filePath
        })
    }

    if ($RequireClipboard) {
        $clipboardCommand = Get-Command -Name Set-Clipboard -ErrorAction SilentlyContinue | Select-Object -First 1
        $checks.Add([pscustomobject]@{
            Check = 'Clipboard'
            Status = if ($clipboardCommand) {
                'OK'
            } else {
                'FAIL'
            }
            Details = if ($clipboardCommand) {
                $clipboardCommand.Source
            } else {
                'Set-Clipboard not available'
            }
        })
    }

    if ($ValidationScript) {
        try {
            & $ValidationScript
            $checks.Add([pscustomobject]@{
                Check = 'Credential probe'
                Status = 'OK'
                Details = 'Credential decrypted successfully for the current Windows user.'
            })
        }
        catch {
            $checks.Add([pscustomobject]@{
                Check = 'Credential probe'
                Status = 'FAIL'
                Details = $_.Exception.Message
            })
        }
    }

    Write-Section -Title $Title
    $checks | Format-Table -AutoSize | Out-String | Write-Host

    return -not ($checks.Status -contains 'FAIL')
}

#endregion

#region Build and packaging implementation

function Resolve-HoldMyTimezonePath {
    <#
    .SYNOPSIS
    Expands environment variables and resolves relative paths against the repository.
    #>

    param(
        [Parameter(Mandatory)][string]$Path,
        [string]$BasePath = $script:RepositoryRoot
    )

    $expanded = [Environment]::ExpandEnvironmentVariables($Path.Trim())
    if ([System.IO.Path]::IsPathRooted($expanded)) {
        return [System.IO.Path]::GetFullPath($expanded)
    }

    return [System.IO.Path]::GetFullPath((Join-Path $BasePath $expanded))
}

function Get-HoldMyTimezoneRuntimeIdentifier {
    <#
    .SYNOPSIS
    Maps the selected architecture to its Windows runtime identifier.
    #>

    param([Parameter(Mandatory)][string]$TargetPlatform)

    return "win-$($TargetPlatform.ToLowerInvariant())"
}

function Get-HoldMyTimezonePackageConfiguration {
    <#
    .SYNOPSIS
    Maps an unpackaged build configuration to the corresponding MSIX configuration.
    #>

    # Packaging uses the MSIX configurations even when the general utility defaults to unpackaged builds.
    switch ($Configuration) {
        'Debug' {
            return 'Debug'
        }
        'Release' {
            return 'Release'
        }
        'Debug-Unpackaged' {
            return 'Debug'
        }
        'Release-Unpackaged' {
            return 'Release'
        }
        default {
            throw "Unsupported MSIX package configuration: $Configuration"
        }
    }
}

function Get-HoldMyTimezonePackagePublisher {
    <#
    .SYNOPSIS
    Reads the publisher identity from the source package manifest.
    #>

    $manifestPath = Join-Path $script:RepositoryRoot 'HoldMyTimezone\Package.appxmanifest'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "Package manifest not found: $manifestPath"
    }

    [xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw
    $publisher = $manifest.Package.Identity.Publisher
    if ([string]::IsNullOrWhiteSpace($publisher)) {
        throw "Package manifest has no Identity Publisher: $manifestPath"
    }

    return $publisher
}

function Invoke-NativeCommand {
    <#
    .SYNOPSIS
    Runs a native tool and reports a nonzero exit code as an operation failure.
    #>

    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$Arguments
    )

    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "$FilePath $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Write-Utf8Json {
    <#
    .SYNOPSIS
    Writes JSON with UTF-8 encoding after creating its destination directory.
    #>

    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][object]$Value
    )

    $directory = Split-Path -Parent $Path
    if (-not [string]::IsNullOrWhiteSpace($directory)) {
        [System.IO.Directory]::CreateDirectory($directory) | Out-Null
    }

    $json = $Value | ConvertTo-Json -Depth 8
    [System.IO.File]::WriteAllText($Path, $json + [Environment]::NewLine, [System.Text.UTF8Encoding]::new($false))
}

function Invoke-HoldMyTimezonePreflight {
    <#
    .SYNOPSIS
    Collects and reports the prerequisites for the selected repository operation.
    #>

    $requiredFiles = @(
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone.slnx'),
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone\HoldMyTimezone.csproj')
    )

    $ok = Invoke-CommonPreflight `
        -Title 'HoldMyTimezone preflight' `
        -RequiredCommands @('pwsh', 'git', 'dotnet') `
        -RequiredFiles $requiredFiles

    if (-not $ok) {
        throw 'HoldMyTimezone preflight failed.'
    }
}

function Invoke-HoldMyTimezoneRestore {
    <#
    .SYNOPSIS
    Restores the solution dependencies through the shared native-command runner.
    #>

    Invoke-NativeCommand -FilePath 'dotnet' -Arguments @('restore', (Join-Path $script:RepositoryRoot 'HoldMyTimezone.slnx'))
}

function Assert-HoldMyTimezoneSolutionConfiguration {
    <#
    .SYNOPSIS
    Rejects a build configuration that the solution does not support.
    #>

    if ($Configuration -notin @('Debug-Unpackaged', 'Release-Unpackaged')) {
        throw "Build and Test require a solution configuration: Debug-Unpackaged or Release-Unpackaged. Received: $Configuration"
    }
}

function Invoke-HoldMyTimezoneBuild {
    <#
    .SYNOPSIS
    Builds the solution with the selected architecture and warning policy.
    #>

    Assert-HoldMyTimezoneSolutionConfiguration

    $arguments = @(
        'build',
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone.slnx'),
        '--configuration',
        $Configuration,
        '--no-restore',
        "-p:Platform=$Platform"
    )
    if ($WarnAsError) {
        $arguments += '-warnaserror'
    }

    Invoke-NativeCommand -FilePath 'dotnet' -Arguments $arguments
}

function Invoke-HoldMyTimezoneTest {
    <#
    .SYNOPSIS
    Runs the repository tests with the selected build configuration.
    #>

    Assert-HoldMyTimezoneSolutionConfiguration

    $arguments = @(
        'test',
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone.slnx'),
        '--configuration',
        $Configuration,
        '--no-build',
        '--no-restore',
        "-p:Platform=$Platform"
    )
    if ($WarnAsError) {
        $arguments += '-warnaserror'
    }

    Invoke-NativeCommand -FilePath 'dotnet' -Arguments $arguments
}



function Assert-Condition {
    <#
    .SYNOPSIS
    Stops the current operation when a required condition is not satisfied.
    #>

    param(
        [Parameter(Mandatory)][bool]$Condition,
        [Parameter(Mandatory)][string]$Message
    )

    if (-not $Condition) {
        throw $Message
    }
}

function Assert-Text {
    <#
    .SYNOPSIS
    Requires a nonempty text value before further validation.
    #>

    param(
        [Parameter(Mandatory)][string]$Value,
        [Parameter(Mandatory)][string]$Name,
        [int]$MaximumLength = 2000
    )

    Assert-Condition -Condition (-not [string]::IsNullOrWhiteSpace($Value)) -Message "$Name must not be empty."
    Assert-Condition -Condition ($Value.Length -le $MaximumLength) -Message "$Name is longer than $MaximumLength characters."
}

function Assert-Url {
    <#
    .SYNOPSIS
    Validates a URL required by the Store listing contract.
    #>

    param(
        [Parameter(Mandatory)][string]$Value,
        [Parameter(Mandatory)][string]$Name
    )

    $uri = $null
    $isValid = [Uri]::TryCreate($Value, [UriKind]::Absolute, [ref]$uri)
    Assert-Condition -Condition ($isValid -and $uri.Scheme -in @('http', 'https')) -Message "$Name must be an absolute HTTP or HTTPS URL."
}

function Assert-UniqueJsonProperties {
    <#
    .SYNOPSIS
    Walks JSON objects and arrays to reject duplicate property names.
    #>

    param(
        [Parameter(Mandatory)][System.Text.Json.JsonElement]$Element,
        [Parameter(Mandatory)][string]$Path
    )

    if ($Element.ValueKind -eq [System.Text.Json.JsonValueKind]::Object) {
        $propertyNames = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($property in $Element.EnumerateObject()) {
            $propertyPath = "$Path.$($property.Name)"
            Assert-Condition -Condition ($propertyNames.Add($property.Name)) -Message "Duplicate JSON property '$propertyPath'."
            Assert-UniqueJsonProperties -Element $property.Value -Path $propertyPath
        }

        return
    }

    if ($Element.ValueKind -eq [System.Text.Json.JsonValueKind]::Array) {
        $index = 0
        foreach ($item in $Element.EnumerateArray()) {
            Assert-UniqueJsonProperties -Element $item -Path "$Path[$index]"
            $index++
        }
    }
}

function Assert-ValidUniqueJsonDocument {
    <#
    .SYNOPSIS
    Parses JSON and validates duplicate properties before consuming the document.
    #>

    param([Parameter(Mandatory)][string]$Json)

    $document = $null
    try {
        $document = [System.Text.Json.JsonDocument]::Parse($Json)
        Assert-UniqueJsonProperties -Element $document.RootElement -Path '$'
    }
    catch [System.Text.Json.JsonException] {
        throw "Store listing is not valid JSON: $($_.Exception.Message)"
    }
    finally {
        if ($null -ne $document) {
            $document.Dispose()
        }
    }
}

function Invoke-HoldMyTimezoneStoreListingValidation {
    <#
    .SYNOPSIS
    Checks Store listing fields and referenced assets against the publishing contract.
    #>

    Assert-Condition -Condition (-not [string]::IsNullOrWhiteSpace($ListingPath)) -Message 'Specify -ListingPath for the private Store listing outside this repository.'
    $pathToValidate = Resolve-HoldMyTimezonePath -Path $ListingPath
    $resolvedPath = (Resolve-Path -LiteralPath $pathToValidate).Path
    $repositoryRoot = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $resolvedPath) '..'))
    $raw = Get-Content -LiteralPath $resolvedPath -Raw
    Assert-ValidUniqueJsonDocument -Json $raw
    $listing = $raw | ConvertFrom-Json -ErrorAction Stop

    Assert-Condition -Condition ($listing.schemaVersion -eq 1) -Message 'Unsupported Store listing schemaVersion.'
    Assert-Text -Value $listing.product.name -Name 'product.name' -MaximumLength 80
    Assert-Text -Value $listing.product.publisher -Name 'product.publisher' -MaximumLength 120
    Assert-Text -Value $listing.product.category -Name 'product.category' -MaximumLength 120

    foreach ($property in @('sourceCodeUrl', 'publisherUrl', 'privacyPolicyUrl', 'supportUrl')) {
        Assert-Url -Value $listing.product.$property -Name "product.$property"
    }

    $requiredLocales = @('en-US', 'it-IT', 'fr-FR', 'de-DE', 'es-ES', 'zh-Hans', 'vi-VN', 'ko-KR', 'pt-PT', 'pt-BR')
    $locales = @($listing.locales.PSObject.Properties)
    $localeNames = @($locales.Name)
    Assert-Condition -Condition ($localeNames.Count -eq $requiredLocales.Count) -Message "Store listing must contain exactly these locales: $($requiredLocales -join ', ')."
    for ($localeIndex = 0; $localeIndex -lt $requiredLocales.Count; $localeIndex++) {
        Assert-Condition -Condition ($localeNames[$localeIndex] -ceq $requiredLocales[$localeIndex]) -Message "Store locale '$($localeNames[$localeIndex])' is missing, out of order, or non-canonical; expected '$($requiredLocales[$localeIndex])'."
    }

    foreach ($locale in $locales) {
        $copy = $locale.Value
        Assert-Text -Value $copy.displayName -Name "locales.$($locale.Name).displayName" -MaximumLength 80
        Assert-Text -Value $copy.subtitle -Name "locales.$($locale.Name).subtitle" -MaximumLength 200
        Assert-Text -Value $copy.shortDescription -Name "locales.$($locale.Name).shortDescription" -MaximumLength 1000
        Assert-Text -Value $copy.description -Name "locales.$($locale.Name).description" -MaximumLength 10000

        $features = @($copy.features)
        Assert-Condition -Condition ($features.Count -gt 0) -Message "locales.$($locale.Name).features must contain at least one feature."
        foreach ($feature in $features) {
            Assert-Text -Value $feature -Name "locales.$($locale.Name).feature" -MaximumLength 300
        }
    }

    $screenshotDirectory = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $listing.screenshots.directory.Replace('/', '\')))
    $screenshotRoot = $screenshotDirectory.TrimEnd('\') + '\'
    Assert-Condition -Condition (Test-Path -LiteralPath $screenshotDirectory -PathType Container) -Message "Screenshot directory not found: $screenshotDirectory"

    foreach ($item in @($listing.screenshots.items)) {
        Assert-Text -Value $item.path -Name 'screenshots.items.path' -MaximumLength 260
        Assert-Text -Value $item.locale -Name 'screenshots.items.locale' -MaximumLength 20
        Assert-Condition -Condition ($localeNames -ccontains $item.locale) -Message "Screenshot locale '$($item.locale)' is not a canonical Store listing locale."
        Assert-Text -Value $item.caption -Name 'screenshots.items.caption' -MaximumLength 300
        Assert-Text -Value $item.purpose -Name 'screenshots.items.purpose' -MaximumLength 300

        $relativePath = $item.path.Replace('/', '\')
        $candidate = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $relativePath))
        Assert-Condition -Condition ($candidate.StartsWith($screenshotRoot, [StringComparison]::OrdinalIgnoreCase)) -Message "Screenshot path escapes the screenshot directory: $($item.path)"
        Assert-Condition -Condition (Test-Path -LiteralPath $candidate -PathType Leaf) -Message "Screenshot file not found: $candidate"
    }

    $expectedPublishingProperties = @('partnerCenterProductId', 'partnerCenterMetadataPath')
    $publishingProperties = @($listing.publishing.PSObject.Properties.Name)
    Assert-Condition -Condition ($publishingProperties.Count -eq $expectedPublishingProperties.Count) -Message 'Store publishing configuration contains missing or unsupported properties.'
    for ($publishingIndex = 0; $publishingIndex -lt $expectedPublishingProperties.Count; $publishingIndex++) {
        Assert-Condition -Condition ($publishingProperties[$publishingIndex] -ceq $expectedPublishingProperties[$publishingIndex]) -Message "Unsupported Store publishing property '$($publishingProperties[$publishingIndex])'."
    }

    $partnerCenterProductId = [string]$listing.publishing.partnerCenterProductId
    if (-not [string]::IsNullOrWhiteSpace($partnerCenterProductId)) {
        Assert-Text -Value $partnerCenterProductId -Name 'publishing.partnerCenterProductId' -MaximumLength 64
        Assert-Condition -Condition ($partnerCenterProductId -cmatch '^[A-Z0-9]+$') -Message 'publishing.partnerCenterProductId must contain only uppercase ASCII letters and digits.'
    }

    Assert-Text -Value $listing.publishing.partnerCenterMetadataPath -Name 'publishing.partnerCenterMetadataPath' -MaximumLength 260
    $metadataPath = [System.IO.Path]::GetFullPath((Join-Path $repositoryRoot $listing.publishing.partnerCenterMetadataPath.Replace('/', '\')))
    $repositoryRootPrefix = $repositoryRoot.TrimEnd('\') + '\'
    Assert-Condition -Condition ($metadataPath.StartsWith($repositoryRootPrefix, [StringComparison]::OrdinalIgnoreCase)) -Message 'Partner Center metadata path must stay inside the repository.'

    $secretPattern = '(?i)(sk-[A-Za-z0-9]|clientSecret|accessToken|api[_-]?key\s*[:=]\s*["''][^"'']+)'
    Assert-Condition -Condition ($raw -notmatch $secretPattern) -Message 'Store listing appears to contain a credential or access token.'
    $vendorPattern = '(?i)\b(OpenAI|OpenRouter|Anthropic|Claude|Gemini)\b'
    Assert-Condition -Condition ($raw -notmatch $vendorPattern) -Message 'Store listing must describe shared AI features using vendor-agnostic wording.'

    Write-Host "Store listing validation passed: $resolvedPath"
    Write-Host "Locales: $($locales.Name -join ', ')"
    Write-Host "Screenshots declared: $(@($listing.screenshots.items).Count)"
}

function Invoke-HoldMyTimezoneAssetGeneration {
    <#
    .SYNOPSIS
    Generates package and Store artwork using the repository drawing definitions.
    #>

    $python = Get-Command -Name 'python' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $python) {
        $python = Get-Command -Name 'py' -ErrorAction SilentlyContinue | Select-Object -First 1
    }

    if (-not $python) {
        throw 'Python was not found on PATH.'
    }

    $assetGenerator = @'
"""Generate Microsoft Store-ready HoldMyTimezone visual assets from the approved artwork."""

import os
from pathlib import Path

from PIL import Image


ROOT = Path(os.environ["HOLDMYTIMEZONE_REPOSITORY_ROOT"])
ASSETS = ROOT / "HoldMyTimezone" / "Assets"
REFERENCE = ROOT / "design" / "branding" / "holdmytimezone-icon-reference.png"
SCALES = (100, 125, 150, 200, 400)
TARGET_SIZES = (16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256)
def _extract_icon(source):
    # The approved reference is an RGB image on black. Recover its alpha and
    # un-matte antialiased edges before generating transparent Windows assets.
    icon = source.convert("RGBA")
    pixels = icon.load()
    for y in range(icon.height):
        for x in range(icon.width):
            red, green, blue, _ = pixels[x, y]
            strength = max(red, green, blue)
            if strength <= 2:
                pixels[x, y] = (0, 0, 0, 0)
            else:
                pixels[x, y] = (
                    min(255, round(red * 255 / strength)),
                    min(255, round(green * 255 / strength)),
                    min(255, round(blue * 255 / strength)),
                    strength,
                )

    bounds = icon.getbbox()
    if not bounds:
        raise ValueError("Approved HoldMyTimezone artwork contains no visible icon")
    return icon.crop(bounds)


def _light_theme_icon(icon):
    themed = icon.copy()
    pixels = themed.load()
    for y in range(themed.height):
        for x in range(themed.width):
            red, green, blue, alpha = pixels[x, y]
            if alpha == 0:
                continue
            color = (110, 86, 210) if blue > red + 24 else (16, 21, 38)
            pixels[x, y] = (*color, alpha)
    return themed


def _pixel_size(base_size, scale):
    return (base_size * scale + 50) // 100


def _fit(icon, size, padding=0.20):
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    available_width = max(1, round(size[0] * (1 - padding * 2)))
    available_height = max(1, round(size[1] * (1 - padding * 2)))
    fitted = icon.copy()
    fitted.thumbnail((available_width, available_height), Image.Resampling.LANCZOS)
    offset = ((size[0] - fitted.width) // 2, (size[1] - fitted.height) // 2)
    canvas.alpha_composite(fitted, offset)
    return canvas


def _themed_canvas(size, icon, theme):
    backgrounds = {"default": "#101526", "dark": "#222238", "light": "#F8F4ED"}
    canvas = Image.new("RGBA", size, backgrounds[theme])
    fitted = _fit(icon, size, 0.14)
    canvas.alpha_composite(fitted)
    return canvas


def _save(image, path):
    image.save(path, format="PNG")


def _clear_previous_assets():
    for pattern in (
        "HoldMyTimezoneSquare44Logo*.png",
        "HoldMyTimezoneSquare150Logo*.png",
        "HoldMyTimezoneStoreLogo*.png",
        "HoldMyTimezoneWide310x150Logo*.png",
        "HoldMyTimezoneSplashScreen*.png",
    ):
        for path in ASSETS.glob(pattern):
            path.unlink()
    icon_file = ASSETS / "HoldMyTimezoneIcon.ico"
    if icon_file.exists():
        icon_file.unlink()
    for name in (
        "LockScreenLogo.scale-200.png",
        "SplashScreen.scale-200.png",
        "Square150x150Logo.scale-200.png",
        "Square44x44Logo.scale-200.png",
        "Square44x44Logo.targetsize-24_altform-unplated.png",
        "StoreLogo.png",
        "Wide310x150Logo.scale-200.png",
    ):
        path = ASSETS / name
        if path.exists():
            path.unlink()


def _write_square_assets(master, compact, light_master, light_compact):
    _save(_fit(compact, (44, 44), 0.08), ASSETS / "HoldMyTimezoneSquare44Logo.png")
    _save(_fit(master, (150, 150)), ASSETS / "HoldMyTimezoneSquare150Logo.png")
    _save(_themed_canvas((50, 50), master, "default"), ASSETS / "HoldMyTimezoneStoreLogo.png")

    for scale in SCALES:
        _save(_fit(compact, (_pixel_size(44, scale),) * 2, 0.08), ASSETS / f"HoldMyTimezoneSquare44Logo.scale-{scale}.png")
        _save(_fit(light_compact, (_pixel_size(44, scale),) * 2, 0.08), ASSETS / f"HoldMyTimezoneSquare44Logo.scale-{scale}_altform-colorful_theme-light.png")
        _save(_fit(compact, (_pixel_size(44, scale),) * 2, 0.08), ASSETS / f"HoldMyTimezoneSquare44Logo.scale-{scale}_altform-colorful_theme-dark.png")
        _save(_fit(master, (_pixel_size(150, scale),) * 2), ASSETS / f"HoldMyTimezoneSquare150Logo.scale-{scale}.png")
        _save(_fit(light_master, (_pixel_size(150, scale),) * 2), ASSETS / f"HoldMyTimezoneSquare150Logo.scale-{scale}_altform-colorful_theme-light.png")
        _save(_fit(master, (_pixel_size(150, scale),) * 2), ASSETS / f"HoldMyTimezoneSquare150Logo.scale-{scale}_altform-colorful_theme-dark.png")
        store_size = (_pixel_size(50, scale),) * 2
        _save(_themed_canvas(store_size, master, "default"), ASSETS / f"HoldMyTimezoneStoreLogo.scale-{scale}.png")
        _save(_themed_canvas(store_size, light_master, "light"), ASSETS / f"HoldMyTimezoneStoreLogo.scale-{scale}_altform-colorful_theme-light.png")
        _save(_themed_canvas(store_size, master, "dark"), ASSETS / f"HoldMyTimezoneStoreLogo.scale-{scale}_altform-colorful_theme-dark.png")

    for size in TARGET_SIZES:
        source = master if size == 256 else compact
        icon = _fit(source, (size, size), 0.08)
        _save(icon, ASSETS / f"HoldMyTimezoneSquare44Logo.targetsize-{size}.png")
        _save(icon, ASSETS / f"HoldMyTimezoneSquare44Logo.targetsize-{size}_altform-unplated.png")
        _save(_fit(light_master if size == 256 else light_compact, (size, size), 0.08), ASSETS / f"HoldMyTimezoneSquare44Logo.targetsize-{size}_altform-lightunplated.png")


def _write_wide_and_splash_assets(master, light_master):
    _save(_themed_canvas((310, 150), master, "default"), ASSETS / "HoldMyTimezoneWide310x150Logo.png")
    _save(_themed_canvas((620, 300), master, "default"), ASSETS / "HoldMyTimezoneSplashScreen.png")

    for scale in SCALES:
        wide_size = (_pixel_size(310, scale), _pixel_size(150, scale))
        splash_size = (_pixel_size(620, scale), _pixel_size(300, scale))
        _save(_themed_canvas(wide_size, master, "default"), ASSETS / f"HoldMyTimezoneWide310x150Logo.scale-{scale}.png")
        _save(_themed_canvas(wide_size, light_master, "light"), ASSETS / f"HoldMyTimezoneWide310x150Logo.scale-{scale}_altform-colorful_theme-light.png")
        _save(_themed_canvas(wide_size, master, "dark"), ASSETS / f"HoldMyTimezoneWide310x150Logo.scale-{scale}_altform-colorful_theme-dark.png")
        _save(_themed_canvas(splash_size, master, "default"), ASSETS / f"HoldMyTimezoneSplashScreen.scale-{scale}.png")
        _save(_themed_canvas(splash_size, light_master, "light"), ASSETS / f"HoldMyTimezoneSplashScreen.scale-{scale}_altform-colorful_theme-light.png")
        _save(_themed_canvas(splash_size, master, "dark"), ASSETS / f"HoldMyTimezoneSplashScreen.scale-{scale}_altform-colorful_theme-dark.png")


def _write_template_compatibility_assets(master, compact):
    _save(_fit(compact, (88, 88), 0.08), ASSETS / "Square44x44Logo.scale-200.png")
    _save(_fit(compact, (24, 24), 0.08), ASSETS / "Square44x44Logo.targetsize-24_altform-unplated.png")
    _save(_fit(master, (300, 300)), ASSETS / "Square150x150Logo.scale-200.png")
    _save(_themed_canvas((50, 50), master, "default"), ASSETS / "StoreLogo.png")
    _save(_themed_canvas((620, 300), master, "default"), ASSETS / "Wide310x150Logo.scale-200.png")
    _save(_themed_canvas((1240, 600), master, "default"), ASSETS / "SplashScreen.scale-200.png")
    _save(_fit(compact, (48, 48), 0.08), ASSETS / "LockScreenLogo.scale-200.png")


def _write_ico(master, compact):
    frames = [_fit(master if size == 256 else compact, (size, size), 0.08) for size in TARGET_SIZES]
    frames[-1].save(ASSETS / "HoldMyTimezoneIcon.ico", format="ICO", sizes=[(size, size) for size in TARGET_SIZES], append_images=frames[:-1])


def main():
    if not REFERENCE.is_file():
        raise FileNotFoundError(f"Approved HoldMyTimezone artwork is missing: {REFERENCE}")

    ASSETS.mkdir(parents=True, exist_ok=True)
    source = Image.open(REFERENCE)
    master = _extract_icon(source)
    compact = master
    light_master = _light_theme_icon(master)
    light_compact = light_master
    _clear_previous_assets()
    _write_square_assets(master, compact, light_master, light_compact)
    _write_wide_and_splash_assets(master, light_master)
    _write_template_compatibility_assets(master, compact)
    _write_ico(master, compact)


if __name__ == "__main__":
    main()
'@

    $previousRoot = $env:HOLDMYTIMEZONE_REPOSITORY_ROOT
    $env:HOLDMYTIMEZONE_REPOSITORY_ROOT = $script:RepositoryRoot
    try {
        Invoke-NativeCommand -FilePath $python.Source -Arguments @('-c', $assetGenerator)
    }
    finally {
        if ($null -eq $previousRoot) {
            Remove-Item Env:\HOLDMYTIMEZONE_REPOSITORY_ROOT -ErrorAction SilentlyContinue
        }
        else {
            $env:HOLDMYTIMEZONE_REPOSITORY_ROOT = $previousRoot
        }
    }
}



function Invoke-HoldMyTimezoneUnpackagedPublish {
    <#
    .SYNOPSIS
    Publishes the selected source configuration into the requested output directory.
    #>

    $runtime = Get-HoldMyTimezoneRuntimeIdentifier -TargetPlatform $Platform
    $artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $script:RepositoryRoot 'artifacts'))
    $versionDirectory = if ([string]::IsNullOrEmpty($ReleaseVersion)) {
        'local'
    } else {
        $ReleaseVersion
    }
    $candidate = if ([string]::IsNullOrWhiteSpace($PublishOutputPath)) {
        $invocationDirectory = '{0}-{1}' -f (Get-Date -Format 'yyyyMMdd-HHmmss'), [Guid]::NewGuid().ToString('N')
        Join-Path $artifactsRoot "unpackaged\$versionDirectory\$Platform\$invocationDirectory"
    }
    else {
        Resolve-HoldMyTimezonePath -Path $PublishOutputPath
    }
    $publishDirectory = [System.IO.Path]::GetFullPath($candidate).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
    $requiredPrefix = $artifactsRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $publishDirectory.StartsWith($requiredPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Unpackaged publish output escaped the repository artifacts directory: $publishDirectory"
    }
    for ($ancestor = $publishDirectory; $ancestor.Length -ge $artifactsRoot.Length; $ancestor = Split-Path -Parent $ancestor) {
        if ((Test-Path -LiteralPath $ancestor) -and
            ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unpackaged output cannot pass through a symbolic link or junction: $ancestor"
        }
    }
    if ((Test-Path -LiteralPath $publishDirectory) -and @(Get-ChildItem -LiteralPath $publishDirectory -Force).Count -gt 0) {
        # Publishing into a used directory can retain stale native files; never replace an existing artifact.
        throw "Unpackaged publish output directory must be empty: $publishDirectory"
    }
    $arguments = @(
        'publish',
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone\HoldMyTimezone.csproj'),
        '-c',
        'Release-Unpackaged',
        "-p:Platform=$Platform",
        '-r',
        $runtime,
        '--self-contained',
        'false',
        '-p:WindowsAppSDKSelfContained=false',
        '--no-restore',
        '--output',
        $publishDirectory
    )

    if (-not [string]::IsNullOrEmpty($ReleaseVersion)) {
        $arguments += @("-p:HoldMyTimezoneReleaseVersion=$ReleaseVersion", "-p:Version=$ReleaseVersion")
    }

    Invoke-NativeCommand -FilePath 'dotnet' -Arguments $arguments
    if (-not (Test-Path -LiteralPath (Join-Path $publishDirectory 'HoldMyTimezone.exe') -PathType Leaf)) {
        throw 'Unpackaged publish completed without producing HoldMyTimezone.exe.'
    }
    if ($IsWindows -and ($SigningChannel -eq 'Release' -or $env:GITHUB_ACTIONS -ne 'true')) {
        & (Join-Path $script:RepositoryRoot 'scripts/packaging/Sign-VibeWareOfficialFile.ps1') -Path (Join-Path $publishDirectory 'HoldMyTimezone.exe')
    }
    Write-Host "Portable application files ready: $publishDirectory" -ForegroundColor Green
}

function Resolve-HoldMyTimezonePackageCertificate {
    <#
    .SYNOPSIS
    Resolves the signing certificate required by the selected packaging mode.
    #>

    if ([string]::IsNullOrWhiteSpace($PackageCertificateThumbprint)) {
        $publisher = Get-HoldMyTimezonePackagePublisher
        throw "Signed MSIX packaging requires PackageCertificateThumbprint. Its certificate Subject must exactly match the manifest Publisher '$publisher'."
    }

    $normalizedThumbprint = $PackageCertificateThumbprint.Replace(' ', '').ToUpperInvariant()
    $certificate = Get-ChildItem Cert:\CurrentUser\My -ErrorAction Stop |
        Where-Object { $_.Thumbprint -eq $normalizedThumbprint -and $_.HasPrivateKey } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -eq $certificate) {
        throw "Package certificate with thumbprint '$PackageCertificateThumbprint' was not found in Cert:\CurrentUser\My or has no private key."
    }

    if ($certificate.NotAfter -le (Get-Date)) {
        throw "Package certificate '$($certificate.Thumbprint)' is expired."
    }

    $publisher = Get-HoldMyTimezonePackagePublisher
    if ($certificate.Subject -cne $publisher) {
        throw "Package certificate Subject '$($certificate.Subject)' must exactly match the manifest Publisher '$publisher'."
    }
    if ($certificate.Issuer -notmatch 'Certum' -or $certificate.Subject -notmatch 'Open Source Developer Umberto Giacobbi') {
        throw 'Local signed MSIX packages require the owner''s personal Certum certificate; the package publisher must also match.'
    }

    Write-Host "Using package signing certificate $($certificate.Thumbprint) ($($certificate.Subject))." -ForegroundColor DarkCyan
    return $certificate
}

function Assert-HoldMyTimezonePackageIntegrity {
    <#
    .SYNOPSIS
    Validates the package contents and identity before accepting the generated MSIX.
    #>

    param([Parameter(Mandatory)][System.IO.FileInfo]$PackageFile)

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($PackageFile.FullName)
    try {
        $entries = @{}
        foreach ($entry in $archive.Entries) {
            $entries[$entry.FullName.Replace('\', '/')] = $entry
        }

        if ($Unsigned -and $entries.ContainsKey('AppxSignature.p7x')) {
            throw "Unsigned packaging produced a signed MSIX: $($PackageFile.FullName)"
        }

        if (-not $Unsigned -and -not $entries.ContainsKey('AppxSignature.p7x')) {
            throw "MSIX package is not signed: $($PackageFile.FullName)"
        }

        foreach ($requiredEntry in @('AppxManifest.xml', 'BuildInfo.json')) {
            if (-not $entries.ContainsKey($requiredEntry)) {
                throw "MSIX package is missing required payload '$requiredEntry': $($PackageFile.FullName)"
            }
        }

        $manifestReader = [System.IO.StreamReader]::new($entries['AppxManifest.xml'].Open())
        $buildInfoReader = [System.IO.StreamReader]::new($entries['BuildInfo.json'].Open())
        try {
            [xml]$packageManifest = $manifestReader.ReadToEnd()
            $packageBuildInfo = $buildInfoReader.ReadToEnd() | ConvertFrom-Json
        }
        finally {
            $manifestReader.Dispose()
            $buildInfoReader.Dispose()
        }

        $identity = $packageManifest.Package.Identity
        if ($identity.ProcessorArchitecture -ne $Platform.ToLowerInvariant() -or $packageBuildInfo.platform -ne $Platform) {
            throw "MSIX package architecture does not match requested platform '$Platform': $($PackageFile.FullName)"
        }

        $expectedPublisher = Get-HoldMyTimezonePackagePublisher
        if ($identity.Publisher -cne $expectedPublisher) {
            throw "MSIX manifest publisher does not match the tracked manifest publisher '$expectedPublisher': $($PackageFile.FullName)"
        }

        $expectedPackageVersion = if ($ReleaseVersion -match '^\d+\.\d+\.\d+\.\d+$') {
            $ReleaseVersion
        } else {
            "$ReleaseVersion.0"
        }
        if ($identity.Version -ne $packageBuildInfo.packageVersion -or
            (-not [string]::IsNullOrEmpty($ReleaseVersion) -and $identity.Version -ne $expectedPackageVersion)) {
            throw "MSIX manifest/build information does not match the requested package version: $($PackageFile.FullName)"
        }
    }
    finally {
        $archive.Dispose()
    }
}

function Invoke-HoldMyTimezoneMsixPackage {
    <#
    .SYNOPSIS
    Builds the requested MSIX with the selected identity and signing settings.
    #>

    $packageDirectory = Get-HoldMyTimezonePackageOutputDirectory
    $packageConfiguration = Get-HoldMyTimezonePackageConfiguration
    if (Test-Path -LiteralPath $packageDirectory) {
        if (@(Get-ChildItem -LiteralPath $packageDirectory -Force).Count -gt 0) {
            throw "Package output directory must be empty: $packageDirectory"
        }
    }

    [System.IO.Directory]::CreateDirectory($packageDirectory) | Out-Null

    $runtime = Get-HoldMyTimezoneRuntimeIdentifier -TargetPlatform $Platform
    $arguments = @(
        'msbuild',
        (Join-Path $script:RepositoryRoot 'HoldMyTimezone\HoldMyTimezone.csproj'),
        # Re-evaluate NuGet imports after restore so fresh checkouts load package build targets.
        '/restore',
        '/t:Clean,Publish',
        "/p:Configuration=$packageConfiguration",
        "/p:Platform=$Platform",
        "/p:RuntimeIdentifier=$runtime",
        '/p:GenerateAppxPackageOnBuild=true',
        '/p:UapAppxPackageBuildMode=SideloadOnly',
        '/p:AppxBundle=Never',
        "/p:AppxPackageDir=$packageDirectory\",
        '/p:PublishTrimmed=false',
        '/p:DebugSymbols=false',
        '/p:DebugType=None',
        '/p:AppxSymbolPackageEnabled=false'
    )

    if ($Unsigned) {
        # CI preparation never creates, imports, or trusts a signing certificate.
        $arguments += '/p:AppxPackageSigningEnabled=false'
    }
    else {
        $certificate = Resolve-HoldMyTimezonePackageCertificate
        $arguments += @('/p:AppxPackageSigningEnabled=true', "/p:PackageCertificateThumbprint=$($certificate.Thumbprint)")
    }

    if (-not [string]::IsNullOrEmpty($ReleaseVersion)) {
        $arguments += @("/p:HoldMyTimezoneReleaseVersion=$ReleaseVersion", "/p:Version=$ReleaseVersion")
    }

    Invoke-NativeCommand -FilePath 'dotnet' -Arguments $arguments

    $packageFile = Get-HoldMyTimezonePackageFile
    Assert-HoldMyTimezonePackageIntegrity -PackageFile $packageFile
    $signingState = if ($Unsigned) {
        'Unsigned'
    } else {
        'Signed'
    }
    Write-Host "$signingState MSIX package ready: $($packageFile.FullName)" -ForegroundColor Green
    Write-Host "Package dependency directory: $(Join-Path $packageFile.DirectoryName 'Dependencies')"
}

# Build, sign, install, and verify one local Debug MSIX without replacing existing artifacts.
function Invoke-HoldMyTimezoneDebugMsixInstall {
    <#
    .SYNOPSIS
    Builds and installs a Debug MSIX, then reports the installed package state.
    #>

    if (-not $IsWindows) {
        throw 'Debug MSIX installation requires Windows.'
    }
    if ((Get-HoldMyTimezonePackageConfiguration) -ne 'Debug') {
        throw 'InstallDebugMsix requires a Debug configuration.'
    }
    if ($ReleaseVersion -cnotmatch '^\d+\.\d+\.\d+\.\d+$') {
        throw 'InstallDebugMsix requires a four-part -ReleaseVersion X.Y.Z.W.'
    }
    if ($SkipPackageBuild) {
        throw 'InstallDebugMsix must build a fresh MSIX.'
    }

    $packageName = 'UmbertoGiacobbiDotBiz.HoldMyTimezone'
    $expectedVersion = [version]$ReleaseVersion
    $installed = @(Get-AppxPackage -Name $packageName)
    if ($installed.Count -gt 1) {
        throw 'More than one current-user HoldMyTimezone package was found.'
    }
    if ($installed.Count -eq 1 -and [version]$installed[0].Version -ge $expectedVersion) {
        throw "The installed version is $($installed[0].Version). Choose a higher Debug MSIX version."
    }

    if ([string]::IsNullOrWhiteSpace($PackageCertificateThumbprint)) {
        $publisher = Get-HoldMyTimezonePackagePublisher
        $certificates = @(Get-ChildItem Cert:\CurrentUser\My | Where-Object {
            $_.Subject -ceq $publisher -and $_.HasPrivateKey -and $_.Verify() -and
            @($_.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq '1.3.6.1.5.5.7.3.3' }).Count -gt 0
        })
        if ($certificates.Count -ne 1) {
            throw 'Expected one trusted current-user code-signing certificate for HoldMyTimezone; supply -PackageCertificateThumbprint if there are several.'
        }
        $script:PackageCertificateThumbprint = $certificates[0].Thumbprint
    }
    $certificate = Resolve-HoldMyTimezonePackageCertificate
    if (-not $certificate.Verify() -or
        @($certificate.EnhancedKeyUsageList | Where-Object { $_.ObjectId -eq '1.3.6.1.5.5.7.3.3' }).Count -eq 0) {
        throw 'The signing certificate must be trusted and usable for code signing.'
    }

    if ([string]::IsNullOrWhiteSpace($PackageOutputPath)) {
        $invocationId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
        $script:PackageOutputPath = Join-Path $script:RepositoryRoot "artifacts\msix\debug\$ReleaseVersion\$($Platform.ToLowerInvariant())\$invocationId"
    }
    $null = Get-HoldMyTimezonePackageOutputDirectory

    try {
        Invoke-HoldMyTimezoneMsixPackage
        $packageFile = Get-HoldMyTimezonePackageFile
        . (Join-Path $script:RepositoryRoot 'scripts/packaging/WindowsDotNetRuntime.ps1')
        Assert-VibeWareMsixDotNetRuntime -PackagePath $packageFile.FullName -ExecutableName 'HoldMyTimezone' -ProductName 'HoldMyTimezone'
        Add-AppxPackage -Path $packageFile.FullName -ForceUpdateFromAnyVersion -ForceApplicationShutdown -ErrorAction Stop

        $registered = Get-AppxPackage -Name $packageName
        if ($null -eq $registered -or [version]$registered.Version -ne $expectedVersion -or
            $registered.Status -ne 'Ok' -or $registered.Architecture.ToString() -ine $Platform) {
            throw "The installed HoldMyTimezone package did not report version $expectedVersion, $Platform, and Ok status."
        }
        Write-Output "Installed HoldMyTimezone Debug MSIX $expectedVersion ($Platform): $($packageFile.FullName)"
    }
    finally {
        $project = Join-Path $script:RepositoryRoot 'HoldMyTimezone\HoldMyTimezone.csproj'
        $runtime = Get-HoldMyTimezoneRuntimeIdentifier -TargetPlatform $Platform
        try {
            & dotnet clean $project --configuration Debug --runtime $runtime "-p:Platform=$Platform" --verbosity quiet
            if ($LASTEXITCODE -ne 0) {
                Write-Warning 'HoldMyTimezone Debug build cleanup failed.'
            }
        }
        catch {
            Write-Warning "HoldMyTimezone Debug build cleanup failed: $($_.Exception.Message)"
        }
    }
}

function Get-HoldMyTimezonePackageOutputDirectory {
    <#
    .SYNOPSIS
    Resolves the package output directory from the supplied options.
    #>

    if ($null -ne $script:PackageOutputDirectory) {
        return $script:PackageOutputDirectory
    }

    $artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $script:RepositoryRoot 'artifacts'))
    $packageConfiguration = Get-HoldMyTimezonePackageConfiguration
    $channel = if ($packageConfiguration -eq 'Debug') {
        'debug'
    } else {
        'store'
    }
    $versionDirectory = if ([string]::IsNullOrEmpty($ReleaseVersion)) {
        'local'
    } else {
        $ReleaseVersion
    }
    $candidate = if ([string]::IsNullOrWhiteSpace($PackageOutputPath)) {
        Join-Path $artifactsRoot "msix\$channel\$versionDirectory\$($Platform.ToLowerInvariant())"
    }
    else {
        Resolve-HoldMyTimezonePath -Path $PackageOutputPath
    }

    $resolvedDirectory = [System.IO.Path]::GetFullPath($candidate).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
    $requiredPrefix = $artifactsRoot.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
    if (-not $resolvedDirectory.StartsWith($requiredPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Package output must be a subdirectory of repository artifacts: $resolvedDirectory"
    }

    # A junction or symlink can escape artifacts even when its lexical path is inside it.
    $ancestor = $resolvedDirectory
    while ($ancestor.Length -ge $artifactsRoot.Length) {
        if ((Test-Path -LiteralPath $ancestor) -and
            ((Get-Item -LiteralPath $ancestor -Force).Attributes -band [System.IO.FileAttributes]::ReparsePoint)) {
            throw "Package output cannot pass through a symbolic link or junction: $ancestor"
        }

        $ancestor = Split-Path -Parent $ancestor
    }

    $script:PackageOutputDirectory = $resolvedDirectory
    return $script:PackageOutputDirectory
}

function Get-HoldMyTimezonePackageFile {
    <#
    .SYNOPSIS
    Locates the MSIX produced in the selected package directory.
    #>

    $packageDirectory = Get-HoldMyTimezonePackageOutputDirectory
    $files = @(if (Test-Path -LiteralPath $packageDirectory -PathType Container) {
        Get-ChildItem -LiteralPath $packageDirectory -Recurse -File -ErrorAction Stop |
            Where-Object { $_.Extension -in @('.msix', '.appx') -and $_.FullName -notmatch '[\\/]Dependencies[\\/]' }
    })

    $packages = @($files)
    if ($packages.Count -ne 1) {
        throw "Expected exactly one MSIX/AppX package for $Platform in '$packageDirectory'; found $($packages.Count). Run PackageMsix or omit -SkipPackageBuild."
    }

    return $packages[0]
}

function Resolve-HoldMyTimezoneInstallerOutputPath {
    <#
    .SYNOPSIS
    Resolves the final installer path for the requested version and architecture.
    #>

    param([Parameter(Mandatory)][string]$DefaultExtension)

    $timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    if ([string]::IsNullOrWhiteSpace($InstallerOutputPath)) {
        $directory = Join-Path $script:RepositoryRoot 'artifacts\installers'
        [System.IO.Directory]::CreateDirectory($directory) | Out-Null
        return Join-Path $directory "HoldMyTimezone-$Platform-$timestamp$DefaultExtension"
    }

    $candidate = Resolve-HoldMyTimezonePath -Path $InstallerOutputPath
    $extension = [System.IO.Path]::GetExtension($candidate)
    if ([string]::IsNullOrWhiteSpace($extension)) {
        [System.IO.Directory]::CreateDirectory($candidate) | Out-Null
        return Join-Path $candidate "HoldMyTimezone-$Platform-$timestamp$DefaultExtension"
    }

    $directory = Split-Path -Parent $candidate
    if (-not [string]::IsNullOrWhiteSpace($directory)) {
        [System.IO.Directory]::CreateDirectory($directory) | Out-Null
    }

    return $candidate
}

function Assert-OutputFileCanBeWritten {
    <#
    .SYNOPSIS
    Checks the destination before overwriting an installer output file.
    #>

    param([Parameter(Mandatory)][string]$Path)

    if ((Test-Path -LiteralPath $Path -PathType Leaf) -and -not $Force) {
        throw "Output file already exists. Re-run with -Force to overwrite: $Path"
    }
}

function Invoke-HoldMyTimezoneInstallerCreation {
    <#
    .SYNOPSIS
    Creates the requested installer from the selected package output.
    #>

    if (-not $SkipPackageBuild) {
        Invoke-HoldMyTimezoneMsixPackage
    }

    $packageFile = Get-HoldMyTimezonePackageFile
    Assert-HoldMyTimezonePackageIntegrity -PackageFile $packageFile
    if ($InstallerFormat -eq 'Zip') {
        $outputPath = Resolve-HoldMyTimezoneInstallerOutputPath -DefaultExtension '.zip'
        Assert-OutputFileCanBeWritten -Path $outputPath
        if ((Test-Path -LiteralPath $outputPath -PathType Leaf) -and $Force) {
            Remove-Item -LiteralPath $outputPath -Force
        }

        $sourceDirectory = Split-Path -Parent $packageFile.FullName
        Compress-Archive -Path (Join-Path $sourceDirectory '*') -DestinationPath $outputPath -Force:$Force
        Write-Host "Installer archive created: $outputPath"
        return
    }

    $outputPath = Resolve-HoldMyTimezoneInstallerOutputPath -DefaultExtension $packageFile.Extension
    Assert-OutputFileCanBeWritten -Path $outputPath
    Copy-Item -LiteralPath $packageFile.FullName -Destination $outputPath -Force:$Force
    Write-Host "Installer file created: $outputPath"
}

function Invoke-HoldMyTimezoneBuildInfo {
    <#
    .SYNOPSIS
    Reports the resolved build, package, and output settings without building the application.
    #>

    $runtime = if ([string]::IsNullOrWhiteSpace($RuntimeIdentifier)) {
        Get-HoldMyTimezoneRuntimeIdentifier -TargetPlatform $Platform
    } else {
        $RuntimeIdentifier
    }
    $metadataDirectory = if ([string]::IsNullOrEmpty($ReleaseVersion)) {
        Join-Path $script:RepositoryRoot "artifacts\build-metadata\$Configuration\$Platform\$runtime"
    }
    else {
        Join-Path $script:RepositoryRoot "artifacts\build-metadata\release\$ReleaseVersion\$Platform"
    }
    $statePath = if ([string]::IsNullOrWhiteSpace($VersionStatePath)) {
        Join-Path $script:RepositoryRoot 'artifacts\build-state\build-version.json'
    } else {
        Resolve-HoldMyTimezonePath -Path $VersionStatePath
    }
    $stateSeedPath = Join-Path $script:RepositoryRoot 'HoldMyTimezone\build-version.json'
    $buildInfoPath = if ([string]::IsNullOrWhiteSpace($OutputPath)) {
        Join-Path $metadataDirectory 'BuildInfo.json'
    } else {
        Resolve-HoldMyTimezonePath -Path $OutputPath
    }
    $manifestPath = if ([string]::IsNullOrWhiteSpace($PackageManifestPath)) {
        Join-Path $script:RepositoryRoot 'HoldMyTimezone\Package.appxmanifest'
    } else {
        Resolve-HoldMyTimezonePath -Path $PackageManifestPath
    }
    $manifestOutputPath = if (-not [string]::IsNullOrWhiteSpace($PackageManifestOutputPath)) {
        Resolve-HoldMyTimezonePath -Path $PackageManifestOutputPath
    }
    else {
        Join-Path $metadataDirectory 'Package.appxmanifest'
    }

    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "Package manifest not found: $manifestPath"
    }

    if ([string]::IsNullOrEmpty($ReleaseVersion)) {
        $stateReadPath = if (Test-Path -LiteralPath $statePath -PathType Leaf) {
            $statePath
        }
        elseif (Test-Path -LiteralPath $stateSeedPath -PathType Leaf) {
            $stateSeedPath
        }
        else {
            throw "Build version state not found in artifacts or source: $statePath; $stateSeedPath"
        }

        $state = Get-Content -LiteralPath $stateReadPath -Raw | ConvertFrom-Json
        if ($state.semVer -notmatch '^(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)$') {
            throw "Invalid SemVer in build version state: '$($state.semVer)'"
        }

        $major = [int]$Matches.major
        $minor = [int]$Matches.minor
        $patch = [int]$Matches.patch + 1
        $semVer = "$major.$minor.$patch"
    }
    else {
        # Four-part local package versions retain a three-part product SemVer.
        $releaseParts = $ReleaseVersion.Split('.')
        $semVer = ($releaseParts[0..2] -join '.')
    }

    $packageVersion = if ($ReleaseVersion -match '^\d+\.\d+\.\d+\.\d+$') {
        $ReleaseVersion
    } else {
        "$semVer.0"
    }
    $builtAtUtc = [DateTimeOffset]::UtcNow
    $builtAtLocal = [DateTimeOffset]::Now

    $gitCommit = (& git -C $script:RepositoryRoot rev-parse HEAD 2>$null).Trim()
    if ($LASTEXITCODE -ne 0 -or $gitCommit -notmatch '^[0-9a-f]{40}$') {
        throw 'Unable to resolve the Git commit for this build.'
    }

    & git -C $script:RepositoryRoot diff --quiet --ignore-submodules -- 2>$null
    $trackedDirty = $LASTEXITCODE -ne 0
    $untracked = & git -C $script:RepositoryRoot ls-files --others --exclude-standard 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw 'Unable to inspect the Git worktree for this build.'
    }

    $buildInfo = [ordered]@{
        schemaVersion = 1
        semVer = $semVer
        packageVersion = $packageVersion
        builtAtUtc = $builtAtUtc.ToString('O')
        builtAtLocal = $builtAtLocal.ToString('O')
        machineName = [Environment]::MachineName
        gitCommit = $gitCommit
        gitCommitShort = $gitCommit.Substring(0, 12)
        gitDirty = $trackedDirty -or @($untracked).Count -gt 0
        configuration = $Configuration
        platform = $Platform
        runtimeIdentifier = $runtime
    }

    if ([string]::IsNullOrEmpty($ReleaseVersion)) {
        Write-Utf8Json -Path $statePath -Value ([ordered]@{ semVer = $semVer })
    }
    Write-Utf8Json -Path $buildInfoPath -Value $buildInfo

    [xml]$manifest = Get-Content -LiteralPath $manifestPath -Raw
    $identity = $manifest.Package.Identity
    if ($null -eq $identity) {
        throw 'Package manifest does not contain an Identity element.'
    }

    $identity.Version = $packageVersion
    $writerSettings = [System.Xml.XmlWriterSettings]::new()
    $writerSettings.Indent = $true
    $writerSettings.Encoding = [System.Text.UTF8Encoding]::new($false)
    $writerSettings.NewLineChars = [Environment]::NewLine
    $writerSettings.OmitXmlDeclaration = $false
    [System.IO.Directory]::CreateDirectory((Split-Path -Parent $manifestOutputPath)) | Out-Null
    $writer = [System.Xml.XmlWriter]::Create($manifestOutputPath, $writerSettings)
    try {
        $manifest.Save($writer)
    }
    finally {
        $writer.Dispose()
    }

    Write-Host "HoldMyTimezone build $semVer ($($buildInfo.gitCommitShort)) generated at $buildInfoPath"
}

#endregion

#region DPAPI secret implementation

function ConvertTo-DpapiSecretPath {
    <#
    .SYNOPSIS
    Normalizes the filename used to store a DPAPI-protected credential.
    #>

    param([string]$PathText)

    $trimmed = ($PathText ?? '').Trim()
    if ([string]::IsNullOrWhiteSpace($trimmed)) {
        throw 'A secret file path is required.'
    }

    return [System.IO.Path]::GetFullPath([Environment]::ExpandEnvironmentVariables($trimmed))
}

function Resolve-DpapiSecretPath {
    <#
    .SYNOPSIS
    Obtains and normalizes the protected credential path from options or an interactive prompt.
    #>

    if (-not [string]::IsNullOrWhiteSpace($SecretPath)) {
        return ConvertTo-DpapiSecretPath -PathText $SecretPath
    }

    while ($true) {
        $entered = Read-Host 'Secret file path'
        try {
            return ConvertTo-DpapiSecretPath -PathText $entered
        }
        catch {
            Write-Host $_.Exception.Message -ForegroundColor Yellow
        }
    }
}

function Resolve-DpapiSecretName {
    <#
    .SYNOPSIS
    Obtains the display name used to identify a protected credential.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    if (-not [string]::IsNullOrWhiteSpace($SecretName)) {
        return $SecretName.Trim()
    }

    return [System.IO.Path]::GetFileNameWithoutExtension($ResolvedSecretPath)
}

function Read-SecretSecureString {
    <#
    .SYNOPSIS
    Prompts for matching secure values before accepting a secret.
    #>

    while ($true) {
        $first = Read-Host 'Enter the secret value' -AsSecureString
        $second = Read-Host 'Confirm the secret value' -AsSecureString
        $firstPlain = ([pscredential]::new('secret', $first)).GetNetworkCredential().Password
        $secondPlain = ([pscredential]::new('secret', $second)).GetNetworkCredential().Password

        try {
            if ([string]::IsNullOrWhiteSpace($firstPlain)) {
                Write-Host 'The secret cannot be empty.' -ForegroundColor Yellow
                continue
            }

            if ($firstPlain -ne $secondPlain) {
                Write-Host 'The two values do not match. Try again.' -ForegroundColor Yellow
                continue
            }

            return $first
        }
        finally {
            $firstPlain = $null
            $secondPlain = $null
        }
    }
}

function Import-DpapiSecretCredential {
    <#
    .SYNOPSIS
    Loads a protected credential and rejects files with an unexpected object type.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    if (-not (Test-Path -LiteralPath $ResolvedSecretPath -PathType Leaf)) {
        throw "Protected file not found: $ResolvedSecretPath"
    }

    $credential = Import-Clixml -LiteralPath $ResolvedSecretPath
    if ($null -eq $credential -or -not ($credential -is [pscredential])) {
        throw 'The protected file is not a supported PSCredential XML payload.'
    }

    return $credential
}

function Get-DpapiSecretPlainValue {
    <#
    .SYNOPSIS
    Decrypts the selected credential for an explicitly requested secret operation.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $credential = Import-DpapiSecretCredential -ResolvedSecretPath $ResolvedSecretPath
    try {
        return $credential.GetNetworkCredential().Password
    }
    finally {
        $credential = $null
    }
}

function Invoke-DpapiSecretPreflight {
    <#
    .SYNOPSIS
    Checks the prerequisites for current-user DPAPI credential protection.
    #>

    param(
        [string]$ResolvedSecretPath,
        [switch]$RequireExistingSecret,
        [switch]$RequireClipboard
    )

    $requiredFiles = @()
    if ($RequireExistingSecret -and -not [string]::IsNullOrWhiteSpace($ResolvedSecretPath)) {
        $requiredFiles = @($ResolvedSecretPath)
    }

    $ok = Invoke-CommonPreflight `
        -Title 'DPAPI secret preflight' `
        -RequiredCommands @('pwsh') `
        -RequiredFiles $requiredFiles `
        -RequireClipboard:$RequireClipboard

    if (-not $ok) {
        throw 'DPAPI secret preflight failed.'
    }
}

function Protect-DpapiSecretValue {
    <#
    .SYNOPSIS
    Prompts for a secret and persists it using current-user DPAPI protection.
    #>

    param(
        [Parameter(Mandatory)][string]$ResolvedSecretPath,
        [Parameter(Mandatory)][string]$ResolvedSecretName
    )

    if (Test-Path -LiteralPath $ResolvedSecretPath -PathType Leaf) {
        if (-not $Force) {
            $overwriteChoice = Read-Host 'The target file already exists. Overwrite it? [y/N]'
            if ($overwriteChoice -notmatch '^(y|yes|s|si)$') {
                Write-Host 'Nothing changed.' -ForegroundColor DarkYellow
                return
            }
        }
    }

    $parentPath = Split-Path -Path $ResolvedSecretPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($parentPath) -and -not (Test-Path -LiteralPath $parentPath -PathType Container)) {
        New-Item -ItemType Directory -Path $parentPath -Force | Out-Null
    }

    $secureValue = Read-SecretSecureString
    try {
        $credential = [pscredential]::new($ResolvedSecretName, $secureValue)
        $credential | Export-Clixml -LiteralPath $ResolvedSecretPath
        Write-Host "Protected secret written to: $ResolvedSecretPath" -ForegroundColor Green
    }
    finally {
        $secureValue = $null
        $credential = $null
    }
}

function Show-DpapiSecretValue {
    <#
    .SYNOPSIS
    Reveals the selected protected secret for the requested interactive action.
    #>

    param(
        [Parameter(Mandatory)][string]$ResolvedSecretPath,
        [switch]$CopyAfter
    )

    $plainValue = Get-DpapiSecretPlainValue -ResolvedSecretPath $ResolvedSecretPath
    try {
        Write-Section -Title 'Secret value'
        Write-Host ''
        Write-Host $plainValue -ForegroundColor Yellow
        Write-Host ''
        Write-Host 'Do not paste this into source files, logs, screenshots, or tickets.' -ForegroundColor DarkYellow

        if ($CopyAfter) {
            Set-Clipboard -Value $plainValue
            Write-Host 'The secret has also been copied to the clipboard.' -ForegroundColor Green
        }
    }
    finally {
        $plainValue = $null
    }
}

function Copy-DpapiSecretValue {
    <#
    .SYNOPSIS
    Copies the decrypted secret to the clipboard for the requested action.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $plainValue = Get-DpapiSecretPlainValue -ResolvedSecretPath $ResolvedSecretPath
    try {
        Set-Clipboard -Value $plainValue
        Write-Host 'The secret has been copied to the clipboard.' -ForegroundColor Green
    }
    finally {
        $plainValue = $null
    }
}

function Show-DpapiSecretMetadata {
    <#
    .SYNOPSIS
    Reports credential metadata without revealing the stored secret.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $credential = Import-DpapiSecretCredential -ResolvedSecretPath $ResolvedSecretPath
    $item = Get-Item -LiteralPath $ResolvedSecretPath
    [pscustomobject]@{
        SecretPath = $ResolvedSecretPath
        Label = $credential.UserName
        LengthBytes = $item.Length
        LastWriteTime = $item.LastWriteTime
    } | Format-List | Out-String | Write-Host
}

function Show-DpapiSecretMenuScreen {
    <#
    .SYNOPSIS
    Prints the available DPAPI credential operations.
    #>

    Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
    Write-MenuItem -Key '1' -Label 'Protect a new or existing secret file'
    Write-MenuItem -Key '2' -Label 'Inspect a protected file'
    Write-MenuItem -Key '3' -Label 'Reveal the decrypted secret'
    Write-MenuItem -Key '4' -Label 'Copy the decrypted secret to the clipboard'
    Write-MenuItem -Key '5' -Label 'Reveal and copy the decrypted secret'
    Write-MenuItem -Key '6' -Label 'Run preflight for an existing file'
    Write-MenuItem -Key '0' -Label 'Exit'
    Write-Host ''
}

function Invoke-DpapiSecretMenuLoop {
    <#
    .SYNOPSIS
    Dispatches interactive DPAPI choices and reports operation failures.
    #>

    while ($true) {
        Initialize-SharedBootstrap -ClearScreen
        Show-DpapiSecretMenuScreen
        $choice = Read-MenuChoice -Prompt 'Select' -AllowedChoices @('0', '1', '2', '3', '4', '5', '6')
        if ($choice -eq '0') {
            return
        }

        Initialize-SharedBootstrap -ClearScreen
        Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
        $resolvedSecretPath = Resolve-DpapiSecretPath

        switch ($choice) {
            '1' {
                $resolvedSecretName = Resolve-DpapiSecretName -ResolvedSecretPath $resolvedSecretPath
                Protect-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath -ResolvedSecretName $resolvedSecretName
            }
            '2' {
                Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
                Show-DpapiSecretMetadata -ResolvedSecretPath $resolvedSecretPath
            }
            '3' {
                Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
                Show-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath
            }
            '4' {
                Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard
                Copy-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath
            }
            '5' {
                Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard
                Show-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath -CopyAfter
            }
            '6' {
                Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
            }
        }

        Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        if (-not $SkipPause) {
            Wait-ForEnter
        }
    }
}

function Invoke-HoldMyTimezoneSecretTool {
    <#
    .SYNOPSIS
    Dispatches the selected DPAPI credential action from command-line options.
    #>

    switch ($SecretToolAction) {
        'Menu' {
            Invoke-DpapiSecretMenuLoop
        }
        'Preflight' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Protect' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            $resolvedSecretName = Resolve-DpapiSecretName -ResolvedSecretPath $resolvedSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Protect-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath -ResolvedSecretName $resolvedSecretName
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Reveal' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
            Show-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Copy' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard
            Copy-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'PrintAndCopy' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard
            Show-DpapiSecretValue -ResolvedSecretPath $resolvedSecretPath -CopyAfter
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Inspect' {
            $resolvedSecretPath = Resolve-DpapiSecretPath
            Show-Banner -Title 'Protect Secret Value' -Subtitle 'Reusable DPAPI helper for one-user local secrets'
            Invoke-DpapiSecretPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
            Show-DpapiSecretMetadata -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        default {
            throw "Unsupported DPAPI secret action: $SecretToolAction"
        }
    }
}

#endregion

#region YubiKey secret implementation

function Get-YkmanExecutable {
    <#
    .SYNOPSIS
    Locates the YubiKey Manager executable required by hardware-backed secret operations.
    #>

    $directPath = 'C:\Program Files\Yubico\YubiKey Manager\ykman.exe'
    if (Test-Path -LiteralPath $directPath -PathType Leaf) {
        return $directPath
    }

    $command = Get-Command -Name 'ykman.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) {
        return $command.Source
    }

    throw 'ykman.exe was not found. Install YubiKey Manager first.'
}

function Invoke-Ykman {
    <#
    .SYNOPSIS
    Runs YubiKey Manager and reports native-tool failures.
    #>

    param(
        [Parameter(Mandatory)][string[]]$Arguments,
        [switch]$AllowFailure
    )

    $ykmanPath = Get-YkmanExecutable
    $output = & $ykmanPath @Arguments 2>&1
    $exitCode = $LASTEXITCODE

    if (-not $AllowFailure -and $exitCode -ne 0) {
        $message = ($output | ForEach-Object { "$_" }) -join [Environment]::NewLine
        if ([string]::IsNullOrWhiteSpace($message)) {
            $message = "ykman exited with code $exitCode."
        }

        throw $message.Trim()
    }

    return [pscustomobject]@{
        ExitCode = $exitCode
        Output = @($output)
    }
}

function ConvertTo-YubiSecretPath {
    <#
    .SYNOPSIS
    Normalizes the filename used for a YubiKey-protected secret document.
    #>

    param([string]$PathText)

    $trimmed = ($PathText ?? '').Trim()
    if ([string]::IsNullOrWhiteSpace($trimmed)) {
        throw 'A file path is required.'
    }

    return [System.IO.Path]::GetFullPath([Environment]::ExpandEnvironmentVariables($trimmed))
}

function Resolve-YubiSecretPath {
    <#
    .SYNOPSIS
    Obtains and normalizes the protected secret path from options or a prompt.
    #>

    if (-not [string]::IsNullOrWhiteSpace($SecretPath)) {
        return ConvertTo-YubiSecretPath -PathText $SecretPath
    }

    while ($true) {
        $entered = Read-Host 'Protected XML file path'
        try {
            return ConvertTo-YubiSecretPath -PathText $entered
        }
        catch {
            Write-Host $_.Exception.Message -ForegroundColor Yellow
        }
    }
}

function Resolve-YubiCredentialXmlPath {
    <#
    .SYNOPSIS
    Resolves the existing credential file selected for migration.
    #>

    if (-not [string]::IsNullOrWhiteSpace($CredentialXmlPath)) {
        return ConvertTo-YubiSecretPath -PathText $CredentialXmlPath
    }

    while ($true) {
        $entered = Read-Host 'Source credential XML path'
        try {
            return ConvertTo-YubiSecretPath -PathText $entered
        }
        catch {
            Write-Host $_.Exception.Message -ForegroundColor Yellow
        }
    }
}

function Resolve-YubiSecretLabel {
    <#
    .SYNOPSIS
    Obtains the label used to identify the hardware-protected secret.
    #>

    param(
        [string]$ResolvedSecretPath,
        [string]$FallbackLabel
    )

    if (-not [string]::IsNullOrWhiteSpace($SecretName)) {
        return $SecretName.Trim()
    }

    if (-not [string]::IsNullOrWhiteSpace($FallbackLabel)) {
        return $FallbackLabel
    }

    return [System.IO.Path]::GetFileNameWithoutExtension($ResolvedSecretPath)
}

function Get-YubiOtpInfo {
    <#
    .SYNOPSIS
    Reads OTP slot information from the connected YubiKey.
    #>

    $result = Invoke-Ykman -Arguments @('otp', 'info')
    $slotLines = @{}

    foreach ($line in $result.Output) {
        if ($line -match '^Slot\s+([12]):\s+(.+)$') {
            $slotLines[$Matches[1]] = $Matches[2].Trim()
        }
    }

    return [pscustomobject]@{
        Slot1 = $slotLines['1']
        Slot2 = $slotLines['2']
    }
}

function Get-YubiSerialNumber {
    <#
    .SYNOPSIS
    Reads the connected YubiKey serial number for the protected document metadata.
    #>

    $result = Invoke-Ykman -Arguments @('list', '--serials')
    $serial = ($result.Output | Select-Object -First 1).ToString().Trim()
    if ([string]::IsNullOrWhiteSpace($serial)) {
        return ''
    }

    return $serial
}

function Test-YubiSlotProgrammed {
    <#
    .SYNOPSIS
    Checks whether the selected OTP slot has been configured.
    #>

    param([Parameter(Mandatory)][string]$SlotNumber)

    $info = Get-YubiOtpInfo
    $status = if ($SlotNumber -eq '1') {
        $info.Slot1
    } else {
        $info.Slot2
    }
    return ($status -match 'programmed')
}

function Invoke-YubiPreflight {
    <#
    .SYNOPSIS
    Checks the connected YubiKey and slot prerequisites for secret protection.
    #>

    param(
        [string]$ResolvedSecretPath,
        [switch]$RequireExistingSecret,
        [switch]$RequireClipboard,
        [switch]$RequireProgrammedSlot
    )

    $checks = [System.Collections.Generic.List[object]]::new()
    $ykmanPath = ''

    try {
        $ykmanPath = Get-YkmanExecutable
        $checks.Add([pscustomobject]@{
            Check = 'ykman.exe'
            Status = 'OK'
            Details = $ykmanPath
        })
    }
    catch {
        $checks.Add([pscustomobject]@{
            Check = 'ykman.exe'
            Status = 'FAIL'
            Details = $_.Exception.Message
        })
    }

    $checks.Add([pscustomobject]@{
        Check = 'PowerShell'
        Status = if ($PSVersionTable.PSVersion.Major -ge 7) {
            'OK'
        } else {
            'FAIL'
        }
        Details = ("Detected {0}" -f $PSVersionTable.PSVersion)
    })

    if ($RequireClipboard) {
        $clipboardCommand = Get-Command -Name Set-Clipboard -ErrorAction SilentlyContinue | Select-Object -First 1
        $checks.Add([pscustomobject]@{
            Check = 'Clipboard'
            Status = if ($clipboardCommand) {
                'OK'
            } else {
                'FAIL'
            }
            Details = if ($clipboardCommand) {
                $clipboardCommand.Source
            } else {
                'Set-Clipboard not available'
            }
        })
    }

    if ($RequireExistingSecret -and -not [string]::IsNullOrWhiteSpace($ResolvedSecretPath)) {
        $exists = Test-Path -LiteralPath $ResolvedSecretPath -PathType Leaf
        $checks.Add([pscustomobject]@{
            Check = "File: $(Split-Path -Leaf $ResolvedSecretPath)"
            Status = if ($exists) {
                'OK'
            } else {
                'FAIL'
            }
            Details = $ResolvedSecretPath
        })
    }

    if ($RequireProgrammedSlot -and $ykmanPath) {
        try {
            $slotReady = Test-YubiSlotProgrammed -SlotNumber $Slot
            $checks.Add([pscustomobject]@{
                Check = "OTP slot $Slot"
                Status = if ($slotReady) {
                    'OK'
                } else {
                    'FAIL'
                }
                Details = if ($slotReady) {
                    'Challenge-response slot appears programmed.'
                } else {
                    'Slot is empty. Run SetupSlot first.'
                }
            })
        }
        catch {
            $checks.Add([pscustomobject]@{
                Check = "OTP slot $Slot"
                Status = 'FAIL'
                Details = $_.Exception.Message
            })
        }
    }

    Write-Section -Title 'YubiKey preflight'
    $checks | Format-Table -AutoSize | Out-String | Write-Host

    if ($checks.Status -contains 'FAIL') {
        throw 'Preflight did not pass. Resolve the failing checks and try again.'
    }
}

function New-RandomBytes {
    <#
    .SYNOPSIS
    Creates cryptographically random bytes for secret-protection inputs.
    #>

    param([Parameter(Mandatory)][int]$Length)

    $buffer = [byte[]]::new($Length)
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($buffer)
    return $buffer
}

function ConvertTo-HexString {
    <#
    .SYNOPSIS
    Encodes binary secret-protection inputs as hexadecimal text.
    #>

    param([Parameter(Mandatory)][byte[]]$Bytes)

    return ([System.BitConverter]::ToString($Bytes)).Replace('-', '').ToLowerInvariant()
}

function ConvertFrom-HexString {
    <#
    .SYNOPSIS
    Validates and decodes hexadecimal secret-protection inputs.
    #>

    param([Parameter(Mandatory)][string]$Hex)

    $cleanHex = ($Hex ?? '').Trim()
    if (($cleanHex.Length % 2) -ne 0) {
        throw 'Hex input length must be even.'
    }

    $buffer = [byte[]]::new($cleanHex.Length / 2)
    for ($i = 0; $i -lt $buffer.Length; $i++) {
        $buffer[$i] = [Convert]::ToByte($cleanHex.Substring($i * 2, 2), 16)
    }

    return $buffer
}

function Get-YubiChallengeResponse {
    <#
    .SYNOPSIS
    Requests the hardware challenge response from the selected YubiKey slot.
    #>

    param(
        [Parameter(Mandatory)][string]$SlotNumber,
        [Parameter(Mandatory)][byte[]]$ChallengeBytes
    )

    Write-Host 'Insert the YubiKey now. Touch it if prompted.' -ForegroundColor Yellow
    $challengeHex = ConvertTo-HexString -Bytes $ChallengeBytes
    $result = Invoke-Ykman -Arguments @('otp', 'calculate', $SlotNumber, $challengeHex)
    $responseLine = $result.Output |
        ForEach-Object { "$_".Trim() } |
        Where-Object { $_ -match '^[0-9a-fA-F]+$' } |
        Select-Object -Last 1

    if ([string]::IsNullOrWhiteSpace($responseLine)) {
        $message = ($result.Output | ForEach-Object { "$_" }) -join [Environment]::NewLine
        throw "Could not read a challenge-response output from YubiKey. $message"
    }

    return (ConvertFrom-HexString -Hex $responseLine)
}

function Get-AesKeyFromYubiResponse {
    <#
    .SYNOPSIS
    Derives the encryption key from the hardware response and the stored derivation inputs.
    #>

    param(
        [Parameter(Mandatory)][byte[]]$ResponseBytes,
        [Parameter(Mandatory)][byte[]]$SaltBytes
    )

    $kdf = [System.Security.Cryptography.Rfc2898DeriveBytes]::new($ResponseBytes, $SaltBytes, 200000, [System.Security.Cryptography.HashAlgorithmName]::SHA256)
    try {
        return $kdf.GetBytes(32)
    }
    finally {
        $kdf.Dispose()
    }
}

function Protect-PlaintextWithYubi {
    <#
    .SYNOPSIS
    Encrypts plaintext using a hardware-derived key and writes the protected document.
    #>

    param(
        [Parameter(Mandatory)][string]$ResolvedSecretPath,
        [Parameter(Mandatory)][string]$Label,
        [Parameter(Mandatory)][string]$PlaintextSecret
    )

    if (Test-Path -LiteralPath $ResolvedSecretPath -PathType Leaf) {
        if (-not $Force) {
            $overwriteChoice = Read-Host 'The target file already exists. Overwrite it? [y/N]'
            if ($overwriteChoice -notmatch '^(y|yes|s|si)$') {
                Write-Host 'Nothing changed.' -ForegroundColor DarkYellow
                return
            }
        }
    }

    $parentPath = Split-Path -Path $ResolvedSecretPath -Parent
    if (-not [string]::IsNullOrWhiteSpace($parentPath) -and -not (Test-Path -LiteralPath $parentPath -PathType Container)) {
        New-Item -ItemType Directory -Path $parentPath -Force | Out-Null
    }

    $challengeBytes = New-RandomBytes -Length 32
    $saltBytes = New-RandomBytes -Length 16
    $nonceBytes = New-RandomBytes -Length 12
    $responseBytes = Get-YubiChallengeResponse -SlotNumber $Slot -ChallengeBytes $challengeBytes
    $keyBytes = Get-AesKeyFromYubiResponse -ResponseBytes $responseBytes -SaltBytes $saltBytes
    $plainBytes = [System.Text.Encoding]::UTF8.GetBytes($PlaintextSecret)
    $cipherBytes = [byte[]]::new($plainBytes.Length)
    $tagBytes = [byte[]]::new(16)
    $serial = Get-YubiSerialNumber
    $aes = $null

    try {
        $aes = [System.Security.Cryptography.AesGcm]::new($keyBytes, 16)
        $aes.Encrypt($nonceBytes, $plainBytes, $cipherBytes, $tagBytes)
    }
    finally {
        if ($aes) {
            $aes.Dispose()
        }
        [Array]::Clear($plainBytes, 0, $plainBytes.Length)
        [Array]::Clear($keyBytes, 0, $keyBytes.Length)
        [Array]::Clear($responseBytes, 0, $responseBytes.Length)
    }

    $payload = [pscustomobject]@{
        Format = 'YubiKeySecretV1'
        Label = $Label
        Slot = $Slot
        YubiKeySerial = $serial
        ChallengeHex = (ConvertTo-HexString -Bytes $challengeBytes)
        SaltHex = (ConvertTo-HexString -Bytes $saltBytes)
        NonceHex = (ConvertTo-HexString -Bytes $nonceBytes)
        CiphertextBase64 = [Convert]::ToBase64String($cipherBytes)
        TagBase64 = [Convert]::ToBase64String($tagBytes)
        CreatedAtUtc = [DateTime]::UtcNow.ToString('o')
        Notes = 'Protected with YubiKey OTP challenge-response.'
    }

    $payload | Export-Clixml -LiteralPath $ResolvedSecretPath
    Write-Host "Protected YubiKey XML written to: $ResolvedSecretPath" -ForegroundColor Green
}

function Import-YubiProtectedFile {
    <#
    .SYNOPSIS
    Loads and validates the structure of a hardware-protected secret document.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    if (-not (Test-Path -LiteralPath $ResolvedSecretPath -PathType Leaf)) {
        throw "Protected file not found: $ResolvedSecretPath"
    }

    $payload = Import-Clixml -LiteralPath $ResolvedSecretPath
    if ($null -eq $payload -or $payload.Format -ne 'YubiKeySecretV1') {
        throw 'This file is not a supported YubiKey protected XML payload.'
    }

    return $payload
}

function Get-PlaintextFromYubiProtectedFile {
    <#
    .SYNOPSIS
    Obtains a hardware response and decrypts the selected protected document.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $payload = Import-YubiProtectedFile -ResolvedSecretPath $ResolvedSecretPath
    $challengeBytes = ConvertFrom-HexString -Hex $payload.ChallengeHex
    $saltBytes = ConvertFrom-HexString -Hex $payload.SaltHex
    $nonceBytes = ConvertFrom-HexString -Hex $payload.NonceHex
    $cipherBytes = [Convert]::FromBase64String($payload.CiphertextBase64)
    $tagBytes = [Convert]::FromBase64String($payload.TagBase64)
    $responseBytes = Get-YubiChallengeResponse -SlotNumber ([string]$payload.Slot) -ChallengeBytes $challengeBytes
    $keyBytes = Get-AesKeyFromYubiResponse -ResponseBytes $responseBytes -SaltBytes $saltBytes
    $plainBytes = [byte[]]::new($cipherBytes.Length)
    $aes = $null

    try {
        $aes = [System.Security.Cryptography.AesGcm]::new($keyBytes, 16)
        $aes.Decrypt($nonceBytes, $cipherBytes, $tagBytes, $plainBytes)
        return [System.Text.Encoding]::UTF8.GetString($plainBytes)
    }
    finally {
        if ($aes) {
            $aes.Dispose()
        }
        [Array]::Clear($plainBytes, 0, $plainBytes.Length)
        [Array]::Clear($keyBytes, 0, $keyBytes.Length)
        [Array]::Clear($responseBytes, 0, $responseBytes.Length)
    }
}

function Protect-FromYubiPrompt {
    <#
    .SYNOPSIS
    Prompts for a secret before encrypting it with the selected YubiKey slot.
    #>

    $resolvedSecretPath = Resolve-YubiSecretPath
    $label = Resolve-YubiSecretLabel -ResolvedSecretPath $resolvedSecretPath -FallbackLabel ''
    $secureValue = Read-SecretSecureString
    $plainValue = ([pscredential]::new($label, $secureValue)).GetNetworkCredential().Password

    try {
        Protect-PlaintextWithYubi -ResolvedSecretPath $resolvedSecretPath -Label $label -PlaintextSecret $plainValue
    }
    finally {
        $plainValue = $null
        $secureValue = $null
    }
}

function Migrate-CredentialXmlToYubi {
    <#
    .SYNOPSIS
    Reads a DPAPI credential and writes a hardware-protected copy.
    #>

    $resolvedCredentialPath = Resolve-YubiCredentialXmlPath
    $resolvedSecretPath = Resolve-YubiSecretPath

    if (-not (Test-Path -LiteralPath $resolvedCredentialPath -PathType Leaf)) {
        throw "Credential XML not found: $resolvedCredentialPath"
    }

    $credential = Import-Clixml -LiteralPath $resolvedCredentialPath
    if ($null -eq $credential) {
        throw 'The source credential XML could not be read.'
    }

    try {
        $label = Resolve-YubiSecretLabel -ResolvedSecretPath $resolvedSecretPath -FallbackLabel $credential.UserName
        $plainValue = $credential.GetNetworkCredential().Password
        if ([string]::IsNullOrWhiteSpace($plainValue)) {
            throw 'The source credential XML does not contain a password value.'
        }

        Protect-PlaintextWithYubi -ResolvedSecretPath $resolvedSecretPath -Label $label -PlaintextSecret $plainValue
    }
    finally {
        $credential = $null
        $plainValue = $null
    }
}

function Show-YubiProtectedSecret {
    <#
    .SYNOPSIS
    Reveals a hardware-protected secret for the requested interactive action.
    #>

    param(
        [Parameter(Mandatory)][string]$ResolvedSecretPath,
        [switch]$CopyAfter
    )

    $plainValue = Get-PlaintextFromYubiProtectedFile -ResolvedSecretPath $ResolvedSecretPath
    try {
        Write-Section -Title 'Secret value'
        Write-Host ''
        Write-Host $plainValue -ForegroundColor Yellow
        Write-Host ''
        Write-Host 'Do not paste this into source files, logs, screenshots, or tickets.' -ForegroundColor DarkYellow

        if ($CopyAfter) {
            Set-Clipboard -Value $plainValue
            Write-Host 'The secret has also been copied to the clipboard.' -ForegroundColor Green
        }
    }
    finally {
        $plainValue = $null
    }
}

function Copy-YubiProtectedSecret {
    <#
    .SYNOPSIS
    Copies the decrypted hardware-protected secret to the clipboard.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $plainValue = Get-PlaintextFromYubiProtectedFile -ResolvedSecretPath $ResolvedSecretPath
    try {
        Set-Clipboard -Value $plainValue
        Write-Host 'The secret has been copied to the clipboard.' -ForegroundColor Green
    }
    finally {
        $plainValue = $null
    }
}

function Show-YubiProtectedMetadata {
    <#
    .SYNOPSIS
    Reports protected document metadata without decrypting the secret.
    #>

    param([Parameter(Mandatory)][string]$ResolvedSecretPath)

    $payload = Import-YubiProtectedFile -ResolvedSecretPath $ResolvedSecretPath
    [pscustomobject]@{
        SecretPath = $ResolvedSecretPath
        Label = $payload.Label
        Slot = $payload.Slot
        YubiKeySerial = $payload.YubiKeySerial
        CreatedAtUtc = $payload.CreatedAtUtc
        Format = $payload.Format
    } | Format-List | Out-String | Write-Host
}

function Initialize-YubiSlot {
    <#
    .SYNOPSIS
    Configures the selected YubiKey slot for challenge-response protection.
    #>

    if (-not $Force) {
        Write-Host 'This will program the selected OTP slot for challenge-response and replace its current contents.' -ForegroundColor Yellow
        $confirm = Read-Host 'Continue? [y/N]'
        if ($confirm -notmatch '^(y|yes|s|si)$') {
            Write-Host 'Nothing changed.' -ForegroundColor DarkYellow
            return
        }
    }

    Write-Host 'Insert the YubiKey now. Touch will be required for future decryptions.' -ForegroundColor Yellow
    Invoke-Ykman -Arguments @('otp', 'chalresp', '--generate', '--touch', '--force', $Slot) | Out-Null
    Write-Host "OTP slot $Slot has been configured for challenge-response." -ForegroundColor Green
}

function Show-YubiSecretMenuScreen {
    <#
    .SYNOPSIS
    Prints the available hardware-protected secret operations.
    #>

    Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
    Write-MenuItem -Key '1' -Label 'Run preflight'
    Write-MenuItem -Key '2' -Label 'Setup OTP slot for challenge-response'
    Write-MenuItem -Key '3' -Label 'Protect a new secret into YubiKey XML'
    Write-MenuItem -Key '4' -Label 'Migrate an existing DPAPI credential XML'
    Write-MenuItem -Key '5' -Label 'Inspect a protected YubiKey XML file'
    Write-MenuItem -Key '6' -Label 'Reveal a protected secret'
    Write-MenuItem -Key '7' -Label 'Copy a protected secret to the clipboard'
    Write-MenuItem -Key '8' -Label 'Reveal and copy a protected secret'
    Write-MenuItem -Key '0' -Label 'Exit'
    Write-Host ''
}

function Invoke-YubiSecretMenuLoop {
    <#
    .SYNOPSIS
    Dispatches interactive YubiKey choices and reports operation failures.
    #>

    while ($true) {
        Initialize-SharedBootstrap -ClearScreen
        Show-YubiSecretMenuScreen
        $choice = Read-MenuChoice -Prompt 'Select' -AllowedChoices @('0', '1', '2', '3', '4', '5', '6', '7', '8')
        if ($choice -eq '0') {
            return
        }

        Initialize-SharedBootstrap -ClearScreen
        Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'

        switch ($choice) {
            '1' {
                Invoke-YubiPreflight -RequireProgrammedSlot
            }
            '2' {
                Invoke-YubiPreflight
                Initialize-YubiSlot
            }
            '3' {
                Invoke-YubiPreflight -RequireProgrammedSlot
                Protect-FromYubiPrompt
            }
            '4' {
                Invoke-YubiPreflight -RequireProgrammedSlot
                Migrate-CredentialXmlToYubi
            }
            '5' {
                $resolvedSecretPath = Resolve-YubiSecretPath
                Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
                Show-YubiProtectedMetadata -ResolvedSecretPath $resolvedSecretPath
            }
            '6' {
                $resolvedSecretPath = Resolve-YubiSecretPath
                Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireProgrammedSlot
                Show-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath
            }
            '7' {
                $resolvedSecretPath = Resolve-YubiSecretPath
                Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard -RequireProgrammedSlot
                Copy-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath
            }
            '8' {
                $resolvedSecretPath = Resolve-YubiSecretPath
                Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard -RequireProgrammedSlot
                Show-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath -CopyAfter
            }
        }

        Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        if (-not $SkipPause) {
            Wait-ForEnter
        }
    }
}

function Invoke-HoldMyTimezoneYubiKeySecretTool {
    <#
    .SYNOPSIS
    Dispatches the selected hardware-protected secret action from command-line options.
    #>

    switch ($SecretToolAction) {
        'Menu' {
            Invoke-YubiSecretMenuLoop
        }
        'Preflight' {
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -RequireProgrammedSlot
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'SetupSlot' {
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight
            Initialize-YubiSlot
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Protect' {
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -RequireProgrammedSlot
            Protect-FromYubiPrompt
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'MigrateCredentialXml' {
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -RequireProgrammedSlot
            Migrate-CredentialXmlToYubi
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Reveal' {
            $resolvedSecretPath = Resolve-YubiSecretPath
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireProgrammedSlot
            Show-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Copy' {
            $resolvedSecretPath = Resolve-YubiSecretPath
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard -RequireProgrammedSlot
            Copy-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'PrintAndCopy' {
            $resolvedSecretPath = Resolve-YubiSecretPath
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret -RequireClipboard -RequireProgrammedSlot
            Show-YubiProtectedSecret -ResolvedSecretPath $resolvedSecretPath -CopyAfter
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        'Inspect' {
            $resolvedSecretPath = Resolve-YubiSecretPath
            Show-Banner -Title 'Protect Secret With YubiKey' -Subtitle 'YubiKey-backed XML secret helper'
            Invoke-YubiPreflight -ResolvedSecretPath $resolvedSecretPath -RequireExistingSecret
            Show-YubiProtectedMetadata -ResolvedSecretPath $resolvedSecretPath
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
        }
        default {
            throw "Unsupported YubiKey secret action: $SecretToolAction"
        }
    }
}

#endregion

#region Action dispatch and interactive menu

function Invoke-HoldMyTimezoneAction {
    <#
    .SYNOPSIS
    Dispatches one repository operation using the resolved command-line options.
    #>

    param([Parameter(Mandatory)][string]$RequestedAction)

    switch ($RequestedAction) {
        'Preflight' {
            Invoke-HoldMyTimezonePreflight
        }
        'Restore' {
            Invoke-HoldMyTimezoneRestore
        }
        'Build' {
            Invoke-HoldMyTimezoneBuild
        }
        'Test' {
            Invoke-HoldMyTimezoneTest
        }
        'ValidateStoreListing' {
            Invoke-HoldMyTimezoneStoreListingValidation
        }
        'GenerateAssets' {
            Invoke-HoldMyTimezoneAssetGeneration
        }
        'PublishUnpackaged' {
            Invoke-HoldMyTimezoneUnpackagedPublish
        }
        'PackageMsix' {
            Invoke-HoldMyTimezoneMsixPackage
        }
        'InstallDebugMsix' {
            Invoke-HoldMyTimezoneDebugMsixInstall
        }
        'CreateInstaller' {
            Invoke-HoldMyTimezoneInstallerCreation
        }
        'ProtectSecret' {
            Invoke-HoldMyTimezoneSecretTool
        }
        'ProtectSecretYubiKey' {
            Invoke-HoldMyTimezoneYubiKeySecretTool
        }
        'BuildInfo' {
            Invoke-HoldMyTimezoneBuildInfo
        }
        default {
            throw "Unsupported HoldMyTimezone action: $RequestedAction"
        }
    }
}

function Invoke-HoldMyTimezoneActionForAgent {
    <#
    .SYNOPSIS
    Runs a noninteractive operation and reports its result or failure consistently.
    #>

    param([Parameter(Mandatory)][string]$RequestedAction)

    $started = Get-Date
    if (-not $AsJson) {
        Invoke-HoldMyTimezoneAction -RequestedAction $RequestedAction
        return
    }

    try {
        $output = @(Invoke-HoldMyTimezoneAction -RequestedAction $RequestedAction *>&1 | ForEach-Object { "$_" })
        [pscustomobject]@{
            action = $RequestedAction
            succeeded = $true
            startedAt = $started.ToString('O')
            endedAt = (Get-Date).ToString('O')
            output = $output
        } | ConvertTo-Json -Depth 4
    }
    catch {
        [pscustomobject]@{
            action = $RequestedAction
            succeeded = $false
            startedAt = $started.ToString('O')
            endedAt = (Get-Date).ToString('O')
            error = $_.Exception.Message
        } | ConvertTo-Json -Depth 4
        exit 1
    }
}

function Show-HoldMyTimezoneMenu {
    <#
    .SYNOPSIS
    Runs the interactive repository menu until the user chooses to exit.
    #>

    while ($true) {
        Initialize-SharedBootstrap -ClearScreen
        Show-Banner -Title 'HoldMyTimezone Control Center' -Subtitle 'Build, validate, package, and repository helpers'
        Invoke-HoldMyTimezonePreflight
        Write-Section -Title 'Actions'
        Write-MenuItem -Key '1' -Label 'Restore solution'
        Write-MenuItem -Key '2' -Label 'Build solution (x64)'
        Write-MenuItem -Key '3' -Label 'Test solution (x64)'
        Write-MenuItem -Key '5' -Label 'Validate Store listing'
        Write-MenuItem -Key '6' -Label 'Generate Store/package assets'
        Write-MenuItem -Key '7' -Label 'Publish unpackaged x64 build'
        Write-MenuItem -Key '9' -Label 'DPAPI secret helper'
        Write-MenuItem -Key '10' -Label 'YubiKey secret helper'
        Write-MenuItem -Key '0' -Label 'Exit'

        $choice = Read-MenuChoice -Prompt 'Select' -AllowedChoices @('0', '1', '2', '3', '5', '6', '7', '9', '10')
        if ($choice -eq '0') {
            Show-Footer -ScriptName $script:ScriptName -Status 'COMPLETED' -StartTime $script:StartedAt -EndTime (Get-Date)
            return
        }

        $selectedAction = switch ($choice) {
            '1' {
                'Restore'
            }
            '2' {
                'Build'
            }
            '3' {
                'Test'
            }
            '5' {
                'ValidateStoreListing'
            }
            '6' {
                'GenerateAssets'
            }
            '7' {
                'PublishUnpackaged'
            }
            '9' {
                'ProtectSecret'
            }
            '10' {
                'ProtectSecretYubiKey'
            }
        }

        try {
            Write-Section -Title $selectedAction
            Invoke-HoldMyTimezoneAction -RequestedAction $selectedAction
            Write-Host ''
            Write-Host "Action completed: $selectedAction" -ForegroundColor Green
        }
        catch {
            Show-FooterError -ScriptName $script:ScriptName -ErrorMessage $_.Exception.Message -StartTime $script:StartedAt -EndTime (Get-Date)
        }

        Wait-ForEnter
    }
}

#endregion

if ($Help -or (@($PassThruArguments) -contains '--help') -or (@($PassThruArguments) -contains '-h') -or (@($PassThruArguments) -contains '/?')) {
    Get-Help $PSCommandPath -Detailed
    exit 0
}

Initialize-SharedBootstrap

if ($script:InteractiveMode) {
    Show-HoldMyTimezoneMenu
    exit 0
}

if ($Action -eq 'Menu') {
    Show-HoldMyTimezoneMenu
    exit 0
}

Invoke-HoldMyTimezoneActionForAgent -RequestedAction $Action
