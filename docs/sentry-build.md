# Sentry build configuration

Sentry destinations are not stored in this repository. On Windows, the build reads the current user's generic credential `VibeWare/Production/Sentry/holdmytimezone` or the `HOLDMYTIMEZONE_SENTRY_DSN` process environment variable. The credential belongs to that Windows account on that PC. On Linux or a separate CI runner, supply the destination through `HOLDMYTIMEZONE_SENTRY_DSN` from an approved local secret store. Do not commit its value or put it on a command line.

The build requires PowerShell 7 (`pwsh`). It writes a generated C# constant in the project's ignored intermediate directory. The value is still recoverable from a distributed executable or assembly; keep build intermediates out of Git and release artifacts. The build stops if no destination is configured. Set `VIBEWARE_ERROR_REPORTING=off` only when deliberately building without reporting. The same setting disables reporting at runtime.

The build configuration for a hosted runner must be set up separately; this repository does not store or provision it.
