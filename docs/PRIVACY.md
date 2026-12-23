# HoldMyTimezone privacy

The current app provides a time-zone availability planner, desktop clocks and astronomy widgets. It does not record keyboard or mouse activity, inspect the active application, capture screenshots, analyze your work with AI, build timesheets or search activity history.

## Local preferences and existing data

HoldMyTimezone saves the confirmed home city, first-run completion flag, selected cities, availability schedules and personal exceptions, language, theme, window placement, open widget state and startup preferences in its local settings file. Welcome suggests a city from the Windows time zone and asks you to confirm it. It does not request precise location or access the network to make that suggestion. The city catalog works offline. The random installation identifier scopes the shared runtime. It is not an account.

Planner PDF export renders the selected interval locally and writes it to the destination you choose. It does not upload the PDF or create events in an external calendar.

Widget startup does not open or alter activity databases, screenshot folders or AI results left by earlier versions. Those files remain on your PC. This change does not erase them or configure an older installed copy that may still be running.

## Network sources

The world-city catalog and bundled holiday/saint catalog are local. Optional current weather uses OpenWeather; satellite and space-weather views can request public external data. The requested cities or astronomical coordinates are used for those features, without sending screenshots or activity history. A failed remote source is reported separately from the local clock or astronomy calculation.

Weather credentials use the Windows user/process environment variable `HOLDMYTIMEZONE_OPENWEATHER_API_KEY`. They are not saved in the preference file, command arguments or logs.

## Logs and crash reports

The app keeps local diagnostic logs for startup, persistence, interop and unexpected failures. Log-sharing actions create a bounded, redacted copy only when you request them. By default, the app attempts to send terminal startup failures and unhandled process crashes to Sentry. Delivery depends on network availability. Reports contain the error type, operation, method and module names, app version, operating system, architecture and time; they do not include the exception message, local logs or activity data. Handled errors remain local. Sentry receives the request and may see its source IP address. Set `VIBEWARE_ERROR_REPORTING=off` to disable remote reports. The project destination is set at build time.

The public [privacy policy](https://umbertogiacobbi.biz/privacy/) and [terms](https://umbertogiacobbi.biz/terms/) remain separate from these implementation notes. See [third-party notices](../THIRD_PARTY_NOTICES.md) for dependency and data-source attribution.
