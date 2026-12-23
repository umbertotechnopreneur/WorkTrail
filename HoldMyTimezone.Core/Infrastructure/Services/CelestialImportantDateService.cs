// SPDX-License-Identifier: MIT
/* VBWR B
 *
 * Project: HoldMyTimezone
 * Repository: https://github.com/umbertotechnopreneur/HoldMyTimezone
 * Creator: Umberto Giacobbi | https://umbertogiacobbi.biz
 *
 * VibeWare: Human intent, AI execution, and plenty of tokens
 * Manifesto: https://umbertogiacobbi.biz/vibeware/manifesto
 *
 * Modified with AI: OpenAI Codex; added this header on 2026-10-10.
 * Human guidance: Umberto Giacobbi; requested VibeWare branding.
 *
 * Copyright (c) 2026 Umberto Giacobbi
 * License: MIT - see LICENSE
 *
 * VBWR E */

using System.Text.Json;
using System.Text.Json.Serialization;
using HoldMyTimezone.Application;

namespace HoldMyTimezone.Services;

/// <summary>Loads a strict local catalog of recurring important dates and projects its next occurrences into the observer's time zone.</summary>
internal static class CelestialImportantDateService
{

    #region Fields
    private static readonly Lazy<ImportantDateCatalog> Data = new(LoadCatalog);

    #endregion

    #region Methods and properties

    /// <summary>Returns local all-day dates occurring in the next 367 calendar days, including only the next annual occurrence of each entry.</summary>
    internal static IReadOnlyList<CelestialAgendaEvent> BuildUpcoming(DateTimeOffset instantUtc, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var localStart = DateOnly.FromDateTime(TimeZoneRules.ConvertTime(instantUtc, zone).DateTime);
        var localEnd = localStart.AddDays(367);
        var events = new List<CelestialAgendaEvent>();
        foreach (var item in Data.Value.Dates)
        {
            for (var year = localStart.Year; year <= localStart.Year + 1; year++)
            {
                var date = new DateOnly(year, item.Month, item.Day);
                if (date < localStart || date > localEnd)
                {
                    continue;
                }

                var startUtc = TimeZoneRules.StartOfDay(date, zone);
                if (DateOnly.FromDateTime(TimeZoneRules.ConvertTime(startUtc, zone).DateTime) != date)
                {
                    // Do not move an all-day observance from a skipped date to the following date.
                    continue;
                }
                events.Add(new CelestialAgendaEvent(CelestialEventKind.ImportantDate, startUtc, null,
                    TimeZoneRules.ConvertTime(startUtc, zone), null, ImportantDateId: item.Id));
            }
        }

        return Array.AsReadOnly(events.OrderBy(item => item.StartUtc).ToArray());
    }

    #endregion

    #region Implementation

    /// <summary>Reads and validates recurring dates, rejecting duplicates and invalid annual dates.</summary>
    private static ImportantDateCatalog LoadCatalog()
    {
        using var stream = typeof(CelestialImportantDateService).Assembly.GetManifestResourceStream("HoldMyTimezone.Data.important-dates.json")
            ?? throw new InvalidDataException("The embedded important-date catalog is missing.");
        var catalog = JsonSerializer.Deserialize<ImportantDateCatalog>(stream, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectRequiredConstructorParameters = true
        }) ?? throw new InvalidDataException("The embedded important-date catalog is empty.");
        if (catalog.SchemaVersion != 1 || catalog.Dates is null || catalog.Dates.Count == 0)
        {
            throw new InvalidDataException("The important-date catalog metadata is unsupported.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in catalog.Dates)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || !ids.Add(item.Id)
                || !item.Id.All(character => char.IsAsciiLetterOrDigit(character) || character == '-')
                || item.Month is < 1 or > 12)
            {
                throw new InvalidDataException("The important-date catalog contains an invalid or duplicate entry.");
            }

            try
            {
                _ = new DateOnly(2001, item.Month, item.Day);
            }
            catch (ArgumentOutOfRangeException exception)
            {
                throw new InvalidDataException("An important-date catalog entry has an invalid annual date.", exception);
            }
        }

        return catalog with { Dates = Array.AsReadOnly(catalog.Dates.ToArray()) };
    }

    #endregion

    #region Nested types

    /// <summary>Contains the versioned collection of recurring important dates.</summary>
    private sealed record ImportantDateCatalog(int SchemaVersion, IReadOnlyList<ImportantDate> Dates);
    /// <summary>Identifies one recurring month-and-day observance.</summary>
    private sealed record ImportantDate(string Id, int Month, int Day);

    #endregion

}
