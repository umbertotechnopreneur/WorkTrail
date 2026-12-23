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


using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using HoldMyTimezone.Application;
using HoldMyTimezone.Controls;
using HoldMyTimezone.Services;

namespace HoldMyTimezone;

/// <summary>Hosts three independently restorable celestial surfaces with the shared disappearing title bar.</summary>
internal sealed partial class CelestialWindow : Window
{
    #region Fields

    private readonly IHoldMyTimezoneApplication _application;
    private readonly MicaDialogService _dialogs;
    private readonly AstronomyWindowController _controller;
    private readonly string _windowKey;
    private readonly CancellationTokenSource _lifetimeCancellation = new();
    private readonly DispatcherQueueTimer _resizeTimer;
    private CancellationTokenSource? _projectionCancellation;
    private LocalizationService _strings = new("system");
    private AppSettings _agendaSettings = new();
    private WorldClockSnapshot? _reference;
    private bool _changingCities;
    private bool _closed;
    private bool _agendaOptionsOpen;
    private bool _savingAgendaCity;
    private RenderRequestKey? _pendingRender;
    private RenderRequestKey? _displayedRender;
    private CelestialSnapshot? _skySnapshot;

    #endregion

    #region Initialization

    /// <summary>Creates a sky, agenda, or Earth globe window over the application facade.</summary>
    internal CelestialWindow(IHoldMyTimezoneApplication application, MicaDialogService dialogs, AppSettings settings, string windowKey)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
        _dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        _windowKey = windowKey;
        if (windowKey is not (WindowStateKeys.LocalSky or WindowStateKeys.AstronomyAgenda or WindowStateKeys.CelestialMap))
        {
            throw new ArgumentException("Unsupported celestial window.", nameof(windowKey));
        }

        InitializeComponent();
        if (windowKey == WindowStateKeys.AstronomyAgenda)
        {
            AgendaViewMode.Visibility = Visibility.Visible;
            AgendaViewMode.SelectedItem = MonthMode;
            ApplyAgendaViewMode();
            MonthCalendar.MonthsChanged += MonthCalendar_MonthsChanged;
        }
        if (windowKey is WindowStateKeys.CelestialMap or WindowStateKeys.LocalSky)
        {
            // Sky and globe reach the window edges; only their lower information and controls use insets.
            ContentGrid.Margin = new Thickness(0);
            Toolbar.Margin = new Thickness(16, 0, 16, 12);
            Footer.Margin = new Thickness(16, 0, 16, 0);
        }

        _resizeTimer = DispatcherQueue.CreateTimer();
        _resizeTimer.IsRepeating = false;
        _resizeTimer.Interval = TimeSpan.FromMilliseconds(250);
        _resizeTimer.Tick += ResizeTimer_Tick;
        _controller = new AstronomyWindowController(
            this, RootGrid, TitleBarDragRegion, TitleBarLeftInsetColumn, TitleBarRightInsetColumn,
            LoadingIndicator, NotificationBanner, application, dialogs, windowKey,
            windowKey == WindowStateKeys.AstronomyAgenda ? 440 : 800,
            windowKey == WindowStateKeys.CelestialMap ? 580 : 740,
            RenderSnapshot, celestialReferenceOnly: true);
        Closed += CelestialWindow_Closed;
        ApplySettings(settings);
    }

    #endregion

    #region Implementation

    /// <summary>Publishes committed preferences to the launcher and other open views.</summary>
    internal event Action<AppSettings>? SettingsSaved;

    /// <summary>Adds calendar preferences to the shared navigation and widget menu.</summary>
    internal void SetWindowMenu(MenuFlyout menu)
    {
        if (_windowKey == WindowStateKeys.AstronomyAgenda)
        {
            var settings = new MenuFlyoutItem
            {
                Tag = "Window.CalendarSettings",
                Text = T("Window.CalendarSettings"),
                Icon = new SymbolIcon(Symbol.Setting)
            };
            UiLocalization.SetAccessibleLabel(settings, settings.Text);
            settings.Click += async (_, _) => await ShowAgendaOptionsAsync();
            menu.Items.Insert(0, new MenuFlyoutSeparator());
            menu.Items.Insert(0, settings);
        }
        AgendaOptionsButton.Flyout = menu;
    }

    /// <summary>Updates the acrylic theme, localized controls, and current projection.</summary>
    internal void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _strings = new LocalizationService(settings.UiLanguage);
        _agendaSettings = settings;
        _pendingRender = null;
        _displayedRender = null;
        Title = T(_windowKey switch
        {
            WindowStateKeys.LocalSky => "Celestial.Sky.Title",
            WindowStateKeys.AstronomyAgenda => "Celestial.Agenda.Title",
            _ => "Celestial.Map.Title"
        });
        TitleBarText.Text = Title.ToUpper(_strings.Culture);
        CitySelector.PlaceholderText = T("Celestial.SelectCity");
        UiLocalization.SetAccessibleLabel(CitySelector, T(_windowKey == WindowStateKeys.CelestialMap ? "Celestial.Map.CenterCity" : "Celestial.Observer"));
        BodiesScroll.Visibility = _windowKey == WindowStateKeys.LocalSky ? Visibility.Visible : Visibility.Collapsed;
        BodiesFrame.Visibility = BodiesScroll.Visibility;
        AboveHorizonText.Text = T("Celestial.Sky.AboveHorizon");
        UiLocalization.SetAccessibleLabel(PreviousBodiesButton, T("Celestial.Sky.PreviousBodies"));
        UiLocalization.SetAccessibleLabel(NextBodiesButton, T("Celestial.Sky.NextBodies"));
        var isLocalSky = _windowKey == WindowStateKeys.LocalSky;
        PlanetsVisibilitySwitch.Visibility = isLocalSky ? Visibility.Visible : Visibility.Collapsed;
        ConstellationsVisibilitySwitch.Visibility = isLocalSky ? Visibility.Visible : Visibility.Collapsed;
        PlanetsVisibilitySwitch.Header = T("Celestial.Sky.ShowPlanets");
        ConstellationsVisibilitySwitch.Header = T("Celestial.Sky.ShowConstellations");
        UiLocalization.SetAccessibleLabel(PlanetsVisibilitySwitch, T("Celestial.Sky.ShowPlanets"));
        UiLocalization.SetAccessibleLabel(ConstellationsVisibilitySwitch, T("Celestial.Sky.ShowConstellations"));
        ToolTipService.SetToolTip(PlanetsVisibilitySwitch, T("Celestial.Sky.ShowPlanets"));
        ToolTipService.SetToolTip(ConstellationsVisibilitySwitch, T("Celestial.Sky.ShowConstellations"));
        UiLocalization.SetAccessibleLabel(AgendaOptionsButton, T("Window.Menu"));
        if (_windowKey == WindowStateKeys.AstronomyAgenda)
        {
            MonthMode.Text = T("Calendar.Month.View");
            TimelineMode.Text = T("Calendar.Month.Timeline");
            MonthCalendar.ApplyLanguage(_strings, EventTitle);
        }
        ZodiacNoteText.Text = T("Celestial.Zodiac.Note");
        _controller.ApplySettings(settings);
    }

    /// <summary>Mirrors the world's selected live or converted reference instant.</summary>
    internal void ApplySnapshot(WorldClockSnapshot snapshot, bool isLive) => _controller.ApplySnapshot(snapshot, isLive);

    /// <summary>Applies the presentation explicitly selected from the launcher.</summary>
    internal void SelectCalendarView(bool showMonth) =>
        AgendaViewMode.SelectedItem = showMonth ? MonthMode : TimelineMode;

    /// <summary>Closes the window after the composition root saved its workspace.</summary>
    internal void CloseForShutdown() => _controller.CloseForShutdown();

    /// <summary>Discards a failed opening without changing persisted placement.</summary>
    internal void CloseAfterFailedOpening() => _controller.CloseAfterFailedOpening();

    /// <summary>Updates the window's passive presentation from an application-provided snapshot.</summary>
    private void RenderSnapshot(WorldClockSnapshot snapshot)
    {
        _reference = snapshot;
        var selectedId = _windowKey == WindowStateKeys.AstronomyAgenda
            ? _agendaSettings.AstronomyAgendaCityId
            : CitySelector.SelectedValue as string;
        _changingCities = true;
        try
        {
            // Minute updates must not rebuild an open city picker or reset its selection.
            if (CitySelector.ItemsSource is not IEnumerable<WorldClockItem> currentCities
                || !currentCities.Select(city => (city.CityId, city.CityName))
                    .SequenceEqual(snapshot.Clocks.Select(city => (city.CityId, city.CityName))))
            {
                CitySelector.ItemsSource = snapshot.Clocks;
            }
            var availableId = snapshot.Clocks.Any(city => city.CityId == selectedId)
                ? selectedId : snapshot.Clocks.FirstOrDefault()?.CityId;
            if (!Equals(CitySelector.SelectedValue, availableId))
            {
                CitySelector.SelectedValue = availableId;
            }
        }
        finally
        {
            _changingCities = false;
        }

        RefreshProjection();
    }

    /// <summary>Refreshes the projection for the newly selected reference city.</summary>
    private async void CitySelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_changingCities || _closed || _savingAgendaCity) return;
        if (_windowKey != WindowStateKeys.AstronomyAgenda)
        {
            RefreshProjection();
            return;
        }
        if (CitySelector.SelectedValue is not string cityId || cityId == _agendaSettings.AstronomyAgendaCityId) return;
        _savingAgendaCity = true;
        CitySelector.IsEnabled = false;
        var previousCityId = _agendaSettings.AstronomyAgendaCityId;
        try
        {
            var result = await _application.PatchSettingsAsync(new SettingsPatch(new Dictionary<string, string?>
            {
                ["astronomy.agenda.city_id"] = cityId
            }), _lifetimeCancellation.Token);
            if (_closed) return;
            if (!result.Succeeded || result.Value is null)
            {
                RestoreAgendaCity(previousCityId);
                ShowFailure(result.MessageKey);
                return;
            }
            ApplySettings(result.Value);
            SettingsSaved?.Invoke(result.Value);
            RefreshProjection();
        }
        catch (OperationCanceledException) when (_lifetimeCancellation.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!_closed)
            {
                RestoreAgendaCity(previousCityId);
                ShowFailure("Celestial.Unavailable", error);
            }
        }
        finally
        {
            _savingAgendaCity = false;
            if (!_closed) CitySelector.IsEnabled = true;
        }
    }

    /// <summary>Restores the committed calendar city without creating another save.</summary>
    private void RestoreAgendaCity(string cityId)
    {
        _changingCities = true;
        try { CitySelector.SelectedValue = cityId; }
        finally { _changingCities = false; }
    }

    /// <summary>Opens agenda preferences and applies the committed selection.</summary>
    private async Task ShowAgendaOptionsAsync()
    {
        if (_windowKey != WindowStateKeys.AstronomyAgenda || _reference is null || _agendaOptionsOpen)
        {
            return;
        }
        _agendaOptionsOpen = true;
        try
        {
            var city = new ComboBox
            {
                Header = T("Celestial.Agenda.Options.City"),
                ItemsSource = _reference.Clocks,
                DisplayMemberPath = "CityName",
                SelectedValuePath = "CityId",
                SelectedValue = CitySelector.SelectedValue,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var saints = new CheckBox
            {
                Content = T("Celestial.Agenda.Options.Saints"),
                IsChecked = _agendaSettings.AstronomyAgendaShowSaints
            };
            var countryBoxes = CelestialCalendarCountries.All
                .OrderBy(country => T("Calendar.Country." + country.Code), StringComparer.Create(_strings.Culture, true))
                .Select(country => new CheckBox
                {
                    Content = new TextBlock { Text = T("Calendar.Country." + country.Code), TextWrapping = TextWrapping.Wrap, MaxWidth = 200 },
                    Tag = country.Code,
                    IsChecked = (_agendaSettings.AstronomyAgendaCountryCodes ?? []).Contains(country.Code, StringComparer.Ordinal)
                }).ToArray();
            var search = new TextBox { Header = T("Calendar.SearchCountries"), HorizontalAlignment = HorizontalAlignment.Stretch };
            UiLocalization.SetAccessibleLabel(search, T("Calendar.SearchCountries"));
            AutomationProperties.SetAutomationId(search, "Calendar.CountrySearch");
            var selectedCount = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetLiveSetting(selectedCount, AutomationLiveSetting.Polite);
            var countries = new Grid { ColumnSpacing = 12, RowSpacing = 4 };
            countries.ColumnDefinitions.Add(new ColumnDefinition());
            countries.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (var box in countryBoxes)
            {
                UiLocalization.SetAccessibleLabel(box, ((TextBlock)box.Content).Text);
                AutomationProperties.SetAutomationId(box, "Calendar.Country." + (string)box.Tag);
                box.Checked += (_, _) => UpdateSelectedCount();
                box.Unchecked += (_, _) => UpdateSelectedCount();
            }
            search.TextChanged += (_, _) => FilterCountries();
            UpdateSelectedCount();
            FilterCountries();
            var content = new StackPanel { Spacing = 10 };
            content.Children.Add(city);
            content.Children.Add(saints);
            content.Children.Add(new TextBlock { Text = T("Celestial.Agenda.Options.Countries"), TextWrapping = TextWrapping.Wrap });
            content.Children.Add(search);
            content.Children.Add(selectedCount);
            content.Children.Add(countries);
            content.Children.Add(new TextBlock
            {
                Text = T("Celestial.Agenda.Options.Coverage"),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush")
            });
            var dialogContent = new ScrollViewer { Content = content, MaxHeight = 450, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (!await _dialogs.ConfirmAsync(this, new DialogRequest(
                    T("Celestial.Agenda.Options"), T("Celestial.Agenda.Options.Coverage"),
                    T("Dialog.Save"), T("Dialog.Cancel")), dialogContent))
            {
                return;
            }
            if (city.SelectedValue is not string cityId)
            {
                return;
            }
            var selectedCodes = countryBoxes.Where(box => box.IsChecked == true)
                .Select(box => (string)box.Tag).ToArray();
            var result = await _application.PatchSettingsAsync(new SettingsPatch(new Dictionary<string, string?>
            {
                ["astronomy.agenda.city_id"] = cityId,
                ["astronomy.agenda.country_codes"] = string.Join(',', selectedCodes),
                ["astronomy.agenda.show_saints"] = saints.IsChecked == true ? "true" : "false"
            }), _lifetimeCancellation.Token);
            if (!result.Succeeded || result.Value is null)
            {
                ShowFailure(result.MessageKey);
                return;
            }

            _changingCities = true;
            try
            {
                CitySelector.SelectedValue = cityId;
            }
            finally
            {
                _changingCities = false;
            }
            ApplySettings(result.Value);
            SettingsSaved?.Invoke(result.Value);

            void UpdateSelectedCount() => selectedCount.Text = _strings.Format("Calendar.SelectedCountries", countryBoxes.Count(box => box.IsChecked == true));

            void FilterCountries()
            {
                countries.Children.Clear();
                countries.RowDefinitions.Clear();
                var query = search.Text.Trim();
                var visible = countryBoxes.Where(box => query.Length == 0
                    || _strings.Culture.CompareInfo.IndexOf(((TextBlock)box.Content).Text, query, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0
                    || ((string)box.Tag).Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
                for (var index = 0; index < visible.Length; index++)
                {
                    if (index % 2 == 0) countries.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Grid.SetRow(visible[index], index / 2);
                    Grid.SetColumn(visible[index], index % 2);
                    countries.Children.Add(visible[index]);
                }
            }
        }
        catch (OperationCanceledException) when (_lifetimeCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (!_closed)
            {
                ShowFailure("Celestial.Unavailable", exception);
            }
        }
        finally { _agendaOptionsOpen = false; }
    }

    /// <summary>Updates the visible sky layers from the user's selection.</summary>
    private void SkyVisibilitySwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_windowKey != WindowStateKeys.LocalSky || _skySnapshot is null)
        {
            return;
        }

        SkyControl.ShowPlanets = PlanetsVisibilitySwitch.IsOn;
        SkyControl.ShowConstellations = ConstellationsVisibilitySwitch.IsOn;
        RenderBodies(_skySnapshot);
    }

    /// <summary>Switches between the monthly calendar and the continuous agenda.</summary>
    private void AgendaViewMode_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_controller is null || _closed)
        {
            return;
        }
        ApplyAgendaViewMode();
        RefreshProjection();
    }

    /// <summary>Keeps the observer selector and shared menu visible in both calendar presentations.</summary>
    private void ApplyAgendaViewMode()
    {
        var showMonth = AgendaViewMode.SelectedItem == MonthMode;
        MonthCalendar.Visibility = showMonth ? Visibility.Visible : Visibility.Collapsed;
        Toolbar.ColumnDefinitions[4].Width = showMonth ? new GridLength(0) : new GridLength(3, GridUnitType.Star);
    }

    /// <summary>Accommodates the adjacent months and requests the selected interval.</summary>
    private void MonthCalendar_MonthsChanged(bool expand)
    {
        if (expand)
        {
            _controller.EnsureContentWidth(880);
        }
        RefreshProjection();
    }

    /// <summary>Coalesces matching render requests and cancels projections superseded by city, time, or size changes.</summary>
    private async void RefreshProjection()
    {
        if (_closed || _reference is null)
        {
            return;
        }

        var snapshot = _reference;
        var selectedCity = CitySelector.SelectedItem as WorldClockItem;
        CelestialMonthRequest? monthRequest = null;
        if (_windowKey == WindowStateKeys.AstronomyAgenda && AgendaViewMode.SelectedItem == MonthMode
            && selectedCity is not null)
        {
            MonthCalendar.InitializeDate(DateOnly.FromDateTime(selectedCity.LocalTime.DateTime));
            monthRequest = MonthCalendar.CreateRequest(selectedCity.CityId);
        }
        var isMap = _windowKey == WindowStateKeys.CelestialMap;
        var isLocalSky = _windowKey == WindowStateKeys.LocalSky;
        var pixelWidth = isMap ? Math.Clamp((int)Math.Round(Math.Max(256d, SurfaceGrid.ActualWidth)), 256, 1440) : 0;
        var pixelHeight = isMap ? Math.Clamp((int)Math.Round(Math.Max(160d, SurfaceGrid.ActualHeight)), 160, 960) : 0;
        // Both the independent timer and World Clocks can publish the same live minute. This is rendering
        // coalescing only: explicit reference instants retain their exact ticks and Core receives the original time.
        var isLive = _controller.IsLive;
        var timeSlot = monthRequest is not null ? 0
            : isLive ? snapshot.InstantUtc.UtcTicks / TimeSpan.TicksPerMinute : snapshot.InstantUtc.UtcTicks;
        var requestKey = new RenderRequestKey(selectedCity?.CityId, timeSlot, isLive && monthRequest is null, pixelWidth, pixelHeight, monthRequest);
        if (requestKey == _pendingRender)
        {
            return;
        }

        if (requestKey == _displayedRender)
        {
            // A resize can return to the displayed geometry while another size is still rendering.
            _projectionCancellation?.Cancel();
            _pendingRender = null;
            return;
        }

        _projectionCancellation?.Cancel();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCancellation.Token);
        _projectionCancellation = cancellation;
        _pendingRender = requestKey;
        // A live refresh or resize can retain the previous image for the same city and instant.
        var retainContent = monthRequest is null && _displayedRender is { Month: null } displayed && displayed.CityId == requestKey.CityId
            && displayed.IsLive == isLive && (isLive || displayed.TimeSlot == timeSlot);
        EmptyState.Visibility = Visibility.Collapsed;
        if (!retainContent)
        {
            ClearRenderedContent();
        }

        if (!isMap && selectedCity is null)
        {
            EmptyState.Text = T("Celestial.NoCity");
            EmptyState.Visibility = Visibility.Visible;
            LoadingIndicator.IsActive = false;
            LoadingIndicator.Visibility = Visibility.Collapsed;
            _projectionCancellation = null;
            _pendingRender = null;
            return;
        }

        LoadingIndicator.IsActive = !retainContent;
        LoadingIndicator.Visibility = retainContent ? Visibility.Collapsed : Visibility.Visible;
        try
        {
            if (monthRequest is not null)
            {
                var result = await _application.GetCelestialMonthAsync(monthRequest, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (!result.Succeeded || result.Value is null)
                {
                    ShowFailure(result.MessageKey);
                    return;
                }
                MonthCalendar.SetEvents(result.Value);
            }
            else if (isMap)
            {
                var center = snapshot.Map.Cities.FirstOrDefault(city => city.CityId == selectedCity?.CityId);
                var request = new CelestialMapRequest(snapshot.InstantUtc,
                    CelestialMapProjection.Globe,
                    pixelWidth, pixelHeight,
                    center?.Latitude ?? 20d, center?.Longitude ?? 15d);
                // The application owns textures, solar calculations, and image generation; this window only presents its DTO.
                var result = await _application.GetCelestialMapAsync(request, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (!result.Succeeded || result.Value is null)
                {
                    ShowFailure(result.MessageKey);
                    return;
                }

                await EarthControl.ApplyAsync(result.Value, _strings, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                EarthControl.Visibility = Visibility.Visible;
                SetStatus("Celestial.Map.Note");
            }
            else
            {
                // Core returns observer positions and city-local event times. No UI astronomy or time-zone I/O is required.
                var request = new CelestialRequest(selectedCity!.CityId, snapshot.InstantUtc) { IncludeAgenda = !isLocalSky };
                var result = await _application.GetCelestialAsync(request, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (!result.Succeeded || result.Value is null)
                {
                    ShowFailure(result.MessageKey);
                    return;
                }

                if (isLocalSky)
                {
                    ShowLocalSky(result.Value);
                    _displayedRender = requestKey;
                    LoadingIndicator.IsActive = false;
                    LoadingIndicator.Visibility = Visibility.Collapsed;

                    // The chart is available before the optional orbital data completes.
                    var enriched = await _application.GetCelestialAsync(
                        request with { IncludeSatellites = true }, cancellation.Token);
                    cancellation.Token.ThrowIfCancellationRequested();
                    if (enriched.Succeeded && enriched.Value is { Satellites.Count: > 0 } enrichedSky)
                    {
                        ShowLocalSky(enrichedSky);
                    }
                    else if (!enriched.Succeeded)
                    {
                        ApplicationErrorService.Record(
                            new InvalidOperationException($"Optional satellite projection failed ({enriched.Code})."), "LocalSkySatellites");
                    }
                }
                else
                {
                    RenderAgenda(result.Value);
                    RenderZodiac(result.Value.Zodiac);
                    AgendaScroll.Visibility = Visibility.Visible;
                    SetStatus("Celestial.Agenda.Note");
                }
            }

            _displayedRender = requestKey;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A newer city, instant, projection, or close supersedes the pending rendering request.
        }
        catch (Exception exception)
        {
            if (!_closed && !cancellation.IsCancellationRequested)
            {
                if (isLocalSky && _displayedRender == requestKey)
                {
                    ApplicationErrorService.Record(exception, "LocalSkySatellites");
                }
                else
                {
                    ShowFailure("Celestial.Unavailable", exception);
                }
            }
        }
        finally
        {
            if (ReferenceEquals(_projectionCancellation, cancellation))
            {
                _projectionCancellation = null;
                _pendingRender = null;
                // Cancellation may finish after Closed. The detached XAML tree must not be touched.
                if (!_closed)
                {
                    LoadingIndicator.IsActive = false;
                    LoadingIndicator.Visibility = Visibility.Collapsed;
                }
            }
        }
    }

    /// <summary>Applies the local sky and its horizon list for the current projection.</summary>
    private void ShowLocalSky(CelestialSnapshot snapshot)
    {
        _skySnapshot = snapshot;
        SkyControl.ShowPlanets = PlanetsVisibilitySwitch.IsOn;
        SkyControl.ShowConstellations = ConstellationsVisibilitySwitch.IsOn;
        SkyControl.Apply(snapshot, _strings);
        SkyControl.Visibility = Visibility.Visible;
        RenderBodies(snapshot);
        SetStatus(snapshot.SunAltitudeDegrees >= 0d ? "Celestial.Sky.DaylightNote" : "Celestial.Sky.NightNote");
    }

    /// <summary>Scrolls the visible celestial-body cards backward.</summary>
    private void PreviousBodiesButton_Click(object sender, RoutedEventArgs e) => ScrollBodies(-1);

    /// <summary>Scrolls the visible celestial-body cards forward.</summary>
    private void NextBodiesButton_Click(object sender, RoutedEventArgs e) => ScrollBodies(1);

    /// <summary>Moves the body-card viewport in the requested direction.</summary>
    private void ScrollBodies(int direction)
    {
        var step = Math.Max(80d, BodiesScroll.ViewportWidth * 0.75d);
        var offset = Math.Clamp(BodiesScroll.HorizontalOffset + direction * step, 0d, BodiesScroll.ScrollableWidth);
        BodiesScroll.ChangeView(offset, null, null);
    }

    /// <summary>Updates navigation availability after body-card scrolling.</summary>
    private void BodiesScroll_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) => UpdateBodiesNavigation();

    /// <summary>Updates navigation availability after the body-card viewport changes size.</summary>
    private void BodiesScroll_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateBodiesNavigation();

    /// <summary>Enables body-card navigation only where additional scroll content exists.</summary>
    private void UpdateBodiesNavigation()
    {
        if (PreviousBodiesButton is null || NextBodiesButton is null || BodiesScroll is null)
        {
            return;
        }

        PreviousBodiesButton.IsEnabled = BodiesScroll.HorizontalOffset > 1d;
        NextBodiesButton.IsEnabled = BodiesScroll.HorizontalOffset < BodiesScroll.ScrollableWidth - 1d;
    }

    /// <summary>Builds the visible celestial-body cards from the supplied snapshot.</summary>
    private void RenderBodies(CelestialSnapshot snapshot)
    {
        BodyItems.Children.Clear();
        foreach (var body in snapshot.Bodies.Where(body => body.IsAboveHorizon
            && (PlanetsVisibilitySwitch.IsOn || !IsPlanet(body.Kind))))
        {
            var name = T($"CelestialBody{body.Kind}");
            var label = new TextBlock
            {
                Text = name,
                FontSize = 15,
                FontWeight = FontWeights.Light,
                Foreground = ThemeBrush("TextFillColorPrimaryBrush")
            };
            UiLocalization.SetAccessibleLabel(label, _strings.Format("Celestial.Sky.BodyPosition", name, body.AltitudeDegrees, body.AzimuthDegrees));
            var chip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (body.Kind is CelestialBodyKind.Sun or CelestialBodyKind.Moon)
            {
                chip.Children.Add(new CelestialPhaseControl
                {
                    Width = 44,
                    Height = 44,
                    IsDaylight = body.Kind == CelestialBodyKind.Sun,
                    MoonPhaseAngleDegrees = snapshot.MoonPhaseAngleDegrees
                });
            }
            else
            {
                chip.Children.Add(new CelestialArtworkControl
                {
                    Width = 44,
                    Height = 44,
                    Kind = CelestialArtworkControl.ForPlanet(body.Kind)
                });
            }

            label.VerticalAlignment = VerticalAlignment.Center;
            var caption = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
            caption.Children.Add(label);
            caption.Children.Add(new TextBlock
            {
                Text = body.AltitudeDegrees.ToString("0°", _strings.Culture),
                FontWeight = FontWeights.Light,
                FontSize = 12,
                Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush")
            });
            chip.Children.Add(caption);
            BodyItems.Children.Add(chip);
        }

        foreach (var satellite in snapshot.Satellites.Where(item => item.AltitudeDegrees > 0d))
        {
            var name = T($"CelestialSatellite{satellite.Id}");
            var position = _strings.Format("Celestial.Sky.SatellitePosition", name,
                satellite.AltitudeDegrees, satellite.AzimuthDegrees);
            var marker = new Border
            {
                Width = 44,
                Height = 44,
                Background = ThemeBrush("CardBackgroundFillColorDefaultBrush"),
                BorderBrush = ThemeBrush("AccentTextFillColorPrimaryBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(22),
                Child = new TextBlock
                {
                    Text = "✦",
                    FontSize = 25,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush")
                }
            };
            UiLocalization.SetAccessibleLabel(marker, position);
            ToolTipService.SetToolTip(marker, position);
            var caption = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
            caption.Children.Add(new TextBlock
            {
                Text = name,
                FontSize = 15,
                FontWeight = FontWeights.Light,
                Foreground = ThemeBrush("TextFillColorPrimaryBrush")
            });
            caption.Children.Add(new TextBlock
            {
                Text = satellite.AltitudeDegrees.ToString("0°", _strings.Culture),
                FontSize = 12,
                FontWeight = FontWeights.Light,
                Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush")
            });
            var chip = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            chip.Children.Add(marker);
            chip.Children.Add(caption);
            BodyItems.Children.Add(chip);
        }
    }

    /// <summary>Builds localized agenda sections and event cards for the reference city.</summary>
    private void RenderAgenda(CelestialSnapshot snapshot)
    {
        AgendaRows.Children.Clear();
        DateOnly? previousDate = null;
        var referenceIndex = snapshot.AgendaReferenceIndex;
        var rowIndex = 0;
        var referenceLabel = T(_controller.IsLive ? "WorldClock.Now" : "WorldClock.ReferenceInstant");
        foreach (var item in snapshot.Agenda)
        {
            if (rowIndex++ == referenceIndex)
            {
                AgendaRows.Children.Add(CreateAgendaReferenceMarker(snapshot, referenceLabel));
            }
            var date = DateOnly.FromDateTime(item.StartLocal.DateTime);
            if (date != previousDate)
            {
                AgendaRows.Children.Add(new TextBlock
                {
                    Text = item.StartLocal.ToString("dddd d MMMM yyyy", _strings.Culture),
                    FontSize = 13,
                    FontWeight = FontWeights.Light,
                    Margin = new Thickness(30, 12, 0, 2),
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush")
                });
                previousDate = date;
            }

            var row = new Grid { ColumnSpacing = 14, MinHeight = 94 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(68) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new Border
            {
                Width = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = ThemeBrush("DividerStrokeColorDefaultBrush")
            });
            row.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = ThemeBrush("AccentTextFillColorPrimaryBrush")
            });
            var surface = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = ThemeBrush("CardBackgroundFillColorDefaultBrush"),
                BorderBrush = ThemeBrush(item.IsAtReferenceInstant ? "AccentTextFillColorPrimaryBrush" : "DividerStrokeColorDefaultBrush"),
                BorderThickness = new Thickness(item.IsAtReferenceInstant ? 2 : 1),
                Opacity = item.IsAtReferenceInstant ? 1d : 0.45d,
                IsHitTestVisible = false
            };
            Grid.SetColumn(surface, 1);
            Grid.SetColumnSpan(surface, 2);
            row.Children.Add(surface);
            FrameworkElement illustration;
            if (item.Kind is CelestialEventKind.NewMoon or CelestialEventKind.FirstQuarter or CelestialEventKind.FullMoon or CelestialEventKind.LastQuarter)
            {
                illustration = new CelestialPhaseControl
                {
                    Width = 60,
                    Height = 60,
                    IsDaylight = false,
                    MoonPhaseAngleDegrees = item.Kind switch
                    {
                        CelestialEventKind.NewMoon => 0d,
                        CelestialEventKind.FirstQuarter => 90d,
                        CelestialEventKind.FullMoon => 180d,
                        _ => 270d
                    }
                };
            }
            else if (item.Kind == CelestialEventKind.MoonPlanetConjunction)
            {
                var relatedBody = item.RelatedBody ?? throw new InvalidDataException("A conjunction must identify its related planet.");
                var pair = new Grid { Width = 64, Height = 60 };
                pair.Children.Add(new CelestialPhaseControl
                {
                    Width = 38,
                    Height = 38,
                    IsDaylight = false,
                    MoonPhaseAngleDegrees = item.MoonPhaseAngleDegrees ?? throw new InvalidDataException("A conjunction must contain its lunar phase at the event instant."),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Bottom
                });
                pair.Children.Add(new CelestialArtworkControl
                {
                    Width = 32,
                    Height = 32,
                    Kind = CelestialArtworkControl.ForPlanet(relatedBody),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top
                });
                illustration = pair;
            }
            else if (item.Kind == CelestialEventKind.MeteorShower)
            {
                illustration = new Image
                {
                    Width = 60,
                    Height = 60,
                    Stretch = Stretch.Uniform,
                    Source = new BitmapImage(new Uri("ms-appx:///Assets/Celestial/Artwork/meteor-shower-v1.png"))
                };
            }
            else if (item.Kind is CelestialEventKind.Moonrise or CelestialEventKind.Moonset)
            {
                illustration = new Image
                {
                    Width = 60,
                    Height = 60,
                    Stretch = Stretch.Uniform,
                    Source = new BitmapImage(new Uri(item.Kind == CelestialEventKind.Moonset
                        ? "ms-appx:///Assets/Celestial/Artwork/moonset-v1.png"
                        : "ms-appx:///Assets/Celestial/Artwork/moon-horizon-v1.png"))
                };
            }
            else if (item.Kind == CelestialEventKind.ImportantDate)
            {
                illustration = new Image
                {
                    Width = 60,
                    Height = 60,
                    Stretch = Stretch.Uniform,
                    Source = ImportantDateArtwork(item.ImportantDateId ?? throw new InvalidDataException("An important date must identify its catalog entry."))
                };
            }
            else if (item.Kind is CelestialEventKind.Holiday or CelestialEventKind.Saint)
            {
                illustration = new Image
                {
                    Width = 60,
                    Height = 60,
                    Stretch = Stretch.Uniform,
                    Source = CalendarArtwork(item)
                };
            }
            else if (item.Kind == CelestialEventKind.SpaceWeather)
            {
                illustration = new Image
                {
                    Width = 60,
                    Height = 60,
                    Stretch = Stretch.Uniform,
                    Source = SpaceWeatherArtwork(item.SpaceWeatherKind ?? throw new InvalidDataException("A space-weather event must identify its condition."))
                };
            }
            else
            {
                illustration = new CelestialArtworkControl
                {
                    Width = 60,
                    Height = 60,
                    Kind = item.Kind switch
                    {
                        CelestialEventKind.Sunrise => CelestialArtworkKind.Sunrise,
                        CelestialEventKind.Sunset => CelestialArtworkKind.Sunset,
                        CelestialEventKind.MorningBlueHour or CelestialEventKind.EveningBlueHour => CelestialArtworkKind.BlueHour,
                        CelestialEventKind.CivilDawn or CelestialEventKind.CivilDusk => CelestialArtworkKind.Twilight,
                        _ => CelestialArtworkKind.Seasons
                    }
                };
            }

            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(illustration, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            Grid.SetColumn(illustration, 1);
            row.Children.Add(illustration);
            var details = new StackPanel { Spacing = 7, Margin = new Thickness(0, 12, 12, 12), VerticalAlignment = VerticalAlignment.Center };
            if (item.IsAtReferenceInstant)
            {
                details.Children.Add(new TextBlock
                {
                    Text = referenceLabel,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush")
                });
            }
            details.Children.Add(new TextBlock
            {
                Text = EventTitle(item),
                FontWeight = FontWeights.Light,
                FontSize = 19,
                TextWrapping = TextWrapping.Wrap
            });
            details.Children.Add(new TextBlock
            {
                Text = item.Kind == CelestialEventKind.Holiday
                    ? item.StartLocal.ToString("t", _strings.Culture)
                    : item.Kind == CelestialEventKind.Saint
                    ? T("Celestial.Agenda.AllDay")
                    : item.IsApproximate ? T("Celestial.Agenda.ApproximatePeak") : item.EndLocal is { } end
                    ? $"{item.StartLocal.ToString("t", _strings.Culture)} – {end.ToString("t", _strings.Culture)}"
                    : item.StartLocal.ToString("t", _strings.Culture),
                FontWeight = FontWeights.Light,
                FontSize = 13,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush")
            });
            if (item.Kind == CelestialEventKind.MoonPlanetConjunction)
            {
                details.Children.Add(new TextBlock
                {
                    Text = _strings.Format("Celestial.Agenda.ConjunctionDetail",
                        item.SeparationDegrees ?? throw new InvalidDataException("A conjunction must contain its angular separation.")),
                    FontWeight = FontWeights.Light,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush")
                });
            }
            else if (item.Kind == CelestialEventKind.MeteorShower)
            {
                details.Children.Add(new TextBlock
                {
                    Text = _strings.Format("Celestial.Agenda.MeteorActivity",
                        (item.ActivityStartDate ?? throw new InvalidDataException("A meteor shower must contain its activity start.")).ToString("d MMM yyyy", _strings.Culture),
                        (item.ActivityEndDate ?? throw new InvalidDataException("A meteor shower must contain its activity end.")).ToString("d MMM yyyy", _strings.Culture)),
                    FontWeight = FontWeights.Light,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush")
                });
            }
            else if (item.Kind == CelestialEventKind.SpaceWeather)
            {
                details.Children.Add(new TextBlock
                {
                    Text = SpaceWeatherDetail(item),
                    FontWeight = FontWeights.Light,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush")
                });
            }
            else if (item.Kind is CelestialEventKind.Holiday or CelestialEventKind.Saint)
            {
                details.Children.Add(new TextBlock
                {
                    Text = item.Kind == CelestialEventKind.Holiday
                        ? CalendarHolidayDetail(item) : T("Celestial.Agenda.SaintSource"),
                    FontWeight = FontWeights.Light,
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = ThemeBrush("TextFillColorSecondaryBrush")
                });
            }
            Grid.SetColumn(details, 2);
            row.Children.Add(details);
            AgendaRows.Children.Add(row);
        }

        if (referenceIndex == snapshot.Agenda.Count)
        {
            AgendaRows.Children.Add(CreateAgendaReferenceMarker(snapshot, referenceLabel));
        }
        if (snapshot.Agenda.Count == 0)
        {
            EmptyState.Text = T("Celestial.Agenda.NoEvents");
            EmptyState.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Creates the agenda marker identifying the snapshot's reference instant.</summary>
    private FrameworkElement CreateAgendaReferenceMarker(CelestialSnapshot snapshot, string label)
    {
        var marker = new Grid { ColumnSpacing = 10, Margin = new Thickness(0, 6, 0, 6) };
        marker.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        marker.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        marker.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        marker.Children.Add(new Ellipse
        {
            Width = 12,
            Height = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Fill = ThemeBrush("AccentTextFillColorPrimaryBrush")
        });
        var text = new TextBlock
        {
            Text = $"{label} · {snapshot.LocalTime.ToString("g", _strings.Culture)}",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrush("AccentTextFillColorPrimaryBrush"),
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetColumn(text, 1);
        marker.Children.Add(text);
        var line = new Border
        {
            Height = 2,
            MinWidth = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Background = ThemeBrush("AccentTextFillColorPrimaryBrush")
        };
        Grid.SetColumn(line, 2);
        marker.Children.Add(line);
        return marker;
    }

    /// <summary>Selects the localized title for the supplied agenda event kind.</summary>
    private string EventTitle(CelestialAgendaEvent item) => item.Kind switch
    {
        CelestialEventKind.MoonPlanetConjunction => _strings.Format("Celestial.Agenda.ConjunctionTitle",
            T($"CelestialBody{item.RelatedBody ?? throw new InvalidDataException("A conjunction must identify its related planet.")}")),
        CelestialEventKind.MeteorShower => T($"CelestialMeteor{item.MeteorShowerId ?? throw new InvalidDataException("A meteor shower must identify its catalog entry.")}"),
        CelestialEventKind.ImportantDate => T($"CelestialImportantDate{item.ImportantDateId ?? throw new InvalidDataException("An important date must identify its catalog entry.")}"),
        CelestialEventKind.SpaceWeather => T($"CelestialSpaceWeather{item.SpaceWeatherKind ?? throw new InvalidDataException("A space-weather event must identify its condition.")}"),
        CelestialEventKind.Holiday or CelestialEventKind.Saint => item.CalendarLabel
            ?? throw new InvalidDataException("A calendar event must identify its name."),
        _ => T($"CelestialEvent{item.Kind}")
    };

    /// <summary>Formats the localized holiday detail for an agenda event.</summary>
    private string CalendarHolidayDetail(CelestialAgendaEvent item)
    {
        var code = item.CalendarCountryCode ?? throw new InvalidDataException("A holiday must identify its country.");
        var name = CelestialCalendarCountries.All.Single(country => country.Code == code).Name;
        var quality = item.CalendarQuality is "estimated" or "provisional"
            ? $" · {T($"Celestial.Agenda.Quality.{item.CalendarQuality}")}" : string.Empty;
        return $"{name} · {T("Celestial.Agenda.HolidaySource")}{quality}";
    }

    /// <summary>Selects packaged calendar artwork for the supplied agenda event.</summary>
    private static BitmapImage CalendarArtwork(CelestialAgendaEvent item)
    {
        var name = item.Kind switch
        {
            CelestialEventKind.Holiday when item.CalendarArtworkFileName is { } artwork
                && artwork.EndsWith(".png", StringComparison.Ordinal)
                && artwork.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')
                => artwork,
            CelestialEventKind.Saint when item.CalendarEntryKey is { } key
                && key.All(char.IsLetterOrDigit)
                => $"saint-{key}-v1.png",
            _ => throw new InvalidDataException("A calendar event has no approved artwork identifier.")
        };
        return new BitmapImage(new Uri($"ms-appx:///Assets/Celestial/Artwork/{name}"));
    }

    /// <summary>Formats the localized space-weather event detail.</summary>
    private string SpaceWeatherDetail(CelestialAgendaEvent item)
    {
        var source = T("Celestial.SpaceWeather.Source");
        var intensity = item.NoaaScale is { } scale ? $"G{scale}" : item.KpIndex is { } kp ? $"Kp {kp:0.0}" : null;
        var description = T($"Celestial.SpaceWeather.{item.SpaceWeatherKind ?? throw new InvalidDataException("A space-weather event must identify its condition.")}");
        return intensity is null ? $"{description} · {source}" : $"{description} · {intensity} · {source}";
    }

    /// <summary>Selects the packaged illustration for a space-weather event kind.</summary>
    private static BitmapImage SpaceWeatherArtwork(SpaceWeatherEventKind kind) => new(new Uri(kind switch
    {
        SpaceWeatherEventKind.GeomagneticStorm => "ms-appx:///Assets/Celestial/Artwork/geomagnetic-storm-v1.png",
        SpaceWeatherEventKind.SolarRadiationStorm or SpaceWeatherEventKind.HighEnergyElectronFlux => "ms-appx:///Assets/Celestial/Artwork/solar-radiation-storm-v1.png",
        SpaceWeatherEventKind.RadioBlackout => "ms-appx:///Assets/Celestial/Artwork/solar-flare-radio-blackout-v1.png",
        _ => throw new InvalidDataException("The space-weather condition has no approved artwork.")
    }));

    /// <summary>Selects the packaged illustration for a named calendar date.</summary>
    private static BitmapImage ImportantDateArtwork(string id) => new(new Uri(id switch
    {
        "birthday" => "ms-appx:///Assets/Celestial/Artwork/birthday-v1.png",
        "christmas" => "ms-appx:///Assets/Celestial/Artwork/christmas-v1.png",
        "new-year" => "ms-appx:///Assets/Celestial/Artwork/new-year-v1.png",
        _ => throw new InvalidDataException("The important date has no approved artwork.")
    }));

    /// <summary>Identifies planetary bodies separately from the Sun and Moon.</summary>
    private static bool IsPlanet(CelestialBodyKind kind) => kind is CelestialBodyKind.Mercury or CelestialBodyKind.Venus
        or CelestialBodyKind.Mars or CelestialBodyKind.Jupiter or CelestialBodyKind.Saturn
        or CelestialBodyKind.Uranus or CelestialBodyKind.Neptune;

    /// <summary>Updates the zodiac presentation from the supplied snapshot.</summary>
    private void RenderZodiac(CelestialZodiacSnapshot zodiac)
    {
        ZodiacExpander.Visibility = Visibility.Visible;
        ZodiacSummaryText.Text = _strings.Format("Celestial.Zodiac.Current", T($"CelestialZodiac{zodiac.CurrentSign}"));
        CurrentZodiacImage.Source = ZodiacImage(zodiac.CurrentSign);
        UiLocalization.SetAccessibleLabel(ZodiacExpander, ZodiacSummaryText.Text);
        ZodiacItems.Children.Clear();
        foreach (var sector in zodiac.Signs)
        {
            var current = sector.Sign == zodiac.CurrentSign;
            var name = T($"CelestialZodiac{sector.Sign}");
            var content = new StackPanel { Spacing = 6 };
            var image = new Image { Source = ZodiacImage(sector.Sign), Width = 44, Height = 44 };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(image, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            content.Children.Add(image);
            content.Children.Add(new TextBlock
            {
                Text = name,
                FontSize = 12,
                FontWeight = FontWeights.Light,
                TextAlignment = TextAlignment.Center,
                Foreground = ThemeBrush(current ? "AccentTextFillColorPrimaryBrush" : "TextFillColorPrimaryBrush")
            });
            content.Children.Add(new TextBlock
            {
                Text = $"{sector.StartLongitudeDegrees:0}°–{sector.EndLongitudeDegrees:0}°",
                FontSize = 10,
                FontWeight = FontWeights.Light,
                TextAlignment = TextAlignment.Center,
                Foreground = ThemeBrush("TextFillColorSecondaryBrush")
            });
            var tile = new Border
            {
                Child = content,
                MinWidth = 78,
                Padding = new Thickness(10, 8, 10, 8),
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(current ? 1.5d : 1d),
                BorderBrush = ThemeBrush(current ? "AccentTextFillColorPrimaryBrush" : "DividerStrokeColorDefaultBrush")
            };
            UiLocalization.SetAccessibleLabel(tile, current ? ZodiacSummaryText.Text : name);
            ZodiacItems.Children.Add(tile);
        }
    }

    /// <summary>Resolves the packaged illustration for a tropical zodiac sign.</summary>
    private static BitmapImage ZodiacImage(TropicalZodiacSign sign) =>
        new(new Uri($"ms-appx:///Assets/Celestial/Zodiac/{sign.ToString().ToLowerInvariant()}.png"));

    /// <summary>Updates the localized explanatory status for the current surface.</summary>
    private void SetStatus(string key)
    {
        StatusText.Text = T(key);
        UiLocalization.SetAccessibleLabel(StatusText, StatusText.Text);
    }

    /// <summary>Adapts content layout and caption hit testing to the new viewport size.</summary>
    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < 400d || e.NewSize.Height < 320d;
        if (ContentGrid is not null)
        {
            var edgeToEdge = _windowKey is WindowStateKeys.CelestialMap or WindowStateKeys.LocalSky;
            ContentGrid.Margin = edgeToEdge ? new Thickness(0)
                : compact ? new Thickness(8, 4, 8, 8) : new Thickness(20, 8, 20, 16);
            if (edgeToEdge)
            {
                var inset = compact ? 8d : 16d;
                Toolbar.Margin = new Thickness(inset, 0, inset, compact ? 8d : 12d);
                Footer.Margin = new Thickness(inset, 0, inset, 0);
            }

            ContentGrid.RowSpacing = compact ? 6d : 12d;
            TitleBarLogo.Margin = compact ? new Thickness(8, 0, 8, 0) : new Thickness(16, 0, 10, 0);
            TitleBarText.Visibility = e.NewSize.Width < 280d ? Visibility.Collapsed : Visibility.Visible;
            ZodiacSummaryText.MaxWidth = Math.Max(60d, e.NewSize.Width - 160d);
            ZodiacContentScroll.MaxHeight = Math.Clamp(e.NewSize.Height * 0.3d, 80d, 220d);
            Footer.Visibility = e.NewSize.Height < 300d ? Visibility.Collapsed : Visibility.Visible;
        }

        if (_windowKey == WindowStateKeys.CelestialMap && _resizeTimer is not null)
        {
            _resizeTimer.Stop();
            _resizeTimer.Start();
        }
    }

    /// <summary>Renders the latest geometry after the resize debounce interval.</summary>
    private void ResizeTimer_Tick(DispatcherQueueTimer sender, object args)
    {
        sender.Stop();
        RefreshProjection();
    }

    /// <summary>Presents a localized failure in the window's existing notification surface.</summary>
    private void ShowFailure(string key, Exception? exception = null)
    {
        if (exception is not null)
        {
            ApplicationErrorService.Record(exception, "CelestialProjection");
        }
        if (_closed)
        {
            return;
        }

        // Hide obsolete content on failure so a new observer or reference label cannot describe an older projection.
        ClearRenderedContent();
        EmptyState.Text = T("Celestial.Unavailable");
        EmptyState.Visibility = Visibility.Visible;
        var message = exception is null ? T(key) : $"{T(key)} ({exception.GetType().Name})";
        _dialogs.Notifications.ShowError(NotificationBanner, Title, message);
    }

    /// <summary>Clears stale visuals before displaying an unrelated projection.</summary>
    private void ClearRenderedContent()
    {
        _displayedRender = null;
        _skySnapshot = null;
        SkyControl.Visibility = Visibility.Collapsed;
        AgendaScroll.Visibility = Visibility.Collapsed;
        if (_windowKey == WindowStateKeys.AstronomyAgenda)
        {
            MonthCalendar.SetEvents(null);
        }
        EarthControl.Visibility = Visibility.Collapsed;
        BodyItems.Children.Clear();
        StatusText.Text = string.Empty;
        ZodiacExpander.Visibility = Visibility.Collapsed;
    }

    /// <summary>Cancels pending projections and releases timers when the celestial window closes.</summary>
    private void CelestialWindow_Closed(object sender, WindowEventArgs args)
    {
        _closed = true;
        Closed -= CelestialWindow_Closed;
        MonthCalendar.MonthsChanged -= MonthCalendar_MonthsChanged;
        _resizeTimer.Stop();
        _resizeTimer.Tick -= ResizeTimer_Tick;
        // Invalidate the render owner before cancellation can resume an awaiting UI continuation.
        _projectionCancellation = null;
        _pendingRender = null;
        _lifetimeCancellation.Cancel();
        _lifetimeCancellation.Dispose();
    }

    /// <summary>Resolves a presentation brush from the current theme resources.</summary>
    private Brush ThemeBrush(string key) => key switch
    {
        "TextFillColorPrimaryBrush" => PrimaryPalette.Background,
        "TextFillColorSecondaryBrush" => SecondaryPalette.Background,
        "AccentTextFillColorPrimaryBrush" => AccentPalette.Background,
        "DividerStrokeColorDefaultBrush" => DividerPalette.Background,
        "CardBackgroundFillColorDefaultBrush" => CardPalette.Background,
        _ => throw new ArgumentException("Unsupported celestial theme brush.", nameof(key))
    };

    /// <summary>Translates a resource key using the current UI language.</summary>
    private string T(string key) => _strings.Translate(key);

    /// <summary>Identifies equivalent city, time, and geometry requests for projection coalescing.</summary>
    private sealed record RenderRequestKey(
        string? CityId, long TimeSlot, bool IsLive, int PixelWidth, int PixelHeight, CelestialMonthRequest? Month);

    #endregion
}
