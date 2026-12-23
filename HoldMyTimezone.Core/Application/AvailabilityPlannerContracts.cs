// SPDX-License-Identifier: MIT
namespace HoldMyTimezone.Application;

/// <summary>Identifies a source-backed availability result for an entire time slot.</summary>
public enum AvailabilityState { Available, Reserve, Unavailable, Unknown }

/// <summary>Overrides one local calendar day before holiday and weekly rules.</summary>
public sealed record AvailabilityException(DateOnly Date, AvailabilityState State);

/// <summary>Stores local working hours, weekly rest, reserve margins and personal day overrides.</summary>
public sealed record AvailabilitySchedule(string CityId, TimeOnly Start, TimeOnly End,
    IReadOnlyList<DayOfWeek> RestDays, int ReserveBeforeMinutes = 120, int ReserveAfterMinutes = 120,
    IReadOnlyList<AvailabilityException>? Exceptions = null);

/// <summary>Requests five local calendar days around a live or explicitly selected reference.</summary>
public sealed record AvailabilityPlannerRequest(string? ReferenceCityId = null,
    DateTime? ReferenceLocalTime = null, int StepMinutes = 30);

/// <summary>Contains one passive city header with its saved working rules.</summary>
public sealed record AvailabilityPlannerCity(WorldClockItem Clock, AvailabilitySchedule Schedule, bool IsNonWorkingDay = false);

/// <summary>Identifies the solar phase at a slot's midpoint.</summary>
public enum AvailabilitySolarPhase { Unknown, Day, Sunset, Night }

/// <summary>Contains a local time slot and the reason for its availability.</summary>
public sealed record AvailabilityCell(DateTimeOffset LocalStart, DateTimeOffset LocalEnd,
    AvailabilityState State, string ReasonKey, string? Detail = null, bool IsNonWorkingDay = false)
{
    /// <summary>Gets the solar phase at the midpoint of the slot.</summary>
    public AvailabilitySolarPhase SolarPhase { get; init; } = AvailabilitySolarPhase.Unknown;
}

/// <summary>Identifies the first real instant of a civil date in the selected reference city.</summary>
public sealed record AvailabilityDayBoundary(DateTimeOffset InstantUtc, DateOnly LocalDate);

/// <summary>Identifies source cities sharing a single displayed timeline column.</summary>
public sealed record AvailabilityPlannerGroup(int PrimaryIndex, IReadOnlyList<int> CityIndices);

/// <summary>Represents the same UTC interval in all selected cities, with an optional reference-day boundary.</summary>
public sealed record AvailabilityRow(DateTimeOffset StartUtc, DateTimeOffset EndUtc,
    IReadOnlyList<AvailabilityCell> Cells, AvailabilityDayBoundary? ReferenceDayBoundary = null)
{
    /// <summary>Gets the conservative availability of the displayed groups, when grouping is enabled.</summary>
    public IReadOnlyList<AvailabilityCell>? GroupedCells { get; init; }
}

/// <summary>Contains the complete planner projection; weather always describes current observations.</summary>
public sealed record AvailabilityPlannerSnapshot(string ReferenceCityId, DateTimeOffset ReferenceLocalTime,
    DateTimeOffset InstantUtc, DateTimeOffset NowUtc, int StepMinutes,
    IReadOnlyList<AvailabilityPlannerCity> Cities, IReadOnlyList<AvailabilityRow> Rows,
    WorldClockWeatherStatus WeatherStatus, double MoonPhaseAngleDegrees,
    int NextMoonQuarter, DateTimeOffset NextMoonPhaseUtc)
{
    /// <summary>Gets the saved home city for the first planner column.</summary>
    public string HomeCityId { get; init; } = string.Empty;

    /// <summary>Gets the displayed groups without altering the source city calendars.</summary>
    public IReadOnlyList<AvailabilityPlannerGroup>? DisplayGroups { get; init; }
}
