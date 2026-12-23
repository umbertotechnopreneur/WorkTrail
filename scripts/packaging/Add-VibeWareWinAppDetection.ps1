# Copyright (c) 2026 Umberto Giacobbi. SPDX-License-Identifier: MIT
# Augment an authored MSI with the signed, immediate prerequisite detector.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Source,
    [Parameter(Mandatory)][string]$ActionDll,
    [Parameter(Mandatory)][string]$MetadataPath,
    [string]$UISource,
    [ValidatePattern('^3\.\d+\.\d+$')][string]$PythonVersion,
    [Parameter(Mandatory)][ValidateSet('x64','arm64')][string]$Architecture,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{40}$')][string]$ExpectedThumbprint,
    [switch]$DevelopmentSigning
)
$ErrorActionPreference = 'Stop'
$sourcePath = (Resolve-Path -LiteralPath $Source).Path
$action = (Resolve-Path -LiteralPath $ActionDll).Path
$signature = Get-AuthenticodeSignature -LiteralPath $action
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $ExpectedThumbprint) {
    throw 'The prerequisite action must have the expected valid signature.'
}
if ($DevelopmentSigning) {
    $developmentCertificate = & (Join-Path $PSScriptRoot 'Get-VibeWareDevelopmentCertificate.ps1') -Publisher 'CN=Umberto Giacobbi'
    try {
        if ($developmentCertificate.Thumbprint -ne $ExpectedThumbprint) { throw 'The action must use the shared development certificate.' }
    } finally { $developmentCertificate.Dispose() }
} elseif (!$signature.TimeStamperCertificate) {
    throw 'A release prerequisite action must have a timestamped signature.'
}
$stream = [IO.File]::OpenRead($action)
try {
    $reader = [IO.BinaryReader]::new($stream)
    if ($reader.ReadUInt16() -ne 0x5a4d) { throw 'The prerequisite action is not a PE binary.' }
    $stream.Position = 0x3c
    $offset = $reader.ReadInt32()
    if ($offset -lt 64 -or $offset -gt $stream.Length - 6) { throw 'Invalid prerequisite action PE header.' }
    $stream.Position = $offset
    if ($reader.ReadUInt32() -ne 0x4550) { throw 'Invalid prerequisite action PE signature.' }
    $machine = $reader.ReadUInt16()
    $expectedMachine = if ($Architecture -eq 'arm64') { 0xaa64 } else { 0x8664 }
    if ($machine -ne $expectedMachine) { throw 'Prerequisite action architecture does not match the MSI.' }
} finally { $stream.Dispose() }
$metadata = Get-Content -LiteralPath (Resolve-Path -LiteralPath $MetadataPath).Path -Raw | ConvertFrom-Json
if ($metadata.Release.Major -ne 2 -or $metadata.Runtime.Identity.PublisherId -cne '8wekyb3d8bbwe') { throw 'Unexpected Windows App Runtime metadata.' }
$runtime = $metadata.Runtime
$ddlm = if ($Architecture -eq 'arm64') { $runtime.Packages.DDLM.Arm64.PackageFamilyName } else { $runtime.Packages.DDLM.X64.PackageFamilyName }
$properties = @{
    VIBEWARE_WINAPP_STATUS='UNKNOWN'; VIBEWARE_WINAPP_VERSION=$runtime.Version.String;
    VIBEWARE_WINAPP_SINGLETON_VERSION=$runtime.VersionSingleton.String;
    VIBEWARE_WINAPP_FRAMEWORK_FAMILY=$runtime.Packages.Framework.PackageFamilyName;
    VIBEWARE_WINAPP_MAIN_FAMILY=$runtime.Packages.Main.PackageFamilyName;
    VIBEWARE_WINAPP_SINGLETON_FAMILY=$runtime.Packages.Singleton.PackageFamilyName;
    VIBEWARE_WINAPP_DDLM_FAMILY=$ddlm
}
if ($PythonVersion) { $properties.VIBEWARE_PYTHON_VERSION = $PythonVersion; $properties.VIBEWARE_PYTHON_STATUS = 'UNKNOWN' }
foreach ($entry in $properties.GetEnumerator()) {
    if ([string]::IsNullOrWhiteSpace([string]$entry.Value)) { throw "Missing metadata: $($entry.Key)" }
}
[xml]$xml = Get-Content -LiteralPath $sourcePath -Raw
$namespace = [Xml.XmlNamespaceManager]::new($xml.NameTable)
$namespace.AddNamespace('w', 'http://wixtoolset.org/schemas/v4/wxs')
$uri = $namespace.LookupNamespace('w')
$package = $xml.SelectSingleNode('/w:Wix/w:Package', $namespace)
if (!$package) { throw 'Missing WiX Package element.' }
function Add-Element([Xml.XmlElement]$Parent, [string]$Name, [hashtable]$Attributes) {
    $element = $xml.CreateElement($Name, $uri)
    foreach ($attribute in $Attributes.GetEnumerator()) { $element.SetAttribute($attribute.Key, [string]$attribute.Value) }
    [void]$Parent.AppendChild($element)
    return $element
}
foreach ($entry in $properties.GetEnumerator()) {
    if ($package.SelectSingleNode("w:Property[@Id='$($entry.Key)']", $namespace)) { throw "Duplicate property: $($entry.Key)" }
    $null = Add-Element $package 'Property' @{ Id=$entry.Key; Value=$entry.Value; Secure='yes' }
}
$null = Add-Element $package 'Binary' @{ Id='VibeWarePrerequisiteProbe'; SourceFile=$action }
$null = Add-Element $package 'CustomAction' @{ Id='VibeWareDetectWinAppRuntime'; BinaryRef='VibeWarePrerequisiteProbe'; DllEntry='VibeWareDetectWindowsAppRuntime'; Execute='immediate'; Return='check' }
$null = Add-Element $package 'CustomAction' @{ Id='VibeWareRequireWinAppRuntime'; Error='Something this app needs is missing or could not be checked. Open the setup program.' }
if ($PythonVersion) {
    $null = Add-Element $package 'CustomAction' @{ Id='VibeWareDetectPython'; BinaryRef='VibeWarePrerequisiteProbe'; DllEntry='VibeWareDetectPython'; Execute='immediate'; Return='check' }
    $null = Add-Element $package 'CustomAction' @{ Id='VibeWareRequirePython'; Error='Something this app needs is missing or could not be checked. Open the setup program.' }
}
foreach ($sequenceName in @('InstallUISequence','InstallExecuteSequence')) {
    $sequence = $package.SelectSingleNode("w:$sequenceName", $namespace)
    if (!$sequence) { $sequence = Add-Element $package $sequenceName @{} }
    $null = Add-Element $sequence 'Custom' @{ Action='VibeWareDetectWinAppRuntime'; Before='LaunchConditions'; Condition='NOT (REMOVE = "ALL")' }
    if ($PythonVersion) { $null = Add-Element $sequence 'Custom' @{ Action='VibeWareDetectPython'; Before='LaunchConditions'; Condition='NOT (REMOVE = "ALL")' } }
}
$execute = $package.SelectSingleNode('w:InstallExecuteSequence', $namespace)
$null = Add-Element $execute 'Custom' @{ Action='VibeWareRequireWinAppRuntime'; After='LaunchConditions'; Condition='NOT (REMOVE = "ALL") AND NOT (VIBEWARE_WINAPP_STATUS = "PRESENT")' }
if ($PythonVersion) { $null = Add-Element $execute 'Custom' @{ Action='VibeWareRequirePython'; After='VibeWareRequireWinAppRuntime'; Condition='NOT (REMOVE = "ALL") AND NOT (VIBEWARE_PYTHON_STATUS = "PRESENT")' } }
foreach ($custom in $package.SelectNodes('w:InstallUISequence/w:Custom|w:InstallExecuteSequence/w:Custom', $namespace)) {
    if ($custom.GetAttribute('Action') -like 'override Wix4NetFxDotNetCompatibilityCheck_*') { $custom.SetAttribute('Condition', 'NOT (REMOVE = "ALL")') }
}
if ($UISource) {
    $uiPath = (Resolve-Path -LiteralPath $UISource).Path
    [xml]$uiXml = Get-Content -LiteralPath $uiPath -Raw
    $uiNamespace = [Xml.XmlNamespaceManager]::new($uiXml.NameTable)
    $uiNamespace.AddNamespace('w', $uri)
} else { $uiXml = $xml; $uiNamespace = $namespace }
$requireDotNet = $uiXml.SelectSingleNode('//w:Custom[@Action="VibeWareRequireRuntime"]', $uiNamespace)
if ($requireDotNet) { $requireDotNet.SetAttribute('Condition', 'NOT (REMOVE = "ALL") AND NOT (VibeWareDotNetResult = "0")') }
$missing = $uiXml.SelectSingleNode('//w:Dialog[@Id="VibeWareMissingRuntime"]', $uiNamespace)
$show = $uiXml.SelectSingleNode('//w:Show[@Dialog="VibeWareMissingRuntime"]', $uiNamespace)
if (!$missing -or !$show) { throw 'The shared missing-prerequisite dialog is required.' }
$missing.SelectSingleNode('w:Control[@Id="Runtime"]', $uiNamespace).SetAttribute('Text', '{\VibeWareInstallerFont}Something this app needs is missing or could not be checked.')
$missing.SelectSingleNode('w:Control[@Id="RuntimeMissing"]', $uiNamespace).SetAttribute('Text', '{\VibeWareInstallerFont}Open the setup program to continue.')
$runtimeLink = $missing.SelectSingleNode('w:Control[@Id="RuntimeLink"]', $uiNamespace)
if ($runtimeLink) { [void]$missing.RemoveChild($runtimeLink) }
$condition = 'UILevel = 5 AND NOT (REMOVE = "ALL") AND (NOT (VibeWareDotNetResult = "0") OR NOT (VIBEWARE_WINAPP_STATUS = "PRESENT")'
if ($PythonVersion) { $condition += ' OR NOT (VIBEWARE_PYTHON_STATUS = "PRESENT")' }
$show.SetAttribute('Condition', $condition + ')')
$xml.Save($sourcePath)
if ($UISource) { $uiXml.Save($uiPath) }
