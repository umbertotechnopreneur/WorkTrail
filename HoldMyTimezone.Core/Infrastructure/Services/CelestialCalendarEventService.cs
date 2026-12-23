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

using HoldMyTimezone.Application;

namespace HoldMyTimezone.Services;

/// <summary>Places offline calendar observances in the same city-local celestial event timeline.</summary>
internal static class CelestialCalendarEventService
{

    #region Methods and properties
    /// <summary>Projects selected holidays and saints onto the city-local agenda.</summary>
    internal static IReadOnlyList<CelestialAgendaEvent> Build(
        CelestialSnapshot snapshot, TimeZoneInfo zone,
        IReadOnlyList<CelestialCalendarHoliday> holidays,
        IReadOnlyList<CelestialCalendarSaint> saints,
        IReadOnlyList<string> selectedCountries, bool showSaints,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(zone);
        var endUtc = snapshot.InstantUtc.AddDays(2);
        var startDate = DateOnly.FromDateTime(snapshot.LocalTime.DateTime);
        var endDate = DateOnly.FromDateTime(TimeZoneRules.ConvertTime(endUtc, zone).DateTime);
        return BuildRange(startDate, endDate, endUtc, zone, holidays, saints, selectedCountries,
            showSaints, cancellationToken, continuousAgenda: true);
    }

    /// <summary>Projects all selected observances across a city-local date interval.</summary>
    internal static IReadOnlyList<CelestialAgendaEvent> BuildRange(
        DateOnly startDate, DateOnly endDate, DateTimeOffset endUtc, TimeZoneInfo zone,
        IReadOnlyList<CelestialCalendarHoliday> holidays, IReadOnlyList<CelestialCalendarSaint> saints,
        IReadOnlyList<string> selectedCountries, bool showSaints, CancellationToken cancellationToken,
        bool continuousAgenda = false)
    {
        var selected = selectedCountries.ToHashSet(StringComparer.Ordinal);
        var holidaysByDate = holidays.Where(holiday => holiday.Date >= startDate && holiday.Date <= endDate
                && holiday.Kind == "holiday" && selected.Contains(holiday.Country))
            .ToLookup(holiday => holiday.Date);
        var saintsByDay = saints.ToLookup(saint => (saint.Month, saint.Day));
        var events = new List<CelestialAgendaEvent>();

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var dayStart = TimeZoneRules.StartOfDay(date, zone);
            if (DateOnly.FromDateTime(TimeZoneRules.ConvertTime(dayStart, zone).DateTime) != date)
            {
                // A civil date removed by a date-line change has no local calendar events.
                continue;
            }
            var national = holidaysByDate[date].ToArray();
            var dailySaints = showSaints ? saintsByDay[(date.Month, date.Day)].ToArray() : [];
            if (national.Length == 0 && dailySaints.Length == 0)
            {
                continue;
            }

            var anchor = continuousAgenda ? AtNineLocal(date, zone) : dayStart;
            if (anchor >= endUtc)
            {
                continue;
            }
            var orderedHolidays = national.OrderBy(item => item.ArtworkFileName, StringComparer.Ordinal)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .ThenBy(item => item.Country, StringComparer.Ordinal);
            // The continuous agenda keeps one representative holiday at its shared local time.
            foreach (var holiday in continuousAgenda ? orderedHolidays.Take(1) : orderedHolidays)
            {
                events.Add(new CelestialAgendaEvent(CelestialEventKind.Holiday, anchor, null,
                    TimeZoneInfo.ConvertTime(anchor, zone), null,
                    CalendarCountryCode: holiday.Country, CalendarLabel: holiday.Name,
                    CalendarQuality: holiday.Quality, CalendarArtworkFileName: holiday.ArtworkFileName,
                    CalendarDate: date));
            }

            foreach (var saint in dailySaints)
            {
                events.Add(new CelestialAgendaEvent(CelestialEventKind.Saint, anchor, null,
                    TimeZoneInfo.ConvertTime(anchor, zone), null,
                    CalendarLabel: saint.NameLatin, CalendarEntryKey: saint.EventKey, CalendarDate: date));
            }
        }

        return events;
    }

    #endregion

    #region Implementation

    /// <summary>Converts the calendar display anchor of nine in the morning to UTC.</summary>
    private static DateTimeOffset AtNineLocal(DateOnly date, TimeZoneInfo zone) =>
        new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(9, 0)), zone));

    #endregion

}
