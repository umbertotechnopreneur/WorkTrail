// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using NodaTime;
using NodaTime.TimeZones;

namespace HoldMyTimezone.Services;

/// <summary>Maps installed time-zone identifiers to the bundled IANA historical rules.</summary>
internal static class TimeZoneRules
{
    private static readonly ConcurrentDictionary<string, DateTimeZone> Zones = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Returns the IANA zone for an installed Windows or IANA identifier.</summary>
    internal static DateTimeZone GetZone(TimeZoneInfo zone) => Zones.GetOrAdd(zone.Id, static id =>
    {
        var provider = DateTimeZoneProviders.Tzdb;
        var resolved = provider.GetZoneOrNull(id);
        if (resolved is not null)
        {
            return resolved;
        }

        if (TzdbDateTimeZoneSource.Default.WindowsMapping.PrimaryMapping.TryGetValue(id, out var ianaId))
        {
            return provider[ianaId];
        }

        throw new TimeZoneNotFoundException($"No IANA time zone is mapped to '{id}'.");
    });

    /// <summary>Projects an instant using historical IANA rules.</summary>
    internal static DateTimeOffset ConvertTime(DateTimeOffset instant, TimeZoneInfo zone) =>
        Instant.FromDateTimeOffset(instant).InZone(GetZone(zone)).ToDateTimeOffset();

    /// <summary>Returns the count of possible instants for a local civil time.</summary>
    internal static int CountLocalMappings(DateTime local, TimeZoneInfo zone) =>
        GetZone(zone).MapLocal(LocalDateTime.FromDateTime(DateTime.SpecifyKind(local, DateTimeKind.Unspecified))).Count;

    /// <summary>Converts an unambiguous local time to UTC.</summary>
    internal static DateTimeOffset LocalToUtc(DateTime local, TimeZoneInfo zone) =>
        GetZone(zone).AtStrictly(LocalDateTime.FromDateTime(DateTime.SpecifyKind(local, DateTimeKind.Unspecified)))
            .ToInstant().ToDateTimeOffset();

    /// <summary>Finds the first instant on or after a civil date, including an entirely skipped date.</summary>
    internal static DateTimeOffset StartOfDay(DateOnly date, TimeZoneInfo zone)
    {
        var iana = GetZone(zone);
        var candidate = new LocalDate(date.Year, date.Month, date.Day);
        for (var attempts = 0; attempts < 3; attempts++)
        {
            try
            {
                return iana.AtStartOfDay(candidate).ToInstant().ToDateTimeOffset();
            }
            catch (SkippedTimeException)
            {
                // A date-line transition can remove an entire civil date.
                candidate = candidate.PlusDays(1);
            }
        }

        throw new InvalidDataException($"No local day boundary was found for '{zone.Id}' near {date:yyyy-MM-dd}.");
    }

    /// <summary>Returns the UTC offset at the supplied instant.</summary>
    internal static TimeSpan GetUtcOffset(DateTimeOffset instant, TimeZoneInfo zone) =>
        GetZone(zone).GetUtcOffset(Instant.FromDateTimeOffset(instant)).ToTimeSpan();

    /// <summary>Returns whether daylight saving is active at the supplied instant.</summary>
    internal static bool IsDaylightSavingTime(DateTimeOffset instant, TimeZoneInfo zone) =>
        IsDaylightSavingTime(Instant.FromDateTimeOffset(instant), GetZone(zone));

    /// <summary>Normalizes Ireland's negative winter saving to the familiar summer-time display.</summary>
    internal static bool IsDaylightSavingTime(Instant instant, DateTimeZone zone)
    {
        var interval = zone.GetZoneInterval(instant);
        if (zone.Id == "Europe/Dublin")
        {
            if (interval.Savings.Seconds < 0)
            {
                return false;
            }

            if (interval.Savings == Offset.Zero &&
                ((interval.HasStart && zone.GetZoneInterval(interval.Start - Duration.FromTicks(1)).Savings.Seconds < 0)
                 || (interval.HasEnd && zone.GetZoneInterval(interval.End).Savings.Seconds < 0)))
            {
                // TZDB represents Irish winter as negative saving, with zero saving in summer.
                return true;
            }
        }

        return interval.Savings != Offset.Zero;
    }
}
