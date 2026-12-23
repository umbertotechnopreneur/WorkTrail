# Manual verification and packaging

Use GitHub Actions to select an architecture and configuration. Build defaults to Debug-Unpackaged. Select x64 and enable tests to run the test suite. The standalone PowerShell workflow verifies scripts and packaging safeguards when explicitly requested.

For local development use `scripts/HoldMyTimezone.ps1 -Action Build -Platform x64`. Run its explicit `Test` action for local tests. Neither local action launches GitHub Actions.

The package workflow produces unsigned portable ZIPs. Leave draft creation off for a packaging rehearsal. For an approved release draft, select the matching version tag, select both architectures and explicitly enable draft creation. Review and publish the resulting draft separately.

GitHub Actions artifacts are retained per workflow, ref, channel and architecture. Cleanup waits for the complete replacement set. Existing GitHub Release assets are managed independently.
