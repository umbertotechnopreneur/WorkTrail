# SPDX-License-Identifier: MIT

function Read-VibeWareMsixEntry {
    param([IO.Compression.ZipArchive]$Archive, [string]$Name)
    $entry = $Archive.GetEntry($Name)
    if (-not $entry -or $entry.Length -gt 1MB) { throw "Invalid MSIX entry: $Name" }
    $reader = [IO.StreamReader]::new($entry.Open())
    try { $reader.ReadToEnd() }
    finally { $reader.Dispose() }
}

function Test-VibeWareRuntimeArchitecture {
    param([string]$Library, [uint16]$Machine)
    if (-not (Test-Path -LiteralPath $Library -PathType Leaf)) { return $false }
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($Library))
    try {
        if ($reader.BaseStream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D) { return $false }
        $reader.BaseStream.Position = 0x3C
        $offset = $reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt $reader.BaseStream.Length - 6) { return $false }
        $reader.BaseStream.Position = $offset
        return $reader.ReadUInt32() -eq 0x00004550 -and $reader.ReadUInt16() -eq $Machine
    }
    finally { $reader.Dispose() }
}

function Assert-VibeWareDotNetRuntime {
    param(
        [Parameter(Mandatory)][ValidateSet('x64', 'arm64')][string]$Architecture,
        [Parameter(Mandatory)][version]$Minimum,
        [Parameter(Mandatory)][string]$ProductName
    )
    $machine = if ($Architecture -eq 'x64') { 0x8664 } else { 0xAA64 }
    $systemArchitecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString()
    if ($systemArchitecture -notin @('X64', 'Arm64') -or ($Architecture -eq 'arm64' -and $systemArchitecture -ne 'Arm64')) {
        throw "The $ProductName MSIX targets Windows $Architecture. Choose a package for this PC ($systemArchitecture)."
    }
    $programFiles = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
    $defaultRoot = Join-Path $programFiles 'dotnet'
    if ($systemArchitecture -eq 'Arm64' -and $Architecture -eq 'x64') {
        $defaultRoot = Join-Path $defaultRoot 'x64'
    }
    $registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64')
    try {
        $key = $registry.OpenSubKey("SOFTWARE\dotnet\Setup\InstalledVersions\$Architecture")
        try { $registeredRoot = if ($key) { $key.GetValue('InstallLocation') } }
        finally { if ($key) { $key.Dispose() } }
    }
    finally { $registry.Dispose() }

    # Follow apphost discovery order and inspect the selected architecture without running a host.
    $roots = @([Environment]::GetEnvironmentVariable("DOTNET_ROOT_$($Architecture.ToUpperInvariant())"),
        $env:DOTNET_ROOT, $registeredRoot, $defaultRoot)
    foreach ($root in $roots) {
        if (-not $root -or -not [IO.Path]::IsPathFullyQualified($root)) { continue }
        $fxr = Join-Path $root 'host/fxr'
        if (-not (Test-Path -LiteralPath $fxr -PathType Container)) { continue }
        $hostLibrary = Get-ChildItem -LiteralPath $fxr -Directory |
            Where-Object { Test-VibeWareRuntimeArchitecture (Join-Path $_.FullName 'hostfxr.dll') $machine } |
            Select-Object -First 1
        if (-not $hostLibrary) { continue }
        $framework = Join-Path $root 'shared/Microsoft.NETCore.App'
        if (Test-Path -LiteralPath $framework -PathType Container) {
            foreach ($directory in Get-ChildItem -LiteralPath $framework -Directory) {
                if ($directory.Name -match '^10\.\d+\.\d+$' -and
                    (Test-VibeWareRuntimeArchitecture (Join-Path $directory.FullName 'coreclr.dll') $machine) -and
                    (Test-Path -LiteralPath (Join-Path $directory.FullName 'hostpolicy.dll') -PathType Leaf) -and
                    (Test-Path -LiteralPath (Join-Path $directory.FullName 'Microsoft.NETCore.App.deps.json') -PathType Leaf)) { return }
            }
        }
        break
    }
    throw "$ProductName requires Microsoft .NET Runtime 10 for Windows $Architecture. Install it from https://dotnet.microsoft.com/download/dotnet/10.0 and run setup again."
}

function Get-VibeWareMsixDotNetRequirement {
    param(
        [Parameter(Mandatory)][string]$PackagePath,
        [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9.-]+$')][string]$ExecutableName
    )
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath).Path)
    try {
        [xml]$manifest = Read-VibeWareMsixEntry $archive 'AppxManifest.xml'
        $config = Read-VibeWareMsixEntry $archive "$ExecutableName.runtimeconfig.json" | ConvertFrom-Json -AsHashtable
    }
    finally { $archive.Dispose() }

    $identity = $manifest.SelectSingleNode("/*[local-name()='Package']/*[local-name()='Identity']")
    if (-not $identity) { throw 'The MSIX does not have a package identity.' }
    $architecture = $identity.GetAttribute('ProcessorArchitecture')
    if ($architecture -notin @('x64', 'arm64')) { throw "Unsupported MSIX architecture: $architecture." }

    $options = $config['runtimeOptions']
    if (-not $options -or $options.ContainsKey('includedFrameworks') -or
        ($options.ContainsKey('framework') -and $options.ContainsKey('frameworks')) -or
        ($options.ContainsKey('rollForward') -and $options['rollForward'] -notin @('Minor', 'LatestMinor', 'LatestPatch')) -or
        ($options.ContainsKey('applyPatches') -and $options['applyPatches'] -ne $true)) {
        throw 'The MSIX must use the shared Microsoft .NET 10 Runtime.'
    }
    $frameworks = @(if ($options.ContainsKey('framework')) { $options['framework'] } else { $options['frameworks'] })
    if ($frameworks.Count -ne 1 -or -not $frameworks[0] -or $frameworks[0]['name'] -ne 'Microsoft.NETCore.App' -or
        $frameworks[0]['version'] -notmatch '^10\.\d+\.\d+$') {
        throw 'The MSIX does not declare a supported Microsoft .NET 10 runtime.'
    }

    [pscustomobject]@{
        Name = $identity.GetAttribute('Name')
        Publisher = $identity.GetAttribute('Publisher')
        Architecture = $architecture
        Version = [version]$identity.GetAttribute('Version')
        MinimumRuntime = [version]$frameworks[0]['version']
    }
}

function Assert-VibeWareMsixDotNetRuntime {
    param(
        [Parameter(Mandatory)][string]$PackagePath,
        [Parameter(Mandatory)][string]$ExecutableName,
        [Parameter(Mandatory)][string]$ProductName
    )
    $requirement = Get-VibeWareMsixDotNetRequirement -PackagePath $PackagePath -ExecutableName $ExecutableName
    Assert-VibeWareDotNetRuntime -Architecture $requirement.Architecture -Minimum $requirement.MinimumRuntime -ProductName $ProductName
}
