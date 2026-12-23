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


using System;
using System.Collections.Generic;
using HoldMyTimezone.Application;
using HoldMyTimezone.Presentation;
using Xunit;

namespace HoldMyTimezone.Presentation.Tests;

/// <summary>Checks workspace restoration order and exclusion of transient surfaces.</summary>
public sealed class WorkspaceWindowStateTests
{
    #region Implementation

    /// <summary>Verifies that the first launch does not invent auxiliary windows without a saved session.</summary>
    [Fact]
    public void MissingSession_DoesNotOpenAuxiliaryWindows()
    {
        Assert.Empty(WorkspaceWindowState.GetWindowsToRestore(null));
    }

    /// <summary>Verifies that temporary owner hiding cannot silently close saved auxiliary work surfaces.</summary>
    [Theory]
    [InlineData(WindowStateKeys.Main, false, false)]
    [InlineData(WindowStateKeys.Main, true, true)]
    [InlineData(WindowStateKeys.About, false, true)]
    [InlineData(WindowStateKeys.WorldMap, false, true)]
    [InlineData(WindowStateKeys.LunarPhase, true, true)]
    [InlineData(WindowStateKeys.LocalSky, false, true)]
    [InlineData(WindowStateKeys.AstronomyAgenda, false, true)]
    [InlineData(WindowStateKeys.CelestialMap, false, true)]
    public void LiveWindowState_DistinguishesMainTrayHidingFromAnOpenAuxiliary(string key, bool isVisible, bool expected)
    {
        Assert.Equal(expected, WorkspaceWindowState.IsOpenWhileAlive(key, isVisible));
    }

    /// <summary>Verifies that explicitly closed work surfaces remain closed and open surfaces restore deterministically.</summary>
    [Fact]
    public void Restore_PreservesOpenAndClosedWorkSurfaces()
    {
        var openStates = new Dictionary<string, bool>
        {
            [WindowStateKeys.LunarPhase] = true,
            [WindowStateKeys.Main] = false,
            [WindowStateKeys.WorldClocks] = false,
            [WindowStateKeys.WorldMap] = true,
            ["search"] = false
        };

        Assert.Equal(
            new[] { WindowStateKeys.WorldMap, WindowStateKeys.LunarPhase },
            WorkspaceWindowState.GetWindowsToRestore(openStates));
    }

    /// <summary>New celestial windows restore independently of the clocks and original day/night map.</summary>
    [Fact]
    public void Restore_CelestialSurfacesDoNotOpenTheOriginalMapOrClocks()
    {
        var states = new Dictionary<string, bool>
        {
            [WindowStateKeys.CelestialMap] = true,
            [WindowStateKeys.LocalSky] = true,
            [WindowStateKeys.AstronomyAgenda] = true,
            [WindowStateKeys.WorldMap] = false,
            [WindowStateKeys.WorldClocks] = false
        };

        Assert.Equal(new[] { WindowStateKeys.LocalSky, WindowStateKeys.AstronomyAgenda, WindowStateKeys.CelestialMap },
            WorkspaceWindowState.GetWindowsToRestore(states));
        Assert.True(WindowStateService.GetMinimumSize(WindowStateKeys.LocalSky).Width > 0);
    }

    /// <summary>Verifies that retained child windows restore only after the owner needed to display them.</summary>
    [Fact]
    public void Restore_OpenChildrenAddTheirOwnersInOrder()
    {
        var openStates = new Dictionary<string, bool>
        {
            ["screenshots"] = false,
            [WindowStateKeys.Licenses] = true,
            [WindowStateKeys.About] = false
        };

        Assert.Equal(
            new[] { WindowStateKeys.About, WindowStateKeys.Licenses },
            WorkspaceWindowState.GetWindowsToRestore(openStates));
    }

    /// <summary>Verifies that a closed child does not reopen its previously closed owner.</summary>
    [Fact]
    public void Restore_ClosedChildrenDoNotCreateOwnerWindows()
    {
        var openStates = new Dictionary<string, bool>
        {
            [WindowStateKeys.Licenses] = false
        };

        Assert.Empty(WorkspaceWindowState.GetWindowsToRestore(openStates));
    }

    /// <summary>Verifies that startup cannot replay an operation or configuration dialog from a saved visibility flag.</summary>
    [Theory]
    [InlineData("QuickSetup")]
    [InlineData(WindowStateKeys.Dialog)]
    [InlineData("ActivityCalendar")]
    [InlineData("search-indexing")]
    [InlineData(WindowStateKeys.WorldClockCityPicker)]
    [InlineData("AiScreenshotReprocessing")]
    [InlineData("AiConnectionTest")]
    public void Restore_LeavesTransientSurfacesClosed(string windowKey)
    {
        Assert.False(WorkspaceWindowState.IsRestorable(windowKey));
        Assert.Empty(WorkspaceWindowState.GetWindowsToRestore(new Dictionary<string, bool> { [windowKey] = true }));
    }

    /// <summary>Old session entries cannot prevent the retained widget workspace from opening.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Restore_IgnoresUnknownWindowIdentities(bool isOpen)
    {
        Assert.False(WorkspaceWindowState.IsRestorable("unknown-window"));
        Assert.Empty(WorkspaceWindowState.GetWindowsToRestore(
            new Dictionary<string, bool> { ["unknown-window"] = isOpen }));
    }

    #endregion
}
