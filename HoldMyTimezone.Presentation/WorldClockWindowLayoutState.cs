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

namespace HoldMyTimezone.Presentation;

/// <summary>Describes the width projection for an equal-column world-clock surface.</summary>
public sealed record WorldClockColumnsLayout(double MinimumWidth, double Width);

/// <summary>Describes the reference editor's size and offsets relative to the clock window.</summary>
public sealed record WorldClockReferenceEditorBounds(double Width, double Height, double X, double Y);

/// <summary>Describes the preferred and minimum logical bounds for a responsive world-clock surface.</summary>
public sealed record WorldClockWindowSizing(
    int PreferredLogicalWidth,
    int PreferredLogicalHeight,
    int MinimumLogicalWidth,
    int MinimumLogicalHeight);

/// <summary>Describes a sizing change and whether saved user bounds must be retained.</summary>
public sealed record WorldClockWindowResizeRequest(WorldClockWindowSizing Sizing, bool ResizeToPreferred);

/// <summary>Identifies the details that fit the measured city content in the current viewport.</summary>
public enum WorldClockDetailLevel
{
    /// <summary>Includes the solar arc and lunar information.</summary>
    Expanded,
    /// <summary>Includes time, weather and daylight duration.</summary>
    Summary,
    /// <summary>Prioritizes time, weather, date relation and UTC offset.</summary>
    Essential
}

/// <summary>Projects timer and viewport layout for the world-clock window.</summary>
public sealed class WorldClockWindowLayoutState
{
    #region Fields

    /// <summary>Gets the packaged skyline width used to retain native scene detail when decoding layers.</summary>
    public const int ScenePixelWidth = 1280;
    private const double ScenePixelHeight = 720d;
    private static readonly TimeSpan MinuteBoundaryMargin = TimeSpan.FromMilliseconds(100);
    private WorldClockWindowSizing? _appliedWindowSizing;
    private bool _preserveRestoredSize;

    #endregion

    #region Implementation

    /// <summary>Returns the remaining delay until the displayed snapshot's next UTC minute, refreshing immediately when overdue.</summary>
    /// <param name="instant">Reference instant of the currently displayed live snapshot.</param>
    /// <param name="now">Current UTC time at scheduling, including time elapsed since the snapshot was received.</param>
    public static TimeSpan DelayUntilNextMinute(DateTimeOffset instant, DateTimeOffset now)
    {
        var ticksIntoMinute = instant.UtcDateTime.Ticks % TimeSpan.TicksPerMinute;
        var ticksUntilNextMinute = TimeSpan.TicksPerMinute - ticksIntoMinute;
        var delayFromSnapshot = TimeSpan.FromTicks(ticksUntilNextMinute) + MinuteBoundaryMargin;
        var elapsedSinceSnapshot = now - instant;
        var remaining = delayFromSnapshot - elapsedSinceSnapshot;

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1);
    }

    /// <summary>Calculates an equal-column width that scrolls instead of compressing narrow content.</summary>
    public static WorldClockColumnsLayout CalculateColumnsLayout(
        int clockCount,
        double viewportWidth,
        double minimumColumnWidth = 320d)
    {
        if (clockCount is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(clockCount), clockCount, "World clocks support one through twelve columns.");
        }

        if (!double.IsFinite(viewportWidth) || viewportWidth < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportWidth), viewportWidth, "Viewport width must be finite and non-negative.");
        }

        if (!double.IsFinite(minimumColumnWidth) || minimumColumnWidth < 320d)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumColumnWidth));
        }

        var minimumWidth = minimumColumnWidth * clockCount;
        // Fill the viewport even for one or two cities; scroll only below the readable column width.
        var contentWidth = Math.Max(minimumWidth, viewportWidth);

        return new WorldClockColumnsLayout(minimumWidth, contentWidth);
    }

    /// <summary>Caps vertical scene growth at native resolution, allowing only the enlargement needed to cover the column width.</summary>
    public static double CalculateSceneHeight(double columnWidth, double columnHeight, double rasterizationScale)
    {
        if (!double.IsFinite(columnWidth) || columnWidth < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(columnWidth));
        }

        if (!double.IsFinite(columnHeight) || columnHeight < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(columnHeight));
        }

        if (!double.IsFinite(rasterizationScale) || rasterizationScale <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(rasterizationScale));
        }

        // Taller windows add empty space above the scene. Very wide columns still fill edge to edge.
        var nativeLogicalHeight = ScenePixelHeight / rasterizationScale;
        var heightToCoverWidth = columnWidth * (ScenePixelHeight / ScenePixelWidth);
        var maximumHeight = Math.Max(nativeLogicalHeight, heightToCoverWidth);

        return Math.Min(columnHeight, maximumHeight);
    }

    /// <summary>Calculates content-led bounds so a small city set stays compact without restricting manual resize.</summary>
    public static WorldClockWindowSizing CalculateWindowSizing(int clockCount)
    {
        if (clockCount is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(clockCount), clockCount, "World clocks support one through twelve columns.");
        }

        var preferredWidth = clockCount switch
        {
            1 => 480,
            2 => 780,
            _ => 1120
        };
        var minimum = WindowStateService.GetMinimumSize(WindowStateKeys.WorldClocks);

        return new(preferredWidth, 680,
            minimum.Width, minimum.Height);
    }

    /// <summary>Centers the editor over the clock window, even when the clock is shorter than the form.</summary>
    public static WorldClockReferenceEditorBounds CalculateReferenceEditorBounds(double rootWidth, double rootHeight)
    {
        const double horizontalMargin = 24d;
        if (!double.IsFinite(rootWidth) || rootWidth <= horizontalMargin)
        {
            throw new ArgumentOutOfRangeException(nameof(rootWidth));
        }

        if (!double.IsFinite(rootHeight) || rootHeight <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(rootHeight));
        }

        var width = Math.Min(460d, rootWidth - horizontalMargin);
        const double height = 344d;

        return new(width, height, (rootWidth - width) / 2d, (rootHeight - height) / 2d);
    }

    /// <summary>Preserves successfully restored manual bounds on the first populated snapshot.</summary>
    public void SetPlacementRestored(bool restored) => _preserveRestoredSize = restored;

    /// <summary>Returns a pending sizing change when the clock count changes.</summary>
    public WorldClockWindowResizeRequest? GetWindowResizeRequest(int clockCount)
    {
        var sizing = CalculateWindowSizing(clockCount);

        return sizing == _appliedWindowSizing
            ? null
            : new(sizing, ResizeToPreferred: !_preserveRestoredSize);
    }

    /// <summary>Records sizing only after the view has successfully applied or retained the bounds.</summary>
    public void AcceptWindowResizeRequest(WorldClockWindowResizeRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _appliedWindowSizing = request.Sizing;
        _preserveRestoredSize = false;
    }

    /// <summary>Starts a new content sizing cycle after the final city has been removed.</summary>
    public void ResetWindowSizing()
    {
        _appliedWindowSizing = null;
        _preserveRestoredSize = false;
    }

    /// <summary>Discloses detail only when its measured height fits; the explicit compact choice never reveals the arc.</summary>
    public static WorldClockDetailLevel CalculateDetailLevel(
        double viewportHeight,
        double expandedContentHeight,
        double summaryContentHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(viewportHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(expandedContentHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(summaryContentHeight);
        if (!double.IsFinite(viewportHeight) || !double.IsFinite(expandedContentHeight) || !double.IsFinite(summaryContentHeight))
        {
            throw new ArgumentException("Viewport and measured content heights must be finite.");
        }

        if (viewportHeight >= expandedContentHeight)
        {
            return WorldClockDetailLevel.Expanded;
        }

        if (viewportHeight >= summaryContentHeight)
        {
            return WorldClockDetailLevel.Summary;
        }

        return WorldClockDetailLevel.Essential;
    }

    #endregion
}
