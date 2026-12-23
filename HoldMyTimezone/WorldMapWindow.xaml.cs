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


using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using HoldMyTimezone.Application;
using HoldMyTimezone.Services;

namespace HoldMyTimezone;

/// <summary>Renders the shared astronomical projection in an independent Acrylic window.</summary>
internal sealed partial class WorldMapWindow : Window
{
    #region Fields

    private readonly AstronomyWindowController _controller;
    private LocalizationService _strings = new("system");

    #endregion

    #region Initialization

    /// <summary>Creates the independently restorable map over the shared application facade.</summary>
    internal WorldMapWindow(IHoldMyTimezoneApplication application, MicaDialogService dialogs, AppSettings settings)
    {
        InitializeComponent();
        WorldMapControl.Initialize(application);
        _controller = new AstronomyWindowController(
            this, RootGrid, TitleBarDragRegion, TitleBarLeftInsetColumn, TitleBarRightInsetColumn,
            LoadingIndicator, WorldMapNotificationBanner, application, dialogs,
            WindowStateKeys.WorldMap, 1120, 608, RenderSnapshot, interactiveElements: () => [WindowMenuButton]);
        ApplySettings(settings);
    }

    #endregion

    #region Implementation

    /// <summary>Applies the current theme and language without changing the selected reference instant.</summary>
    internal void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _strings = new LocalizationService(settings.UiLanguage);
        Title = _strings.Translate("WorldClock.Map.Title");
        TitleBarText.Text = Title.ToUpper(_strings.Culture);
        UiLocalization.SetAccessibleLabel(WindowMenuButton, _strings.Translate("Window.Menu"));
        WorldMapControl.ApplyLanguage(_strings);
        _controller.ApplySettings(settings);
    }

    /// <summary>Shows the same menu from the caption and the content area.</summary>
    internal void SetWindowMenu(MenuFlyout menu) => WindowMenuButton.Flyout = menu;

    /// <summary>Mirrors the clock reference instant, including its live or explicitly selected time mode.</summary>
    internal void ApplySnapshot(WorldClockSnapshot snapshot, bool isLive) => _controller.ApplySnapshot(snapshot, isLive);

    /// <summary>Closes the map after the composition root has persisted the open application session.</summary>
    internal void CloseForShutdown() => _controller.CloseForShutdown();

    /// <summary>Releases a failed opening without overwriting the last valid window placement.</summary>
    internal void CloseAfterFailedOpening() => _controller.CloseAfterFailedOpening();

    /// <summary>Adapts content layout and caption hit testing to the new viewport size.</summary>
    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Keep native caption space available even when only the compact logo fits beside it.
        var compact = e.NewSize.Width < 320d;
        TitleBarLogo.Margin = compact ? new Thickness(8, 0, 8, 0) : new Thickness(16, 0, 10, 0);
        TitleBarLogo.Visibility = e.NewSize.Width < 240d ? Visibility.Collapsed : Visibility.Visible;
        TitleBarText.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        ReferenceInstantText.Visibility = e.NewSize.Width < 640d ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Updates the window's passive presentation from an application-provided snapshot.</summary>
    private void RenderSnapshot(WorldClockSnapshot snapshot)
    {
        WorldMapControl.Apply(snapshot.Map, _strings);
        WorldMapControl.Visibility = Visibility.Visible;
        ReferenceInstantText.Text = $"{snapshot.InstantUtc.ToString("g", _strings.Culture)} UTC";
        var label = $"{_strings.Translate("WorldClock.ReferenceInstant")}: {ReferenceInstantText.Text}";
        AutomationProperties.SetName(ReferenceInstantText, label);
        ToolTipService.SetToolTip(ReferenceInstantText, label);
    }

    #endregion
}
