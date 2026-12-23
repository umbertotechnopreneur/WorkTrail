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
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;

namespace HoldMyTimezone.Presentation.Tests;

/// <summary>Protects world-clock XAML structure and its application-service boundaries.</summary>
public sealed class WorldClockWindowSurfaceContractTests
{
    #region Implementation

    /// <summary>Centers the popup over its owner while keeping actions outside the scrolling fields.</summary>
    [Fact]
    public void ReferenceEditor_CentersOverItsOwnerAndScrollsFieldsWithoutHidingActions()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var popup = window.Descendants().Single(element => HasName(element, "ReferenceInstantPopup"));
        var content = window.Descendants().Single(element => HasName(element, "ReferenceInstantPopupContent"));
        var fields = window.Descendants().Single(element => HasName(element, "ReferenceInstantFieldsScroller"));
        var actions = window.Descendants().Single(element => HasName(element, "ReferenceInstantActions"));

        Assert.Equal("Popup", popup.Name.LocalName);
        Assert.Equal("False", popup.Attribute("ShouldConstrainToRootBounds")?.Value);
        Assert.Equal("True", popup.Attribute("IsLightDismissEnabled")?.Value);
        Assert.Same(popup, content.Parent);
        Assert.Null(content.Attribute("Width"));
        Assert.Equal("Auto", fields.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Equal("Disabled", fields.Attribute("HorizontalScrollMode")?.Value);
        Assert.Same(content, actions.Parent);
        Assert.Equal("1", actions.Attribute("Grid.Row")?.Value);
        Assert.Contains(actions.Descendants(), element => HasName(element, "NowButton"));
        Assert.Contains(actions.Descendants(), element => HasName(element, "ApplyReferenceButton"));
        Assert.DoesNotContain(fields.Descendants(), element => HasName(element, "NowButton") || HasName(element, "ApplyReferenceButton"));
        Assert.Contains("ReferenceInstantPopup.HorizontalOffset = bounds.X;", source, StringComparison.Ordinal);
        Assert.Contains("ReferenceInstantPopup.VerticalOffset = bounds.Y;", source, StringComparison.Ordinal);
        Assert.Contains("UiLocalization.Apply(ReferenceInstantPopupContent, _strings);", source, StringComparison.Ordinal);
        Assert.Contains("TextWrapping=\"Wrap\"", actions.ToString(), StringComparison.Ordinal);

        var date = window.Descendants().Single(element => HasName(element, "ReferenceDatePicker"));
        var time = window.Descendants().Single(element => HasName(element, "ReferenceTimePicker"));

        Assert.Same(date.Parent, time.Parent);
        Assert.Null(time.Attribute("Grid.Row"));
        Assert.Equal("1", time.Attribute("Grid.Column")?.Value);
        Assert.Equal(2, date.Parent!.Elements().Single(element => element.Name.LocalName == "Grid.ColumnDefinitions").Elements().Count());
    }

    /// <summary>Keeps scene layers bottom-aligned, scale-limited, and contained within their city columns.</summary>
    [Fact]
    public void SceneLayers_StayBottomAnchoredWithinTheScaleLimitAndCannotBleedIntoAdjacentClocks()
    {
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var root = column.Descendants().Single(element => HasName(element, "ColumnRoot"));
        var scene = column.Descendants().Single(element => HasName(element, "SceneGrid"));
        var skyline = column.Descendants().Single(element => HasName(element, "SkylineImage"));

        Assert.Equal("ColumnRoot_SizeChanged", root.Attribute("SizeChanged")?.Value);
        Assert.Equal("Canvas", scene.Parent!.Name.LocalName);
        Assert.Equal("0", scene.Attribute("Width")?.Value);
        Assert.Equal("0", scene.Attribute("Height")?.Value);
        Assert.Equal("Bottom", skyline.Attribute("VerticalAlignment")?.Value);
        Assert.Contains("WorldClockWindowLayoutState.CalculateSceneHeight(", source, StringComparison.Ordinal);
        Assert.Contains("width, ColumnRoot.ActualHeight, XamlRoot.RasterizationScale)", source, StringComparison.Ordinal);
        Assert.Contains("SceneGrid.Width = width;", source, StringComparison.Ordinal);
        Assert.Contains("SceneGrid.Height = height;", source, StringComparison.Ordinal);
        Assert.Contains("Canvas.SetTop(SceneGrid, ColumnRoot.ActualHeight - height);", source, StringComparison.Ordinal);
        Assert.Contains("SceneGrid.Clip = new RectangleGeometry", source, StringComparison.Ordinal);
        Assert.Contains("new Rect(0d, 0d, width, height)", source, StringComparison.Ordinal);
        Assert.Contains("VerticalAlignment = VerticalAlignment.Bottom", source, StringComparison.Ordinal);
        Assert.Contains("DecodePixelWidth = WorldClockWindowLayoutState.ScenePixelWidth", source, StringComparison.Ordinal);
    }

    /// <summary>Verifies the acrylic window, integrated header, separate settings window, and theme-aware clock compositing contract.</summary>
    [Fact]
    public void Window_UsesDesktopAcrylicIntegratedHeaderDetachedOptionsAndThemeAwareCompositing()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var options = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml"));
        var titleBarStyles = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "TitleBarOverflowButtonStyles.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var titleBarSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "CustomTitleBarController.cs"));
        var columnSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var optionsSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml.cs"));
        var optionsWindowSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockOptionsWindow.cs"));
        var appSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "App.xaml.cs"));
        var sessionSource = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "WorldClockSession.cs"));
        var root = window.Descendants().Single(element => HasName(element, "RootGrid"));
        var scroller = window.Descendants().Single(element => HasName(element, "ClockColumnsScroller"));
        var columns = window.Descendants().Single(element => HasName(element, "ClockColumnsHost"));
        var clocksSurface = window.Descendants().Single(element => HasName(element, "ClocksSurface"));
        var header = window.Descendants().Single(element => HasName(element, "HeaderDragRegion"));
        var titleBarLogo = window.Descendants().Single(element => HasName(element, "TitleBarLogo"));
        var titleBarIdentityHost = window.Descendants().Single(element => HasName(element, "TitleBarIdentityHost"));
        var titleBarOptionsHost = window.Descendants().Single(element => HasName(element, "TitleBarOptionsHost"));
        var titleBarSystemButtonGap = window.Descendants().Single(element => HasName(element, "TitleBarSystemButtonGapColumn"));
        var skyline = column.Descendants().Single(element => HasName(element, "SkylineImage"));
        var cityName = column.Descendants().Single(element => HasName(element, "CityNameText"));
        var dateRelation = column.Descendants().Single(element => HasName(element, "DateRelationText"));
        var referenceInstant = window.Descendants().Single(element => HasName(element, "ReferenceInstantButton"));
        var optionsButton = window.Descendants().Single(element => HasName(element, "OptionsButton"));
        var weatherProviderLink = options.Descendants().Single(element => HasName(element, "WeatherProviderLinkButton"));
        var scene = column.Descendants().Single(element => HasName(element, "SceneGrid"));
        var sceneChildren = scene.Elements().ToArray();
        var windowThemeDictionaries = window.Descendants()
            .Where(element => element.Name.LocalName == "ResourceDictionary" && element.Attributes().Any(attribute => attribute.Name.LocalName == "Key"))
            .ToArray();
        var columnThemeDictionaries = column.Descendants()
            .Where(element => element.Name.LocalName == "ResourceDictionary" && element.Attributes().Any(attribute => attribute.Name.LocalName == "Key"))
            .ToArray();

        Assert.Contains("SystemBackdrop = new GlassBackdrop();", source, StringComparison.Ordinal);
        Assert.DoesNotContain(window.Descendants(), element => element.Name.LocalName == "MicaBackdrop");
        Assert.DoesNotContain("MicaBackdrop", source, StringComparison.Ordinal);
        Assert.Equal("Transparent", root.Attribute("Background")?.Value);
        Assert.Equal("{ThemeResource HoldMyTimezoneTitleBarOverlayBrush}", header.Attribute("Background")?.Value);
        Assert.Equal("48", root.Elements().Single(element => element.Name.LocalName == "Grid.RowDefinitions").Elements().First().Attribute("Height")?.Value);
        Assert.Equal(["Auto", "*", "Auto"], header.Elements().Single(element => element.Name.LocalName == "Grid.ColumnDefinitions").Elements().Select(element => element.Attribute("Width")?.Value ?? string.Empty).ToArray());
        Assert.Equal("0", titleBarIdentityHost.Attribute("Grid.Column")?.Value);
        Assert.Equal("2", titleBarOptionsHost.Attribute("Grid.Column")?.Value);
        Assert.Equal("12", titleBarSystemButtonGap.Attribute("Width")?.Value);
        Assert.Equal("{StaticResource HoldMyTimezoneTitleBarLogoStyle}", titleBarLogo.Attribute("Style")?.Value);

        var titleBarLogoStyle = titleBarStyles.Descendants().Single(element => KeyValueOrNull(element) == "HoldMyTimezoneTitleBarLogoStyle");

        Assert.Contains(titleBarLogoStyle.Descendants(), element => element.Attribute("Property")?.Value == "Width" && element.Attribute("Value")?.Value == "22");
        Assert.Contains(titleBarLogoStyle.Descendants(), element => element.Attribute("Property")?.Value == "Height" && element.Attribute("Value")?.Value == "22");
        Assert.Contains(titleBarLogoStyle.Descendants(), element => element.Attribute("Property")?.Value == "Source" && element.Attribute("Value")?.Value == "ms-appx:///Assets/HoldMyTimezoneSquare44Logo.png");

        var columnRows = cityName.Parent?.Elements().Single(element => element.Name.LocalName == "Grid.RowDefinitions").Elements().ToArray() ?? [];

        Assert.Equal("Auto", columnRows[0].Attribute("Height")?.Value);
        Assert.Equal("Auto", columnRows[3].Attribute("Height")?.Value);
        Assert.True(HasName(dateRelation.Parent!, "TimeInfo"));
        Assert.Equal("0", dateRelation.Attribute("Margin")?.Value);
        Assert.Equal(["Dark", "HighContrast", "Light"], windowThemeDictionaries.Select(KeyValue).OrderBy(value => value).ToArray());
        Assert.Equal(["Dark", "HighContrast", "Light"], columnThemeDictionaries.Select(KeyValue).OrderBy(value => value).ToArray());
        Assert.All(windowThemeDictionaries, dictionary =>
        {
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockWindowTintBrush");
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockReferenceFieldBrush");
        });
        Assert.All(columnThemeDictionaries, dictionary =>
        {
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockBackdropOpacity");
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockSkylineOpacity");
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockForegroundOpacity");
            Assert.Contains(dictionary.Descendants(), element => KeyValueOrNull(element) == "WorldClockSceneFadeBrush");
        });
        Assert.Equal("ScrollViewer", scroller.Name.LocalName);
        Assert.Equal("Enabled", scroller.Attribute("HorizontalScrollMode")?.Value);
        Assert.Equal("Auto", scroller.Attribute("HorizontalScrollBarVisibility")?.Value);
        Assert.Equal("Enabled", scroller.Attribute("VerticalScrollMode")?.Value);
        Assert.Equal("ClockColumnsScroller_SizeChanged", scroller.Attribute("SizeChanged")?.Value);
        Assert.Equal("Button", referenceInstant.Name.LocalName);
        Assert.Equal("40", referenceInstant.Attribute("Height")?.Value);
        Assert.Equal("1", referenceInstant.Attribute("Grid.Column")?.Value);
        Assert.Null(referenceInstant.Attribute("Grid.ColumnSpan"));
        Assert.Equal("Stretch", referenceInstant.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("Center", referenceInstant.Attribute("VerticalAlignment")?.Value);
        Assert.Equal("ReferenceInstantButton_Click", referenceInstant.Attribute("Click")?.Value);
        Assert.Contains(window.Descendants(), element => HasName(element, "ReferenceCityComboBox") && element.Name.LocalName == "ComboBox");
        Assert.Contains(window.Descendants(), element => HasName(element, "ReferenceDatePicker") && element.Name.LocalName == "CalendarDatePicker");
        Assert.Contains(window.Descendants(), element => HasName(element, "ReferenceTimePicker") && element.Name.LocalName == "TimePicker");
        Assert.Contains(window.Descendants(), element => HasName(element, "ReferenceInstantPopupTitle") && element.Attribute("Tag")?.Value == "WorldClock.ReferenceInstant.Title");
        Assert.Contains(window.Descendants(), element => HasName(element, "ReferenceTimeZoneText"));
        Assert.Contains(window.Descendants(), element => HasName(element, "NowButton"));
        Assert.Contains(window.Descendants(), element => HasName(element, "ApplyReferenceButton")
            && element.Attribute("Tag")?.Value == "WorldClock.Apply"
            && element.Attribute("Click")?.Value == "ApplyReferenceButton_Click");
        Assert.Contains("ReferenceTimeZoneText.Text", source, StringComparison.Ordinal);
        Assert.Contains("ApplyReferenceButton_Click", source, StringComparison.Ordinal);
        Assert.Equal("Window.Menu", optionsButton.Attribute("Tag")?.Value);
        Assert.Equal("{StaticResource HoldMyTimezoneTitleBarCommandButtonStyle}", optionsButton.Attribute("Style")?.Value);
        Assert.Null(optionsButton.Attribute("Click"));
        Assert.Contains("OptionsButton.Flyout = menu;", source, StringComparison.Ordinal);
        Assert.Contains(optionsButton.Descendants(), element => element.Name.LocalName == "SymbolIcon" && element.Attribute("Symbol")?.Value == "More");
        Assert.Null(clocksSurface.Attribute("Visibility"));
        Assert.DoesNotContain(window.Descendants(), element => HasName(element, "OptionsPanel") || HasName(element, "HeaderBackButton"));
        Assert.Contains("ConfigurationRequested?.Invoke(this)", source, StringComparison.Ordinal);
        Assert.Contains("created.OpenClocksRequested += ShowWorldClockOptions;", appSource, StringComparison.Ordinal);
        var openOptions = appSource[appSource.IndexOf("private async void ShowWorldClockOptions(", StringComparison.Ordinal)..appSource.IndexOf("private async void ShowClockCityPicker(", StringComparison.Ordinal)];
        Assert.Contains("created.ShowCentered(openingWindow)", openOptions, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowWorldClockWindowAsync", openOptions, StringComparison.Ordinal);
        Assert.Contains("_root.Children.Add(_options);", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("DisplayArea.GetFromWindowId(openingWindow.AppWindow.Id, DisplayAreaFallback.Primary)", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("var area = display.WorkArea;", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("area.X + (area.Width - width) / 2", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("area.Y + (area.Height - height) / 2", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("height), display);", optionsWindowSource, StringComparison.Ordinal);
        Assert.DoesNotContain("new MenuFlyout()", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ToggleMenuFlyoutItem", source, StringComparison.Ordinal);
        Assert.Contains("SystemBackdrop = new GlassBackdrop();", source, StringComparison.Ordinal);
        Assert.Contains("_titleBar = new CustomTitleBarController(", source, StringComparison.Ordinal);
        Assert.Contains("() => [ReferenceInstantButton, WorldMapButton, LunarPhaseButton, OptionsButton]", source, StringComparison.Ordinal);
        Assert.DoesNotContain("InputNonClientPointerSource", source, StringComparison.Ordinal);
        Assert.Contains("_window.ExtendsContentIntoTitleBar = true;", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("_window.SetTitleBar(_dragRegion);", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("PreferredHeightOption = TitleBarHeightOption.Tall;", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("titleBar.ButtonHoverForegroundColor = palette.HoverForeground;", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("titleBar.ButtonPressedBackgroundColor = palette.PressedBackground;", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("new AccessibilitySettings().HighContrast", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("NonClientRegionKind.Passthrough", titleBarSource, StringComparison.Ordinal);
        Assert.Contains("presenter.IsAlwaysOnTop = appearance.AlwaysOnTop;", source, StringComparison.Ordinal);
        Assert.Contains("AddCityRequested?.Invoke(this);", source, StringComparison.Ordinal);
        Assert.DoesNotContain(options.Descendants(), element => HasName(element, "WeatherEnabledSwitch")
            || HasName(element, "WorldMapShowInTaskbarSwitch") || HasName(element, "LunarPhaseShowInTaskbarSwitch"));
        Assert.Contains(options.Descendants(), element => HasName(element, "SaveWeatherKeyButton") && element.Name.LocalName == "Button");
        Assert.Contains(options.Descendants(), element => HasName(element, "AlwaysOnTopSwitch") && element.Attribute("Tag")?.Value == "WorldClock.Options.AlwaysOnTop");
        Assert.Contains(options.Descendants(), element => HasName(element, "CitiesHost"));
        Assert.Contains(options.Descendants(), element => HasName(element, "AddClockButton") && element.Attribute("Tag")?.Value == "WorldClock.Add");
        Assert.Equal("WorldClock.Options.Weather.ProviderLink", weatherProviderLink.Attribute("Tag")?.Value);
        Assert.Equal("WeatherProviderLinkButton_Click", weatherProviderLink.Attribute("Click")?.Value);
        Assert.Contains(options.Descendants(), element => element.Name.LocalName == "AdaptiveTrigger" && element.Attribute("MinWindowWidth")?.Value == "760");
        Assert.Contains("PatchSettingsAsync(", optionsSource, StringComparison.Ordinal);
        Assert.DoesNotContain("[\"world_clocks.weather.enabled\"]", optionsSource, StringComparison.Ordinal);
        Assert.Contains("WindowAppearanceSettings.CreatePatch(", optionsSource, StringComparison.Ordinal);
        Assert.Contains("KeySetupRequested?.Invoke", optionsSource, StringComparison.Ordinal);
        Assert.DoesNotContain("PasswordBox", options.ToString(), StringComparison.Ordinal);
        Assert.Contains("public event EventHandler? ProviderLinkRequested;", optionsSource, StringComparison.Ordinal);
        Assert.Contains("ProviderLinkRequested?.Invoke(this, EventArgs.Empty);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("_options.ProviderLinkRequested += OpenProviderLink;", optionsWindowSource, StringComparison.Ordinal);
        Assert.Contains("OpenProductLinkAsync(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Environment.", optionsSource, StringComparison.Ordinal);
        Assert.DoesNotContain("HttpClient", optionsSource, StringComparison.Ordinal);
        Assert.DoesNotContain("File.", optionsSource, StringComparison.Ordinal);
        Assert.Equal("Custom", AttributeValue(columns, "AutomationProperties.LandmarkType"));
        Assert.Equal("{ThemeResource WorldClockSkylineOpacity}", skyline.Attribute("Opacity")?.Value);
        Assert.Equal("UniformToFill", skyline.Attribute("Stretch")?.Value);
        Assert.Contains(column.Descendants(), element => HasName(element, "SolarArcPanel"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SolarDaylightPath"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SolarElapsedPath"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SolarCurrentTimeText"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SolarDaylightDurationText"));
        Assert.Contains(column.Descendants(), element => HasName(element, "WeatherAdornmentHost"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SunriseLabelText"));
        Assert.Contains(column.Descendants(), element => HasName(element, "SunsetLabelText"));
        Assert.True(IndexOfName(sceneChildren, "BackdropLayerHost") < IndexOfName(sceneChildren, "SkylineImage"));
        Assert.True(IndexOfName(sceneChildren, "SkylineImage") < IndexOfName(sceneChildren, "ForegroundLayerHost"));
        Assert.DoesNotContain(sceneChildren, element => HasName(element, "SolarArcPanel") || HasName(element, "WeatherPanel"));
        Assert.True(HasName(column.Descendants().Single(element => HasName(element, "WeatherPanel")).Parent!, "ClockDetailsLayout"));
        Assert.DoesNotContain(column.Descendants(), element => HasName(element, "ReferenceButton") || HasName(element, "RemoveButton"));
        Assert.Contains("new GridLength(1, GridUnitType.Star)", source, StringComparison.Ordinal);
        Assert.Contains("_refreshTimer.IsRepeating = false;", source, StringComparison.Ordinal);
        Assert.Contains("WorldClockWindowLayoutState.DelayUntilNextMinute(snapshot.InstantUtc, DateTimeOffset.UtcNow)", source, StringComparison.Ordinal);
        Assert.Contains("WorldClockWindowLayoutState.CalculateColumnsLayout", source, StringComparison.Ordinal);
        Assert.Contains("BorderThickness = index < clocks.Count - 1", source, StringComparison.Ordinal);
        Assert.Contains("WindowStateKeys.WorldClocks", source, StringComparison.Ordinal);
        Assert.Contains("GetWorldClocksAsync", sessionSource, StringComparison.Ordinal);
        Assert.Contains("ConvertWorldClocksAsync", sessionSource, StringComparison.Ordinal);
        Assert.Contains("ShowWorldClockCityPickerAsync", appSource, StringComparison.Ordinal);
        Assert.Contains("RemoveWorldClockAsync", sessionSource, StringComparison.Ordinal);
        Assert.DoesNotContain("HttpClient", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Environment.", source, StringComparison.Ordinal);
        Assert.DoesNotContain("File.", source, StringComparison.Ordinal);
        Assert.Contains("clock.LocalTime.ToString(\"HH:mm\", strings.Culture)", columnSource, StringComparison.Ordinal);
        Assert.Contains("FormatOffset(clock.LocalTime.Offset - referenceClock.LocalTime.Offset)", columnSource, StringComparison.Ordinal);
        Assert.Contains("!normalized.EndsWith(\".png\", StringComparison.OrdinalIgnoreCase)", columnSource, StringComparison.Ordinal);
        Assert.Contains("!double.IsFinite(clock.MoonPhaseAngleDegrees)", columnSource, StringComparison.Ordinal);
        Assert.Contains("strings.Translate(\"WorldClock.LocalTime\")", columnSource, StringComparison.Ordinal);
    }

    /// <summary>Verifies mutually exclusive centered loading, empty, and populated clock presentation states.</summary>
    [Fact]
    public void LoadingAndEmptyStates_AreCenteredLocalizedAndReuseTheExistingAddFlow()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var loading = window.Descendants().Single(element => HasName(element, "LoadingState"));
        var loadingText = window.Descendants().Single(element => HasName(element, "LoadingStatusText"));
        var empty = window.Descendants().Single(element => HasName(element, "EmptyClocksState"));
        var emptyAdd = window.Descendants().Single(element => HasName(element, "EmptyStateAddButton"));
        var scroller = window.Descendants().Single(element => HasName(element, "ClockColumnsScroller"));
        var catalogs = Directory.GetFiles(
            RepositoryFile("HoldMyTimezone.Core", "Localization"),
            "*.json",
            SearchOption.TopDirectoryOnly);

        Assert.Equal("Center", loading.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("Center", loading.Attribute("VerticalAlignment")?.Value);
        Assert.Equal("Polite", AttributeValue(loading, "AutomationProperties.LiveSetting"));
        Assert.Equal("Collapsed", loading.Attribute("Visibility")?.Value);
        Assert.Equal("WorldClock.Loading", loadingText.Attribute("Tag")?.Value);
        Assert.Equal("Center", empty.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("Center", empty.Attribute("VerticalAlignment")?.Value);
        Assert.Equal("Collapsed", empty.Attribute("Visibility")?.Value);
        Assert.Equal("WorldClock.Add", emptyAdd.Attribute("Tag")?.Value);
        Assert.Equal("EmptyStateAddButton_Click", emptyAdd.Attribute("Click")?.Value);
        Assert.Contains(emptyAdd.Descendants(), element =>
            element.Name.LocalName == "SymbolIcon" && element.Attribute("Symbol")?.Value == "Add");
        Assert.Equal("Collapsed", scroller.Attribute("Visibility")?.Value);
        Assert.Contains("EmptyStateAddButton_Click(object sender, RoutedEventArgs e) => AddCityRequested?.Invoke(this);", source, StringComparison.Ordinal);
        Assert.Contains("LoadingState.Visibility = show ? Visibility.Visible : Visibility.Collapsed;", source, StringComparison.Ordinal);
        Assert.Contains("EmptyClocksState.Visibility = !show && hasEmptySnapshot ? Visibility.Visible : Visibility.Collapsed;", source, StringComparison.Ordinal);
        Assert.Contains("ClockColumnsScroller.Visibility = !show && hasClocks ? Visibility.Visible : Visibility.Collapsed;", source, StringComparison.Ordinal);
        Assert.Contains("ShowLoading(_session.Snapshot is null || _session.Snapshot.Clocks.Count == 0);", source, StringComparison.Ordinal);
        Assert.Contains("if (_session.ReferenceClock is not { } referenceClock)", source, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(ReferenceInstantButton, referenceInstantLabel);", source, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(ReferenceInstantButton, referenceInstantLabel);", source, StringComparison.Ordinal);
        Assert.DoesNotContain("must contain at least one city", source, StringComparison.Ordinal);

        Assert.All(catalogs, catalog =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));

            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClock.Loading").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClock.Empty.Title").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClock.Empty.Description").GetString()));
        });
    }

    /// <summary>Verifies that fresh current weather is presented with localized text and a condition icon.</summary>
    [Fact]
    public void FreshCurrentWeather_IsRenderedAsLocalizedTextOnly()
    {
        string[] conditionKeys =
        [
            "clear",
            "cloudy",
            "rain",
            "snow",
            "mixed-precipitation",
            "fog",
            "lightning",
            "unknown"
        ];
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var weatherPanel = column.Descendants().Single(element => HasName(element, "WeatherPanel"));
        var scene = column.Descendants().Single(element => HasName(element, "SceneGrid"));
        var localizationDirectory = RepositoryFile("HoldMyTimezone.Core", "Localization");
        var catalogs = Directory.GetFiles(localizationDirectory, "*.json", SearchOption.TopDirectoryOnly);
        var requiredLocalizationKeys = conditionKeys
            .Select(condition => $"WorldClock.WeatherCondition.{condition}")
            .Prepend("WorldClock.WeatherTemperature")
            .Prepend("WorldClock.WeatherNoData")
            .Prepend("WorldClock.DaylightDuration")
            .Prepend("WorldClock.SunsetLabel")
            .Prepend("WorldClock.SunriseLabel")
            .ToArray();

        Assert.Equal("StackPanel", weatherPanel.Name.LocalName);
        Assert.NotSame(scene, weatherPanel.Parent);
        Assert.True(HasName(weatherPanel.Parent!, "ClockDetailsLayout"));
        Assert.Equal("Top", weatherPanel.Attribute("VerticalAlignment")?.Value);
        Assert.Equal("0,8,0,0", weatherPanel.Attribute("Margin")?.Value);
        Assert.Null(weatherPanel.Attribute("Visibility"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherTemperatureText"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherConditionText"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherAdornmentHost"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherSunIcon") && element.Name.LocalName == "FontIcon");
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherCloudIcon"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherRainIcon"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherSnowIcon"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherFogIcon"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherLightningIcon"));
        Assert.Contains(weatherPanel.Descendants(), element => HasName(element, "WeatherUnknownIcon"));
        Assert.DoesNotContain(weatherPanel.Descendants(), element => element.Name.LocalName == "Button");
        Assert.Contains("weather is null || !weather.IsFresh", source, StringComparison.Ordinal);
        Assert.Contains("WeatherTemperatureText.Text = \"—\";", source, StringComparison.Ordinal);
        Assert.Contains("strings.Translate(\"WorldClock.WeatherNoData\")", source, StringComparison.Ordinal);
        Assert.DoesNotContain("WeatherPanel.Visibility", source, StringComparison.Ordinal);
        Assert.Contains("weather.TemperatureCelsius", source, StringComparison.Ordinal);
        Assert.Contains("ApplyWeatherIcon(weather.ConditionKey);", source, StringComparison.Ordinal);
        Assert.Contains("WeatherSunIcon.Visibility", source, StringComparison.Ordinal);
        Assert.Contains("WeatherRainIcon.Visibility", source, StringComparison.Ordinal);
        Assert.Contains("WeatherSnowIcon.Visibility", source, StringComparison.Ordinal);
        Assert.All(conditionKeys, condition =>
            Assert.Contains($"\"{condition}\" => \"WorldClock.WeatherCondition.{condition}\"", source, StringComparison.Ordinal));
        Assert.DoesNotContain("HttpClient", source, StringComparison.Ordinal);
        Assert.DoesNotContain("openweather", source, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(10, catalogs.Length);
        Assert.All(catalogs, catalog =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));

            Assert.All(requiredLocalizationKeys, key =>
            {
                Assert.True(document.RootElement.TryGetProperty(key, out var value), $"{catalog}: {key}");
                Assert.False(string.IsNullOrWhiteSpace(value.GetString()), $"{catalog}: {key}");
            });
        });
    }

    /// <summary>Verifies that night clocks expose localized lunar phase and illumination summaries accessibly.</summary>
    [Fact]
    public void NightClock_PresentsLocalizedLunarPhaseAndIlluminationAccessibly()
    {
        string[] phaseKeys =
        [
            "WorldClock.MoonPhase.New",
            "WorldClock.MoonPhase.WaxingCrescent",
            "WorldClock.MoonPhase.FirstQuarter",
            "WorldClock.MoonPhase.WaxingGibbous",
            "WorldClock.MoonPhase.Full",
            "WorldClock.MoonPhase.WaningGibbous",
            "WorldClock.MoonPhase.LastQuarter",
            "WorldClock.MoonPhase.WaningCrescent",
            "WorldClock.MoonPhase.Summary"
        ];
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var summary = column.Descendants().Single(element => HasName(element, "MoonPhaseSummaryText"));
        var localizationDirectory = RepositoryFile("HoldMyTimezone.Core", "Localization");
        var catalogs = Directory.GetFiles(localizationDirectory, "*.json", SearchOption.TopDirectoryOnly);

        Assert.Equal("Collapsed", summary.Attribute("Visibility")?.Value);
        Assert.Equal("Wrap", summary.Attribute("TextWrapping")?.Value);
        Assert.Contains("LunarPhaseProjection.Create(clock.MoonPhaseAngleDegrees)", source, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(MoonPhaseSummaryText, summary);", source, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(MoonPhaseSummaryText, summary);", source, StringComparison.Ordinal);
        Assert.All(catalogs, catalog =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));

            Assert.All(phaseKeys, key =>
            {
                Assert.True(document.RootElement.TryGetProperty(key, out var value), $"{catalog}: {key}");
                Assert.False(string.IsNullOrWhiteSpace(value.GetString()), $"{catalog}: {key}");
            });
        });
    }

    /// <summary>Verifies explicit weather status in options and attribution limited to fresh observations.</summary>
    [Fact]
    public void WeatherStatus_IsExplicitInOptionsAndOpenWeatherAttributionAppearsOnlyForFreshObservations()
    {
        string[] statusKeys =
        [
            "WorldClock.WeatherStatus.Disabled",
            "WorldClock.WeatherStatus.ConfigurationRequired",
            "WorldClock.WeatherStatus.Unavailable",
            "WorldClock.WeatherStatus.Partial",
            "WorldClock.WeatherStatus.ReferenceInstant",
            "WorldClock.Options.Weather.ApiKeyStatus.Ready",
            "WorldClock.Options.Weather.ApiKeyStatus.Missing",
            "WorldClock.Options.Weather.ApiKeyStatus.Invalid",
            "WorldClock.Options.Weather.ApiKeyStatus.Unavailable"
        ];
        string[] obsoleteKeys =
        [
            "WorldClock.MoreOptions",
            "WorldClock.AlwaysOnTop",
            "WorldClock.IlluminationCompact",
            "WorldClock.Detail",
            "WorldClock.Sun",
            "WorldClock.MoonWithPhase",
            "WorldClock.Moonrise",
            "WorldClock.Moonset"
        ];
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var options = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var optionsSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml.cs"));
        var applicationSource = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "HoldMyTimezoneApplication.cs"));
        var productSource = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "HoldMyTimezoneApplication.Product.cs"));
        var status = options.Descendants().Single(element => HasName(element, "WeatherStatusText"));
        var attribution = window.Descendants().Single(element => HasName(element, "WeatherAttributionButton"));
        var attributionText = window.Descendants().Single(element => HasName(element, "WeatherAttributionText"));
        var logo = attribution.Descendants().Single(element => HasName(element, "WeatherAttributionLogo"));
        var logoPath = RepositoryFile(
            "HoldMyTimezone",
            "Assets",
            "WorldClocks",
            "ThirdParty",
            "OpenWeather",
            "ow_logo.svg");
        var localizationDirectory = RepositoryFile("HoldMyTimezone.Core", "Localization");
        var catalogs = Directory.GetFiles(localizationDirectory, "*.json", SearchOption.TopDirectoryOnly);

        Assert.Equal("Polite", AttributeValue(status, "AutomationProperties.LiveSetting"));
        Assert.DoesNotContain(window.Descendants(), element => HasName(element, "WeatherStatusText"));
        Assert.Equal("HyperlinkButton", attribution.Name.LocalName);
        Assert.Equal("Collapsed", attribution.Attribute("Visibility")?.Value);
        Assert.Equal("WeatherAttributionButton_Click", attribution.Attribute("Click")?.Value);
        Assert.Equal("WorldClock.WeatherAttribution", attribution.Attribute("Tag")?.Value);
        Assert.Equal("Weather data provided by OpenWeather", attributionText.Attribute("Text")?.Value);
        Assert.Equal("Collapsed", attributionText.Attribute("Visibility")?.Value);
        Assert.Contains("WeatherAttributionText.Visibility = Visibility.Visible;", source, StringComparison.Ordinal);
        Assert.Null(logo.Element(logo.Name.Namespace + "Image.Source"));
        Assert.Equal(
            "fd0ad613ebcdb5f013df98bf75603c83fe1f3f0a5f677118b99557da8ac9281c",
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(logoPath))).ToLowerInvariant());

        Assert.Contains("\"available\" => null", source, StringComparison.Ordinal);
        Assert.Contains("\"disabled\" when status.ReasonCode == \"user-disabled\" => null", source, StringComparison.Ordinal);
        Assert.Contains("\"configuration-required\" when status.ReasonCode == \"missing-api-key\" => null", source, StringComparison.Ordinal);
        Assert.Contains("\"configuration-required\" when status.ReasonCode == \"invalid-api-key\" => null", source, StringComparison.Ordinal);
        Assert.Contains("\"partial\" => \"WorldClock.WeatherStatus.Partial\"", source, StringComparison.Ordinal);
        Assert.Contains("\"unavailable\" => \"WorldClock.WeatherStatus.Unavailable\"", source, StringComparison.Ordinal);
        Assert.Contains("_dialogs.Notifications.ShowWarning(", source, StringComparison.Ordinal);
        Assert.Contains("(\"available\", _) => (\"WorldClock.Options.Weather.ApiKeyStatus.Ready\", \"WeatherStatusReady\")", optionsSource, StringComparison.Ordinal);
        Assert.Contains("(\"WorldClock.Options.Weather.ApiKeyStatus.Missing\", \"WeatherStatusNeedsAttention\")", optionsSource, StringComparison.Ordinal);
        Assert.Contains("(\"WorldClock.Options.Weather.ApiKeyStatus.Invalid\", \"WeatherStatusInvalid\")", optionsSource, StringComparison.Ordinal);
        Assert.Contains("(\"disabled\", \"user-disabled\") => (\"WorldClock.WeatherStatus.Disabled\", \"WeatherStatusInformational\")", optionsSource, StringComparison.Ordinal);
        Assert.Contains("(\"WorldClock.WeatherStatus.ReferenceInstant\", \"WeatherStatusInformational\")", optionsSource, StringComparison.Ordinal);
        Assert.Contains("WeatherStatusText.Text = T(presentation.Key);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("VisualStateManager.GoToState(this, presentation.VisualState, false);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(WeatherStatusText, WeatherStatusText.Text);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("string.Equals(snapshot.WeatherStatus.Provider, \"openweather\"", source, StringComparison.Ordinal);
        Assert.Contains("clock.Weather is { IsFresh: true }", source, StringComparison.Ordinal);
        Assert.Contains("WeatherAttributionButton.Visibility = displaysOpenWeatherObservation", source, StringComparison.Ordinal);
        Assert.Contains("private void EnsureWeatherAttributionLogo()", source, StringComparison.Ordinal);
        Assert.Contains("RasterizePixelWidth = 168", source, StringComparison.Ordinal);
        Assert.Contains("source.OpenFailed += WeatherAttributionLogo_OpenFailed;", source, StringComparison.Ordinal);
        Assert.Contains("source.UriSource = new Uri(\"ms-appx:///Assets/WorldClocks/ThirdParty/OpenWeather/ow_logo.svg\");", source, StringComparison.Ordinal);
        Assert.Contains("OpenProductLinkAsync(", source, StringComparison.Ordinal);
        Assert.Contains("\"openweather\"", source, StringComparison.Ordinal);
        Assert.Equal(2, source.Split("ShowFailure(\"About.LinkFailed\")", StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("ShowFailure(\"ProductLinkUnavailable\")", source, StringComparison.Ordinal);
        Assert.Contains("https://openweathermap.org/", applicationSource, StringComparison.Ordinal);
        Assert.Contains("\"openweather\" => OpenWeatherUrl", productSource, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(WeatherAttributionButton, weatherAttribution);", source, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(WeatherAttributionButton, weatherAttribution);", source, StringComparison.Ordinal);

        Assert.Equal(10, catalogs.Length);
        Assert.All(catalogs, catalog =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));

            Assert.All(statusKeys, key =>
            {
                Assert.True(document.RootElement.TryGetProperty(key, out var value), $"{catalog}: {key}");
                Assert.False(string.IsNullOrWhiteSpace(value.GetString()), $"{catalog}: {key}");
            });
            Assert.Equal(
                "Weather data provided by OpenWeather",
                document.RootElement.GetProperty("WorldClock.WeatherAttribution").GetString());
            Assert.False(string.IsNullOrWhiteSpace(
                document.RootElement.GetProperty("About.LinkFailed").GetString()));
            Assert.All(obsoleteKeys, key => Assert.False(document.RootElement.TryGetProperty(key, out _), $"{catalog}: {key}"));
        });
    }

    /// <summary>Restores the previous live snapshot before presenting a conversion failure.</summary>
    [Fact]
    public void FailedLiveConversion_RestoresTheLiveSnapshotBeforePublishingTheFailure()
    {
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var session = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "WorldClockSession.cs"));

        Assert.Contains("_hasRejectedReference = !IsLive;", session, StringComparison.Ordinal);
        var restore = session.IndexOf("Apply(liveSnapshot, ReferenceClock, updateSettings);", StringComparison.Ordinal);
        var returnResult = session.IndexOf("return result;", restore, StringComparison.Ordinal);
        Assert.True(restore >= 0 && returnResult > restore);
        Assert.Contains("var result = await conversion;", source, StringComparison.Ordinal);
        Assert.Contains("_session.UseLive();", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ReferenceDatePicker.Date is", source, StringComparison.Ordinal);
    }

    /// <summary>Retains atmospheric scene layers while leaving density decisions to responsive layout.</summary>
    [Fact]
    public void ResponsiveClocks_HaveNoManualDensityToggleAndKeepTheAtmosphericCityLayers()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var windowSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var columnSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var localizationDirectory = RepositoryFile("HoldMyTimezone.Core", "Localization");

        Assert.DoesNotContain(window.Descendants(), element => HasName(element, "PresentationModeButton"));

        var compactDaylight = column.Descendants().Single(element => HasName(element, "CompactDaylightDurationText"));
        var compactTimeZone = column.Descendants().Single(element => HasName(element, "CompactTimeZoneText"));

        Assert.Equal("Collapsed", compactDaylight.Attribute("Visibility")?.Value);
        Assert.Equal("Collapsed", compactTimeZone.Attribute("Visibility")?.Value);
        Assert.DoesNotContain("SetPresentationMode", windowSource, StringComparison.Ordinal);
        Assert.DoesNotContain("TogglePresentationMode", windowSource, StringComparison.Ordinal);
        Assert.Contains("_placement.ResizeForContent(", windowSource, StringComparison.Ordinal);
        Assert.Contains("SolarArcPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;", columnSource, StringComparison.Ordinal);
        Assert.Contains("CompactDaylightDurationText.Visibility = detail == WorldClockDetailLevel.Summary", columnSource, StringComparison.Ordinal);
        Assert.Contains("CompactTimeZoneText.Visibility = !expanded", columnSource, StringComparison.Ordinal);
        Assert.Contains("ClockDetailsLayout.Measure(new Size(_viewportWidth, double.PositiveInfinity));", columnSource, StringComparison.Ordinal);
        Assert.Contains("WorldClockWindowLayoutState.CalculateDetailLevel(", columnSource, StringComparison.Ordinal);
        Assert.Contains("column.SetViewportSize(", windowSource, StringComparison.Ordinal);

        foreach (var catalog in Directory.GetFiles(localizationDirectory, "*.json", SearchOption.TopDirectoryOnly))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));
            foreach (var key in new[] { "WorldClock.Layout.Compact", "WorldClock.Layout.Expanded" })
            {
                Assert.False(document.RootElement.TryGetProperty(key, out _), $"Obsolete command key: {catalog}: {key}");
            }
        }
    }

    /// <summary>Checks the detached Acrylic map still renders the shared application projection.</summary>
    [Fact]
    public void DayNightMap_OpensInAnIndependentAcrylicWindowWithCoreOwnedCelestialPositions()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var detachedWindow = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldMapWindow.xaml"));
        var map = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldDayNightMapControl.xaml"));
        var windowSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var detachedSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldMapWindow.xaml.cs"));
        var mapSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldDayNightMapControl.xaml.cs"));
        var menuSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "AstronomyWindowMenu.cs"));
        var contracts = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "Contracts.cs"));
        var application = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "HoldMyTimezoneApplication.cs"));
        var service = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Infrastructure", "Services", "WorldClockService.cs"));
        var openButton = window.Descendants().Single(element => HasName(element, "WorldMapButton"));
        var mapControl = detachedWindow.Descendants().Single(element => HasName(element, "WorldMapControl"));

        Assert.Equal("Window.OpenView", openButton.Attribute("Tag")?.Value);
        Assert.Contains("WorldMapButton.Flyout = AstronomyWindowMenu.Create", windowSource, StringComparison.Ordinal);
        Assert.Contains("WindowViewCatalog.All", menuSource, StringComparison.Ordinal);
        Assert.Contains("openWindow(view.WindowKey)", menuSource, StringComparison.Ordinal);
        Assert.Equal("True", openButton.Attribute("IsTabStop")?.Value);
        Assert.Equal("True", openButton.Attribute("AllowFocusOnInteraction")?.Value);
        Assert.Equal(AttributeValue(openButton, "AutomationProperties.Name"), AttributeValue(openButton, "ToolTipService.ToolTip"));
        Assert.DoesNotContain(window.Descendants(), element => HasName(element, "WorldMapPanel") || HasName(element, "WorldMapRow"));
        Assert.DoesNotContain(window.Descendants(), element => element.Name.LocalName == "WorldDayNightMapControl");
        Assert.Contains(detachedWindow.Descendants(), element => element.Name.LocalName == "GlassBackdrop");
        Assert.Equal("WorldDayNightMapControl", mapControl.Name.LocalName);
        Assert.Contains(map.Descendants(), element => element.Name.LocalName == "Image" && element.Attribute("Source")?.Value == "ms-appx:///Assets/WorldClocks/Maps/world-map-day.png");
        Assert.Contains("WorldMapControl.Apply(snapshot.Map, _strings);", detachedSource, StringComparison.Ordinal);
        Assert.Contains("WorldMapRequested?.Invoke(this, EventArgs.Empty)", windowSource, StringComparison.Ordinal);
        var appSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "App.xaml.cs"));
        Assert.Contains("_worldClockSession.ProjectionChanged += ApplyClockProjection;", appSource, StringComparison.Ordinal);
        Assert.Contains("_worldMapWindow?.ApplySnapshot(snapshot, isLive);", appSource, StringComparison.Ordinal);
        Assert.Contains("WindowStateKeys.WorldMap", detachedSource, StringComparison.Ordinal);
        Assert.Contains("WorldMapLightingProjection.Sample(", mapSource, StringComparison.Ordinal);
        Assert.Contains("WorldMapControl.Initialize(application);", detachedSource, StringComparison.Ordinal);
        Assert.Contains("application.GetWorldMapTexturesAsync(CancellationToken.None)", mapSource, StringComparison.Ordinal);
        Assert.Contains("LoadTextureAsync(textures.DayPng)", mapSource, StringComparison.Ordinal);
        Assert.Contains("LoadTextureAsync(textures.NightPng)", mapSource, StringComparison.Ordinal);
        Assert.Contains("world-map-day.png", application, StringComparison.Ordinal);
        Assert.Contains("world-map-night.png", application, StringComparison.Ordinal);
        Assert.Contains("sample.DayTextureBlend", mapSource, StringComparison.Ordinal);
        Assert.Contains("sample.TwilightBlend", mapSource, StringComparison.Ordinal);
        Assert.Contains("LunarPhaseProjection.Create(projection.MoonPhaseAngleDegrees)", mapSource, StringComparison.Ordinal);
        Assert.Contains("WorldClockMapProjection Map", contracts, StringComparison.Ordinal);
        Assert.Contains("LocalAstronomy.CalculateGlobal(utcInstant)", service, StringComparison.Ordinal);
        Assert.DoesNotContain("File.", mapSource, StringComparison.Ordinal);
        Assert.DoesNotContain("HttpClient", mapSource, StringComparison.Ordinal);
        Assert.True(File.Exists(RepositoryFile("HoldMyTimezone", "Assets", "WorldClocks", "Maps", "world-map-day.png")));
        Assert.True(File.Exists(RepositoryFile("HoldMyTimezone", "Assets", "WorldClocks", "Maps", "world-map-night.png")));
    }

    /// <summary>Checks the detached Acrylic Moon window uses the clocks' reference projection.</summary>
    [Fact]
    public void LunarPhase_OpensInAnIndependentAcrylicWindowUsingTheSharedReferenceProjection()
    {
        var clocks = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var lunar = XDocument.Load(RepositoryFile("HoldMyTimezone", "LunarPhaseWindow.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "LunarPhaseWindow.xaml.cs"));
        var button = clocks.Descendants().Single(element => HasName(element, "LunarPhaseButton"));
        var moon = lunar.Descendants().Single(element => HasName(element, "MoonPhaseControl"));

        Assert.Equal("WorldClock.MoonPhase.Open", button.Attribute("Tag")?.Value);
        Assert.Equal(AttributeValue(button, "AutomationProperties.Name"), AttributeValue(button, "ToolTipService.ToolTip"));
        Assert.Contains(lunar.Descendants(), element => element.Name.LocalName == "GlassBackdrop");
        Assert.Equal("CelestialPhaseControl", moon.Name.LocalName);
        Assert.Equal("False", moon.Attribute("IsDaylight")?.Value);
        Assert.DoesNotContain(lunar.Descendants(), element => element.Name.LocalName == "WorldDayNightMapControl");
        Assert.Contains("WindowStateKeys.LunarPhase", source, StringComparison.Ordinal);
        Assert.Contains("LunarPhaseProjection.Create(snapshot.Map.MoonPhaseAngleDegrees)", source, StringComparison.Ordinal);
        Assert.Contains("MoonPhaseControl.MoonPhaseAngleDegrees = snapshot.Map.MoonPhaseAngleDegrees", source, StringComparison.Ordinal);
    }

    /// <summary>Keeps attribution clear of clock text and applies pending sizing before live-mode branching.</summary>
    [Fact]
    public void ResponsiveLayout_FloatsAttributionWithoutCoveringTextAndAppliesPendingResizeBeforeTheLiveBranch()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var attribution = window.Descendants().Single(element => HasName(element, "WeatherAttributionButton"));
        var scroller = window.Descendants().Single(element => HasName(element, "ClockColumnsScroller"));
        var columnSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var duration = column.Descendants().Single(element => HasName(element, "CompactDaylightDurationText"));
        var utc = column.Descendants().Single(element => HasName(element, "CompactTimeZoneText"));
        var scene = column.Descendants().Single(element => HasName(element, "SceneGrid"));

        Assert.Same(scroller.Parent, attribution.Parent);
        Assert.Contains(attribution.Parent!.Elements(), element => element.Name.LocalName == "Grid.RowDefinitions");
        Assert.Equal("0", attribution.Attribute("Grid.Row")?.Value);
        Assert.Equal("1", attribution.Attribute("Canvas.ZIndex")?.Value);
        Assert.Equal("Right", attribution.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("Bottom", attribution.Attribute("VerticalAlignment")?.Value);
        Assert.Contains("WeatherAttributionButton.Height + WeatherAttributionButton.Margin.Bottom", source, StringComparison.Ordinal);
        Assert.Contains("16d + bottomOverlayHeight", columnSource, StringComparison.Ordinal);
        Assert.DoesNotContain("WeatherAttributionButton.DesiredSize.Height", source, StringComparison.Ordinal);
        Assert.Equal("0", scroller.Attribute("Grid.Row")?.Value);
        Assert.Equal("Auto", scroller.Attribute("VerticalScrollBarVisibility")?.Value);
        Assert.Same(duration.Parent, utc.Parent);
        Assert.Equal("1", utc.Attribute("Grid.Column")?.Value);
        Assert.Equal("Canvas", scene.Parent!.Name.LocalName);
        Assert.DoesNotContain(scene.Descendants(), element => element.Name.LocalName == "TextBlock");

        Assert.Contains("ApplySmartWindowSizing(_columns.Count);", source, StringComparison.Ordinal);
        Assert.Contains("_layoutState.SetPlacementRestored(restored);", source, StringComparison.Ordinal);
        Assert.Contains("if (request.ResizeToPreferred)", source, StringComparison.Ordinal);
    }

    /// <summary>Gives icon-only commands matching localized accessible names and tooltips.</summary>
    [Fact]
    public void IconOnlyCommands_HaveMatchingAccessibleNamesAndTooltips()
    {
        var window = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml"));
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var options = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml"));
        var windowSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var optionsSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml.cs"));
        var buttons = window.Descendants()
            .Concat(column.Descendants())
            .Concat(options.Descendants())
            .Where(element =>
                element.Name.LocalName == "Button"
                && element.Descendants().Any(child => child.Name.LocalName is "SymbolIcon" or "FontIcon")
                && !element.Descendants().Any(child => child.Name.LocalName == "TextBlock"))
            .ToArray();

        Assert.NotEmpty(buttons);
        Assert.All(buttons, button =>
        {
            var accessibleName = AttributeValue(button, "AutomationProperties.Name");

            Assert.False(string.IsNullOrWhiteSpace(accessibleName));
            Assert.Equal(accessibleName, AttributeValue(button, "ToolTipService.ToolTip"));
            Assert.True(AttributeValue(button, "Tag").StartsWith("WorldClock.", StringComparison.Ordinal)
                || AttributeValue(button, "Tag").StartsWith("Window.", StringComparison.Ordinal));
        });
        Assert.Contains("UiLocalization.SetAccessibleLabel(OptionsButton, T(\"Window.Menu\"));", windowSource, StringComparison.Ordinal);
        Assert.Contains("UiLocalization.SetAccessibleLabel(WorldMapButton, T(\"Window.OpenView\"));", windowSource, StringComparison.Ordinal);
        Assert.Contains("UiLocalization.SetAccessibleLabel(LunarPhaseButton, T(\"WorldClock.MoonPhase.Open\"));", windowSource, StringComparison.Ordinal);

        var localizationSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "UiLocalization.cs"));

        Assert.Contains("AutomationProperties.SetName(element, label);", localizationSource, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(element, label);", localizationSource, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(referenceButton, referenceName);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(referenceButton, referenceName);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(button, label);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(button, label);", optionsSource, StringComparison.Ordinal);
    }

    /// <summary>Routes localized move commands through the application facade and disables unavailable directions.</summary>
    [Fact]
    public void ClockOptions_ExposeLocalizedBoundaryAwareMoveCommandsThroughTheApplicationFacade()
    {
        var optionsSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockOptionsControl.xaml.cs"));
        var windowSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockOptionsWindow.cs"));
        var session = File.ReadAllText(RepositoryFile("HoldMyTimezone.Core", "Application", "WorldClockSession.cs"));
        var catalogs = Directory.GetFiles(
            RepositoryFile("HoldMyTimezone.Core", "Localization"),
            "*.json",
            SearchOption.TopDirectoryOnly);

        Assert.Contains("public event EventHandler<WorldClockCityEventArgs>? MoveUpRequested;", optionsSource, StringComparison.Ordinal);
        Assert.Contains("public event EventHandler<WorldClockCityEventArgs>? MoveDownRequested;", optionsSource, StringComparison.Ordinal);
        Assert.Contains("index > 0", optionsSource, StringComparison.Ordinal);
        Assert.Contains("index < cityCount - 1", optionsSource, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.SetName(button, label);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("ToolTipService.SetToolTip(button, label);", optionsSource, StringComparison.Ordinal);
        Assert.Contains("WorldClockMoveDirection.Up", windowSource, StringComparison.Ordinal);
        Assert.Contains("WorldClockMoveDirection.Down", windowSource, StringComparison.Ordinal);
        Assert.Contains("application.MoveWorldClockAsync(cityId, direction", session, StringComparison.Ordinal);
        Assert.Contains("_session.ProjectionChanged -= ApplyProjection;", windowSource, StringComparison.Ordinal);

        Assert.All(catalogs, catalog =>
        {
            using var document = JsonDocument.Parse(File.ReadAllText(catalog));

            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClock.MoveUp").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClock.MoveDown").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("WorldClocksMoveUnavailable").GetString()));
        });
    }

    /// <summary>Uses the full city catalog in a searchable picker with visible results for adding cities.</summary>
    [Fact]
    public void CityPicker_ShowsFilteredResultsAndRetainsTheCompactWelcomeSelector()
    {
        var picker = XDocument.Load(RepositoryFile("HoldMyTimezone", "WorldClockCityPickerDialogWindow.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockCityPickerDialogWindow.xaml.cs"));
        var selector = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "CityPickerControl.xaml"));
        var selectorSource = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "CityPickerControl.xaml.cs"));
        var comboBox = selector.Descendants().Single(element => HasName(element, "CityComboBox"));

        Assert.Equal("ComboBox", comboBox.Name.LocalName);
        Assert.Equal("DisplayName", comboBox.Attribute("DisplayMemberPath")?.Value);
        Assert.Equal("True", comboBox.Attribute("IsTextSearchEnabled")?.Value);
        Assert.Equal("CityComboBox_SelectionChanged", comboBox.Attribute("SelectionChanged")?.Value);
        Assert.Contains("CityComboBox.ItemsSource = _options;", selectorSource, StringComparison.Ordinal);
        Assert.Contains(selector.Descendants(), element => HasName(element, "CitySearchBox") && element.Name.LocalName == "TextBox");
        Assert.Contains(selector.Descendants(), element => HasName(element, "CityList") && element.Name.LocalName == "ListView");
        Assert.Contains("CityList.ItemsSource = results;", selectorSource, StringComparison.Ordinal);
        Assert.Contains("CityPicker.UseInlineList();", source, StringComparison.Ordinal);
        Assert.Contains("Grid.SetRowSpan(CityPicker, 2);", source, StringComparison.Ordinal);
        Assert.Contains(picker.Descendants(), element => element.Name.LocalName == "CityPickerControl" && HasName(element, "CityPicker"));
        Assert.Contains("CityPicker.ApplyCities(cities, strings, suggestedCityId);", source, StringComparison.Ordinal);
        Assert.Contains(picker.Descendants(), element => HasName(element, "AddAnotherButton") && element.Attribute("Click")?.Value == "AddAnotherButton_Click");
        Assert.Contains(picker.Descendants(), element => HasName(element, "PickerNotificationBanner"));
        Assert.Contains("await _application.AddWorldClockAsync(cityId, _lifetimeCancellation.Token);", source, StringComparison.Ordinal);
        Assert.Contains("_notifications.ShowSuccess(", source, StringComparison.Ordinal);
        Assert.Contains("WorldClock.AddedTitle", source, StringComparison.Ordinal);
        Assert.Contains("await AddSelectedCityAsync(closeWhenAdded: false);", source, StringComparison.Ordinal);
        Assert.Contains("WindowStateKeys.WorldClockCityPicker", source, StringComparison.Ordinal);
        Assert.Contains("await _placement.SaveForExplicitCloseAsync(_lifetimeCancellation.Token);", source, StringComparison.Ordinal);
        Assert.Contains("deferNativeClose: false", source, StringComparison.Ordinal);
        Assert.Contains("if (IsClosing || _isAdding)", source, StringComparison.Ordinal);
        Assert.Contains("CancelButton.IsEnabled = canInteract;", source, StringComparison.Ordinal);
        Assert.Contains("CityPicker.IsEnabled = canInteract && !_clockLimitReached;", source, StringComparison.Ordinal);
        Assert.Contains("if (_allowClose)", source, StringComparison.Ordinal);
        Assert.Contains("internal void CloseForShutdown()", source, StringComparison.Ordinal);
        Assert.Contains("_lifetimeCancellation.Cancel();", source, StringComparison.Ordinal);
        Assert.Contains("if (!IsClosing)", source, StringComparison.Ordinal);
    }

    /// <summary>Routine clock refreshes do not shorten action feedback or replay an unchanged warning.</summary>
    [Fact]
    public void SnapshotRefresh_DoesNotDismissActionToastsOrRepeatUnchangedWeatherWarnings()
    {
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "WorldClockWindow.xaml.cs"));
        var start = source.IndexOf("private void ApplySnapshot(", StringComparison.Ordinal);
        var end = source.IndexOf("private void UpdateWeatherStatus(", start, StringComparison.Ordinal);
        var applySnapshot = source[start..end];

        Assert.DoesNotContain(".Dismiss()", applySnapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("Notifications.Hide", applySnapshot, StringComparison.Ordinal);
        Assert.DoesNotContain("WorldClockNotificationBanner.Dismiss()", source, StringComparison.Ordinal);
        Assert.Contains("if (messageKey == _lastWeatherMessageKey)", source, StringComparison.Ordinal);
        Assert.Contains("_lastWeatherMessageKey = messageKey;", source, StringComparison.Ordinal);
    }

    /// <summary>Keeps daylight duration localized while leaving the current-time marker unlabelled.</summary>
    [Fact]
    public void SolarTimeline_UsesLocalizedDurationAndUnlabelledCurrentMarker()
    {
        var column = XDocument.Load(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml"));
        var source = File.ReadAllText(RepositoryFile("HoldMyTimezone", "Controls", "WorldClockColumnControl.xaml.cs"));
        var currentTime = column.Descendants().Single(element => HasName(element, "SolarCurrentTimeText"));
        var duration = column.Descendants().Single(element => HasName(element, "SolarDaylightDurationText"));

        Assert.Equal("Collapsed", currentTime.Attribute("Visibility")?.Value);
        Assert.Equal("Center", currentTime.Attribute("TextAlignment")?.Value);
        Assert.Equal("Center", duration.Attribute("TextAlignment")?.Value);
        Assert.Contains("strings.Format(\"WorldClock.DaylightDuration\", durationText)", source, StringComparison.Ordinal);
        Assert.Contains("SolarCurrentTimeText.Text = isInDaylight ? FormatTime(clock.LocalTime, strings) : string.Empty;", source, StringComparison.Ordinal);
        Assert.Contains("BuildSolarArcGeometry", source, StringComparison.Ordinal);
    }

    /// <summary>Finds a checked-in fixture by walking upward from the test output to the repository root.</summary>
    private static string RepositoryFile(params string[] pathSegments)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HoldMyTimezone.slnx")))
            {
                return Path.Combine(new[] { directory.FullName }.Concat(pathSegments).ToArray());
            }
        }

        throw new DirectoryNotFoundException("Could not locate the HoldMyTimezone repository root.");
    }

    /// <summary>Matches an element by its XAML name attribute.</summary>
    private static bool HasName(XElement element, string name) =>
        element.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == name);

    /// <summary>Reads a required XAML resource key and reports a missing key as a fixture failure.</summary>
    private static string KeyValue(XElement element) =>
        element.Attributes().Single(attribute => attribute.Name.LocalName == "Key").Value;

    /// <summary>Reads a XAML resource key when the element declares one.</summary>
    private static string? KeyValueOrNull(XElement element) =>
        element.Attributes().SingleOrDefault(attribute => attribute.Name.LocalName == "Key")?.Value;

    /// <summary>Finds the position of a named XAML element for ordering assertions.</summary>
    private static int IndexOfName(XElement[] elements, string name)
    {
        var index = Array.FindIndex(elements, element => HasName(element, name));

        return index >= 0
            ? index
            : throw new InvalidDataException($"Expected '{name}' in the compositing stack.");
    }

    /// <summary>Reads an attribute by local name for namespace-independent XAML assertions.</summary>
    private static string AttributeValue(XElement element, string localName) =>
        element.Attributes().Single(attribute => attribute.Name.LocalName == localName).Value;

    #endregion
}
