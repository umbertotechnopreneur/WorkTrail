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
using HoldMyTimezone.Application;
using Xunit;

namespace HoldMyTimezone.Presentation.Tests;

/// <summary>Checks responsive sizing against measured content and restored user bounds.</summary>
public sealed class WorldClockResponsiveLayoutTests
{
    #region Implementation

    /// <summary>Growing taller stops magnifying the scene at each display scale, while wide columns still fill their width.</summary>
    [Theory]
    [InlineData(640d, 1d, 720d)]
    [InlineData(640d, 1.5d, 480d)]
    [InlineData(640d, 2d, 360d)]
    [InlineData(1600d, 1d, 900d)]
    [InlineData(960d, 2d, 540d)]
    public void Scene_StopsGrowingAtItsResolutionLimitAndRecoversAfterShrinking(double width, double scale, double limit)
    {
        Assert.Equal(limit - 1d, WorldClockWindowLayoutState.CalculateSceneHeight(width, limit - 1d, scale));
        Assert.Equal(limit, WorldClockWindowLayoutState.CalculateSceneHeight(width, limit, scale));
        Assert.Equal(limit, WorldClockWindowLayoutState.CalculateSceneHeight(width, limit + 1d, scale));
        Assert.Equal(limit, WorldClockWindowLayoutState.CalculateSceneHeight(width, 3000d, scale));
        Assert.Equal(120d, WorldClockWindowLayoutState.CalculateSceneHeight(width, 120d, scale));
    }

    /// <summary>Centers the reference editor while preserving room for the form above a short clock window.</summary>
    [Theory]
    [InlineData(480d, 240d)]
    [InlineData(640d, 320d)]
    [InlineData(1250d, 850d)]
    [InlineData(320d, 480d)]
    public void ReferenceEditor_IsCenteredAndKeepsItsHeight(double width, double height)
    {
        var bounds = WorldClockWindowLayoutState.CalculateReferenceEditorBounds(width, height);

        Assert.InRange(bounds.Width, 1d, 460d);
        Assert.True(bounds.Width + 24d <= width);
        Assert.Equal(344d, bounds.Height);
        Assert.Equal(width / 2d, bounds.X + bounds.Width / 2d);
        Assert.Equal(height / 2d, bounds.Y + bounds.Height / 2d);
    }

    /// <summary>Recalculates reference-editor bounds when the window shrinks and grows again.</summary>
    [Fact]
    public void ReferenceEditor_RecalculatesAfterShrinkingAndGrowingTheWindow()
    {
        var large = WorldClockWindowLayoutState.CalculateReferenceEditorBounds(1280d, 900d);
        var small = WorldClockWindowLayoutState.CalculateReferenceEditorBounds(480d, 240d);

        Assert.True(small.Width < large.Width);
        Assert.Equal(small.Height, large.Height);
        Assert.True(small.Y < 0d);
        Assert.Equal(large, WorldClockWindowLayoutState.CalculateReferenceEditorBounds(1280d, 900d));
    }

    /// <summary>Rejects invalid owner dimensions before calculating popup offsets.</summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1d)]
    [InlineData(0d)]
    public void ReferenceEditor_RejectsUnusableRootBounds(double value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldClockWindowLayoutState.CalculateReferenceEditorBounds(value, 480d));
        Assert.Throws<ArgumentOutOfRangeException>(() => WorldClockWindowLayoutState.CalculateReferenceEditorBounds(480d, value));
    }

    /// <summary>Matches preferred sizing to city count while retaining the shared restore minimum.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void PreferredSize_HasNoUnusedWidthAndSharesTheRestoreMinimum(int count)
    {
        var sizing = WorldClockWindowLayoutState.CalculateWindowSizing(count);
        var columns = WorldClockWindowLayoutState.CalculateColumnsLayout(count, sizing.PreferredLogicalWidth);
        var minimum = WindowStateService.GetMinimumSize(WindowStateKeys.WorldClocks);

        Assert.Equal(sizing.PreferredLogicalWidth, columns.Width);
        Assert.Equal(minimum.Width, sizing.MinimumLogicalWidth);
        Assert.Equal(minimum.Height, sizing.MinimumLogicalHeight);
    }

    /// <summary>Keeps equal readable columns when scaled time text requires horizontal scrolling.</summary>
    [Fact]
    public void ScaledTimeText_ExpandsColumnsEquallyAndScrollsInsteadOfClipping()
    {
        var columns = WorldClockWindowLayoutState.CalculateColumnsLayout(2, 640d, minimumColumnWidth: 410d);

        Assert.Equal(820d, columns.Width);
        Assert.Equal(820d, columns.MinimumWidth);
    }

    /// <summary>Selects detail from measured content height and available viewport space.</summary>
    [Theory]
    [InlineData(610d, 610d, 290d, WorldClockDetailLevel.Expanded)]
    [InlineData(609d, 610d, 290d, WorldClockDetailLevel.Summary)]
    [InlineData(290d, 610d, 290d, WorldClockDetailLevel.Summary)]
    [InlineData(289d, 610d, 290d, WorldClockDetailLevel.Essential)]
    [InlineData(610d, 850d, 410d, WorldClockDetailLevel.Summary)]
    [InlineData(1000d, 610d, 290d, WorldClockDetailLevel.Expanded)]
    [InlineData(240d, 610d, 290d, WorldClockDetailLevel.Essential)]
    public void Disclosure_UsesMeasuredContentAndAvailableHeight(
        double viewport, double expandedHeight, double summaryHeight,
        WorldClockDetailLevel expected)
    {
        Assert.Equal(expected, WorldClockWindowLayoutState.CalculateDetailLevel(viewport, expandedHeight, summaryHeight));
    }

    /// <summary>Rejects non-finite or negative layout measurements.</summary>
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1d)]
    public void Measurement_RejectsInvalidDimensions(double value)
    {
        Assert.ThrowsAny<ArgumentException>(() => WorldClockWindowLayoutState.CalculateColumnsLayout(1, value));
        Assert.ThrowsAny<ArgumentException>(() => WorldClockWindowLayoutState.CalculateDetailLevel(value, 600, 300));
    }

    /// <summary>Preserves restored user bounds through the first snapshot and later refreshes.</summary>
    [Fact]
    public void RestoredBounds_AreRetainedOnFirstSnapshotAndSubsequentRefreshes()
    {
        var state = new WorldClockWindowLayoutState();
        state.SetPlacementRestored(true);
        var initial = Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(2));

        Assert.False(initial.ResizeToPreferred);

        state.AcceptWindowResizeRequest(initial);

        Assert.Null(state.GetWindowResizeRequest(2));

        Assert.True(Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(3)).ResizeToPreferred);
    }

    /// <summary>Keeps a city-count resize pending until the window accepts it.</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    public void CityCountChange_RemainsPendingUntilResizeIsAccepted(int before, int after)
    {
        var state = new WorldClockWindowLayoutState();
        state.AcceptWindowResizeRequest(Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(before)));
        var pending = Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(after));

        Assert.True(pending.ResizeToPreferred);
        Assert.Equal(WorldClockWindowLayoutState.CalculateWindowSizing(after), pending.Sizing);
        // A failed resize is not acknowledged and remains retryable.
        Assert.Equal(pending, state.GetWindowResizeRequest(after));

        state.AcceptWindowResizeRequest(pending);

        Assert.Null(state.GetWindowResizeRequest(after));
    }

    /// <summary>Starts a fresh sizing cycle after the last city is removed.</summary>
    [Fact]
    public void EmptyCitySet_ResetsTheSizingCycle()
    {
        var state = new WorldClockWindowLayoutState();
        state.AcceptWindowResizeRequest(Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(1)));
        state.ResetWindowSizing();

        Assert.True(Assert.IsType<WorldClockWindowResizeRequest>(state.GetWindowResizeRequest(1)).ResizeToPreferred);
    }

    #endregion
}
