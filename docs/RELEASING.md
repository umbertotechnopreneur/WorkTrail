# Preparing Windows packages

HoldMyTimezone targets Windows 11 x64 and ARM64. Portable ZIPs and local per-user MSI installers are built from the current source. Store packaging and publication are separate tasks that require explicit authorization.

Both formats are framework-dependent. Users need the compatible Microsoft .NET 10 Runtime for their architecture from [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). The unpackaged UI also needs the shared [Windows App Runtime](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/downloads). Users with compatible runtimes can use the matching package immediately; missing runtimes must be installed separately.

## Local packages

After dependencies have been restored with the owner's permission, `scripts/HoldMyTimezone.ps1 -Action PublishUnpackaged` publishes without restoring packages automatically. Local and authorized release output uses the owner's personal Certum code-signing certificate with a timestamp. Connect SimplySign in the current Windows account; if more than one matching certificate exists, select its public thumbprint with the process variable `VIBEWARE_RELEASE_CERTIFICATE_THUMBPRINT`. Store signing remains separate and requires an exactly matching package publisher.

`scripts/New-PortableReleaseArchive.ps1` creates a ZIP and checksum from a framework-dependent publish. Pass `-Preview` for a version below 1.0.0.

`scripts/New-LocalWindowsMsi.ps1` prepares a per-user development-signed MSI. Supply the published directory, version, architecture, existing WiX executable and extension DLL paths, and the matching Windows App Runtime metadata. The prerequisite action is compiled from the included source. The command does not install or download tools, install the application, or run tests. Its MSI uses the prior WorkTrail upgrade identity; review the installed-product migration before distribution.

Output and staging belong under this repository's ignored `artifacts/` directory. Preserve the previous deliverable until its replacement is ready, and do not delete application data or shared SDK caches.

## CI and publication

The release workflow and synthetic packaging fixtures have been adapted for framework-dependent output but have not been run. A dispatch restores dependencies on GitHub's Windows runners and runs the portable packaging checks; explain that scope and obtain the owner's authorization first. No CI run, release, tag, MSI installation, or Store submission is implied by these local packaging changes.
