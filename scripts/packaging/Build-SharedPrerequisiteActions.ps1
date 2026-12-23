# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
# Build and sign the native MSI prerequisite custom action. This command does
# not install components or run tests.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('x64','arm64')][string]$Architecture,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedThumbprint,
    [Parameter(Mandatory)][string]$SignerPath
)
$ErrorActionPreference = 'Stop'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if ($LASTEXITCODE -ne 0 -or !$installation) { throw 'Visual Studio C++ Build Tools are required.' }
$devcmd = Join-Path $installation 'Common7/Tools/VsDevCmd.bat'
$source = Join-Path $PSScriptRoot 'native/SharedPrerequisiteActions.cpp'
$header = Join-Path $PSScriptRoot 'native/SharedWindowsAppRuntime.h'
$pythonHeader = Join-Path $PSScriptRoot 'native/SharedPythonRuntime.h'
$signer = (Resolve-Path -LiteralPath $SignerPath).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($output) | Out-Null
foreach ($path in @($devcmd, $source, $header, $pythonHeader, $signer, $output)) {
    if ($path -match '["%!&|<>^\r\n]') { throw "Unsupported character in build path: $path" }
    if (!(Test-Path -LiteralPath $path)) { throw "Missing build input: $path" }
}
$dll = Join-Path $output 'SharedPrerequisiteActions.dll'
$obj = Join-Path $output 'SharedPrerequisiteActions.obj'
if (Test-Path -LiteralPath $dll) { throw "Output already exists: $dll" }
$command = 'call "{0}" -arch={1} -host_arch=x64 >nul && cl /nologo /std:c++20 /EHsc /LD /W4 /WX /Fo"{2}" "{3}" /link /OUT:"{4}" msi.lib runtimeobject.lib windowsapp.lib version.lib advapi32.lib' -f $devcmd,$Architecture,$obj,$source,$dll
Push-Location -LiteralPath $output
try { & cmd.exe /d /c $command; if ($LASTEXITCODE -ne 0) { throw "Native compilation failed: $LASTEXITCODE" } }
finally { Pop-Location }
& $signer -Path $dll
$signature = Get-AuthenticodeSignature -LiteralPath $dll
if ($signature.SignerCertificate.Thumbprint -ne $ExpectedThumbprint) { throw 'The action signer does not match the requested certificate.' }
Write-Output $dll
