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

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HoldMyTimezone.Application;

/// <summary>One source-backed national holiday or make-up workday in the bundled agenda catalog.</summary>
internal sealed record CelestialCalendarHoliday(
    DateOnly Date, string Country, string Name, string Kind, string Quality,
    string ArtworkFileName, string SourceUrl);

/// <summary>One fixed-date Latin sanctoral entry with a stable artwork identifier.</summary>
internal sealed record CelestialCalendarSaint(
    int Month, int Day, string EventKey, string NameLatin, string SourceUrl);

/// <summary>Normalized source catalog imported into the application's existing SQLite store.</summary>
internal sealed record CelestialCalendarDataset(
    string Sha256, DateOnly CoverageStart, DateOnly CoverageEnd,
    string HolidayLibrary, string SaintsRevision,
    IReadOnlyList<CelestialCalendarCountrySource> Countries,
    IReadOnlyList<CelestialCalendarHoliday> Holidays,
    IReadOnlyList<CelestialCalendarSaint> Saints);

/// <summary>Source metadata for one national holiday calendar.</summary>
internal sealed record CelestialCalendarCountrySource(string Code, string Name, string Scope, string SourceUrl,
    DateOnly CoverageStart, DateOnly CoverageEnd);

/// <summary>Validates the fixed JSON asset before any catalog rows are persisted or displayed.</summary>
internal static class CelestialCalendarCatalog
{

    #region Fields
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    private static readonly Lazy<CelestialCalendarDataset> Loaded = new(Load);

    #endregion

    #region Methods and properties

    /// <summary>Gets the reviewed catalog embedded in HoldMyTimezone.Core.</summary>
    internal static CelestialCalendarDataset Current => Loaded.Value;

    #endregion

    #region Implementation

    /// <summary>Loads and validates the embedded holiday and sanctoral dataset before publishing it.</summary>
    private static CelestialCalendarDataset Load()
    {
        using var stream = typeof(CelestialCalendarCatalog).Assembly.GetManifestResourceStream(
            "HoldMyTimezone.Data.celestial-calendar.json")
            ?? throw new InvalidDataException("The embedded celestial calendar catalog is missing.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var raw = JsonSerializer.Deserialize<RawDataset>(bytes, JsonOptions)
            ?? throw new InvalidDataException("The celestial calendar catalog is empty.");
        if (raw.SchemaVersion != 3 || raw.HolidayLibrary != "holidays 0.107"
            || raw.SaintsSource.Revision != "1bb2b7c503a701a9713b2f881795afe46044af3b"
            || raw.Countries.Count != CelestialCalendarCountries.All.Count || raw.Saints.Count != 211
            || raw.Holidays.Count == 0)
        {
            throw new InvalidDataException("The celestial calendar catalog version or coverage is unsupported.");
        }

        var start = ParseDate(raw.CoverageStart);
        var end = ParseDate(raw.CoverageEnd);
        if (start != new DateOnly(2026, 1, 1) || end != new DateOnly(2028, 3, 31))
        {
            throw new InvalidDataException("The celestial calendar date range is unsupported.");
        }

        var countries = raw.Countries.Select(item =>
        {
            if (!CelestialCalendarCountries.All.Any(country => country.Code == item.Code)
                || string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Scope)
                || !IsHttps(item.SourceUrl))
            {
                throw new InvalidDataException($"Invalid celestial calendar country: {item.Code}");
            }

            var countryStart = ParseDate(item.CoverageStart);
            var countryEnd = ParseDate(item.CoverageEnd);
            if (countryStart < start || countryEnd > end || countryStart > countryEnd)
                throw new InvalidDataException($"Invalid country coverage: {item.Code}");
            return new CelestialCalendarCountrySource(item.Code, item.Name, item.Scope, item.SourceUrl, countryStart, countryEnd);
        }).ToArray();
        if (countries.Select(item => item.Code).Distinct(StringComparer.Ordinal).Count() != countries.Length)
        {
            throw new InvalidDataException("Duplicate celestial calendar country.");
        }

        var validCodes = countries.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
        var holidays = raw.Holidays.Select(item =>
        {
            var date = ParseDate(item.Date);
            if (date < start || date > end || !validCodes.Contains(item.Country)
                || item.Kind is not ("holiday" or "workday")
                || item.Quality is not ("rule_based" or "estimated" or "provisional" or "official")
                || string.IsNullOrWhiteSpace(item.Name) || !IsArtworkFileName(item.ArtworkFileName)
                || !IsHttps(item.SourceUrl))
            {
                throw new InvalidDataException("Invalid celestial calendar holiday entry.");
            }

            return new CelestialCalendarHoliday(date, item.Country, item.Name, item.Kind,
                item.Quality, item.ArtworkFileName, item.SourceUrl);
        }).ToArray();
        if (holidays.Select(item => (item.Date, item.Country, item.Kind, item.Name)).Distinct().Count() != holidays.Length)
        {
            throw new InvalidDataException("Duplicate celestial calendar holiday entry.");
        }

        var saints = raw.Saints.Select(item =>
        {
            _ = new DateOnly(2000, item.Month, item.Day);
            if (string.IsNullOrWhiteSpace(item.EventKey) || string.IsNullOrWhiteSpace(item.NameLatin)
                || !IsHttps(item.SourceUrl))
            {
                throw new InvalidDataException("Invalid celestial calendar saint entry.");
            }

            return new CelestialCalendarSaint(item.Month, item.Day, item.EventKey,
                item.NameLatin, item.SourceUrl);
        }).ToArray();
        if (saints.Select(item => item.EventKey).Distinct(StringComparer.Ordinal).Count() != saints.Length
            || saints.Select(item => (item.Month, item.Day)).Distinct().Count() != 191)
        {
            throw new InvalidDataException("The celestial calendar saint catalog contains duplicate or missing entries.");
        }

        return new CelestialCalendarDataset(
            Convert.ToHexString(SHA256.HashData(bytes)), start, end, raw.HolidayLibrary,
            raw.SaintsSource.Revision, Array.AsReadOnly(countries), Array.AsReadOnly(holidays), Array.AsReadOnly(saints));
    }

    /// <summary>Parses a catalog date using its invariant ISO format.</summary>
    private static DateOnly ParseDate(string value) => DateOnly.TryParseExact(value, "yyyy-MM-dd",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        ? date : throw new InvalidDataException($"Invalid celestial calendar date: {value}");

    /// <summary>Checks that a provenance link is an absolute HTTPS address.</summary>
    private static bool IsHttps(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps;

    /// <summary>Restricts artwork references to simple PNG filenames.</summary>
    private static bool IsArtworkFileName(string value) => value.EndsWith(".png", StringComparison.Ordinal)
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.');

    #endregion

    #region Nested types

    /// <summary>Represents the serialized calendar catalog before validation.</summary>
    private sealed record RawDataset(
        int SchemaVersion, string CoverageStart, string CoverageEnd, string HolidayLibrary,
        string HolidayScope, RawSaintSource SaintsSource,
        IReadOnlyList<RawCountry> Countries, IReadOnlyList<RawHoliday> Holidays,
        IReadOnlyList<RawSaint> Saints);

    /// <summary>Carries the source revision and coverage of the sanctoral catalog.</summary>
    private sealed record RawSaintSource(string Source, string Revision, string Scope, int DatesCovered, int Entries);
    /// <summary>Carries country scope and provenance from the calendar resource.</summary>
    private sealed record RawCountry(string Code, string Name, string Scope, string SourceUrl, string CoverageStart, string CoverageEnd);
    /// <summary>Carries an unvalidated national observance and its artwork reference.</summary>
    private sealed record RawHoliday(
        string Date, string Country, string Name, string Kind, string Quality,
        string ArtworkFileName, string SourceUrl);
    /// <summary>Carries an unvalidated fixed-date sanctoral entry.</summary>
    private sealed record RawSaint(int Month, int Day, string EventKey, string NameLatin, string SourceUrl);

    #endregion

}
