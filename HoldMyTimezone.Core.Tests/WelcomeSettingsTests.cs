// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HoldMyTimezone.Application;
using HoldMyTimezone.Services;
using Xunit;

namespace HoldMyTimezone.Core.Tests;

/// <summary>Protects offline first-run setup and atomic persistence of the confirmed home city.</summary>
public sealed class WelcomeSettingsTests
{
    #region Implementation

    /// <summary>A fresh install assumes no location and persists the completion flag only after a valid choice.</summary>
    [Fact]
    public async Task Welcome_RequiresAValidCityAndPersistsOneAtomicSelection()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "welcome-data", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LocalStore(directory);
            var clocks = new WorldClockService(CatalogPath());
            await using (var application = new HoldMyTimezoneApplication(store, worldClockService: clocks))
            {
                var initial = (await application.GetSettingsAsync(CancellationToken.None)).Value!;

                Assert.False(initial.WelcomeCompleted);
                Assert.Empty(initial.WorldClockCityIds!);

                var invalid = await application.PatchSettingsAsync(Home("missing-city"), CancellationToken.None);

                Assert.False(invalid.Succeeded);
                Assert.False(store.LoadSettings().WelcomeCompleted);

                var cancelled = new CancellationToken(canceled: true);

                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => application.PatchSettingsAsync(Home("rome"), cancelled));
                Assert.False(store.LoadSettings().WelcomeCompleted);

                var saved = await application.PatchSettingsAsync(Home("rome"), CancellationToken.None);

                Assert.True(saved.Succeeded);
                Assert.Equal("rome", saved.Value!.HomeCityId);
                Assert.Equal("rome", saved.Value.AstronomyAgendaCityId);
                Assert.Equal(new[] { "rome" }, saved.Value.WorldClockCityIds);
                Assert.True(saved.Value.WelcomeCompleted);
            }
            var reopened = new LocalStore(directory).LoadSettings();

            Assert.True(reopened.WelcomeCompleted);
            Assert.Equal("rome", reopened.HomeCityId);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    /// <summary>Home city selection preserves all twelve saved clocks and cannot add a thirteenth.</summary>
    [Fact]
    public async Task Welcome_PreservesExistingCitiesAndWindowPlacement()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "welcome-data", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new LocalStore(directory);
            var placement = new WindowState(20, 40, 600, 420, "display");
            var clocks = new WorldClockService(CatalogPath());
            var candidates = clocks.GetCatalog().Cities.Take(13).Select(city => city.Id).ToArray();
            Assert.Equal(13, candidates.Length);
            var existingCities = candidates.Take(12).ToArray();
            store.SaveSettings(store.LoadSettings() with
            {
                WorldClockCityIds = existingCities,
                WindowStates = new Dictionary<string, WindowState> { [WindowStateKeys.WorldClocks] = placement }
            });
            await using var application = new HoldMyTimezoneApplication(store, worldClockService: clocks);

            var full = await application.PatchSettingsAsync(Home(candidates[^1]), CancellationToken.None);
            Assert.False(full.Succeeded);
            Assert.Equal("WorldClocksMaximumReached", full.MessageKey);
            Assert.Equal(existingCities, store.LoadSettings().WorldClockCityIds);
            Assert.False(store.LoadSettings().WelcomeCompleted);

            var home = existingCities[1];
            Assert.True((await application.PatchSettingsAsync(Home(home), CancellationToken.None)).Succeeded);
            Assert.Equal(new[] { home }.Concat(existingCities.Where(cityId => cityId != home)), store.LoadSettings().WorldClockCityIds);
            Assert.Equal(placement, store.LoadSettings().WindowStates![WindowStateKeys.WorldClocks]);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    /// <summary>Suggestions use the actual offline catalog and return no location when Windows has no matching zone.</summary>
    [Fact]
    public void Suggestion_UsesWindowsTimeZoneWithoutAssumingAnExactLocation()
    {
        using var clocks = new WorldClockService(CatalogPath());
        var catalog = clocks.GetCatalog();
        var zone = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        var id = HomeCitySuggestion.Resolve(catalog.Cities, zone);

        Assert.NotNull(id);

        var city = Assert.Single(catalog.Cities, city => city.Id == id);

        Assert.Equal(zone.BaseUtcOffset, TimeZoneInfo.FindSystemTimeZoneById(city.TimeZoneId).BaseUtcOffset);

        var unknown = TimeZoneInfo.CreateCustomTimeZone("NoCatalogZone", TimeSpan.FromHours(3), "Unknown", "Unknown");

        Assert.Null(HomeCitySuggestion.Resolve(catalog.Cities, unknown));
    }

    /// <summary>Creates a settings patch containing only the selected home city identifier.</summary>
    private static SettingsPatch Home(string id) => new(new Dictionary<string, string?> { ["home.city_id"] = id });
    /// <summary>Locates the checked-in world-clock catalog from the test output directory.</summary>
    private static string CatalogPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "HoldMyTimezone.slnx")))
        {
            directory = directory.Parent;
        }

        return Path.Combine(directory?.FullName ?? throw new DirectoryNotFoundException(), "HoldMyTimezone/Assets/WorldClocks/world-clocks.sqlite3");
    }

    #endregion
}
