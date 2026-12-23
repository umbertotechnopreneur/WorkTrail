// SPDX-License-Identifier: MIT
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using HoldMyTimezone.Application;
using HoldMyTimezone.Services;

namespace HoldMyTimezone.Controls;

/// <summary>Renders one or three Gregorian months with event previews.</summary>
public sealed partial class MonthCalendarControl : UserControl
{
    private static readonly DateOnly FirstMonth = new(CelestialMonthRequest.MinimumYear, 1, 1);
    private static readonly DateOnly LastMonth = new(CelestialMonthRequest.MaximumYear, 12, 1);
    private readonly Dictionary<DateOnly, (ToggleButton Button, TextBlock Summary)> _cells = [];
    private ILookup<DateOnly, CelestialAgendaEvent> _eventsByDate = Array.Empty<CelestialAgendaEvent>().ToLookup(EventDate);
    private LocalizationService _strings = new("system");
    private Func<CelestialAgendaEvent, string> _eventTitle = item => item.CalendarLabel ?? item.Kind.ToString();
    private DateOnly _month;
    private DateOnly? _selectedDay;
    private bool _showAdjacent;

    /// <summary>Initializes the calendar commands and layout.</summary>
    public MonthCalendarControl()
    {
        InitializeComponent();
        CalendarFilter.SelectedIndex = 0;
    }

    /// <summary>Requests a new projection, with a width adjustment when the three-month view opens.</summary>
    internal event Action<bool>? MonthsChanged;

    /// <summary>Applies the window language and shares the agenda's event names.</summary>
    internal void ApplyLanguage(LocalizationService strings, Func<CelestialAgendaEvent, string> eventTitle)
    {
        var languageChanged = _strings.Language != strings.Language || AllCalendars.Content is null;
        _strings = strings;
        _eventTitle = eventTitle;
        AllCalendars.Content = T("Calendar.Month.All");
        SaintsCalendar.Content = T("Calendar.Month.Saints");
        HolidaysCalendar.Content = T("Calendar.Month.Holidays");
        AstronomyCalendar.Content = T("Calendar.Month.Astronomy");
        LabelCommand(PreviousMonth, T("Calendar.Month.Previous"));
        LabelCommand(NextMonth, T("Calendar.Month.Next"));
        LabelCommand(CalendarFilter, T("Calendar.Month.Filter"));
        AdjacentMonths.Content = T("Calendar.Month.Three");
        LabelCommand(AdjacentMonths, T("Calendar.Month.Three"));
        if (languageChanged && _selectedDay.HasValue)
        {
            RenderMonths();
        }
    }

    /// <summary>Sets the initial day from the selected city's reference without resetting later navigation.</summary>
    internal void InitializeDate(DateOnly reference)
    {
        if (_selectedDay.HasValue)
        {
            return;
        }
        var date = DateOnly.FromDayNumber(Math.Clamp(reference.DayNumber, FirstMonth.DayNumber,
            LastMonth.AddMonths(1).AddDays(-1).DayNumber));
        _selectedDay = date;
        _month = new(date.Year, date.Month, 1);
        RenderMonths();
    }

    /// <summary>Gets the current month selection for the specified city.</summary>
    internal CelestialMonthRequest CreateRequest(string cityId) => new(cityId, _month, _showAdjacent);

    /// <summary>Shows the returned events, or clears the previews while a new interval is loading.</summary>
    internal void SetEvents(CelestialMonth? projection)
    {
        _eventsByDate = (projection?.Events ?? []).ToLookup(EventDate);
        RenderEvents();
    }

    private void PreviousMonth_Click(object sender, RoutedEventArgs e) => MoveMonth(-1);

    private void NextMonth_Click(object sender, RoutedEventArgs e) => MoveMonth(1);

    private void MoveMonth(int delta)
    {
        if (_selectedDay is not { } selected)
        {
            return;
        }
        var target = _month.AddMonths(delta);
        if (target < FirstMonth || target > LastMonth)
        {
            return;
        }
        _month = target;
        _selectedDay = DayInMonth(selected.Day);
        RenderMonths();
        MonthsChanged?.Invoke(false);
    }

    private void AdjacentMonths_Click(object sender, RoutedEventArgs e)
    {
        _showAdjacent = AdjacentMonths.IsChecked == true;
        if (_selectedDay is { } selected)
        {
            if (!_showAdjacent)
            {
                _selectedDay = DayInMonth(selected.Day);
            }
            RenderMonths();
            MonthsChanged?.Invoke(_showAdjacent);
        }
    }

    private DateOnly DayInMonth(int day) =>
        _month.AddDays(Math.Min(day, DateTime.DaysInMonth(_month.Year, _month.Month)) - 1);

    private void CalendarFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_selectedDay.HasValue)
        {
            RenderEvents();
        }
    }

    private void RenderMonths()
    {
        var first = _showAdjacent && _month > FirstMonth ? _month.AddMonths(-1) : _month;
        var last = _showAdjacent && _month < LastMonth ? _month.AddMonths(1) : _month;
        _cells.Clear();
        MonthStrip.Children.Clear();
        MonthStrip.ColumnDefinitions.Clear();
        for (var current = first; current <= last; current = current.AddMonths(1))
        {
            var column = MonthStrip.ColumnDefinitions.Count;
            MonthStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var panel = CreateMonth(current);
            Grid.SetColumn(panel, column);
            MonthStrip.Children.Add(panel);
        }
        PreviousMonth.IsEnabled = _month > FirstMonth;
        NextMonth.IsEnabled = _month < LastMonth;
        AdjacentMonths.IsEnabled = true;
        ResizeStrip();
        // After a layout change, keep the central month in view on narrow windows.
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_showAdjacent || MonthStrip.Children.Count < 2)
            {
                return;
            }
            var index = _month == FirstMonth ? 0 : 1;
            var columnWidth = (MonthStrip.ActualWidth + MonthStrip.ColumnSpacing) / Math.Max(1, MonthStrip.Children.Count);
            var offset = index * columnWidth - (MonthScroll.ViewportWidth - columnWidth) / 2;
            MonthScroll.ChangeView(Math.Clamp(offset, 0, MonthScroll.ScrollableWidth), null, null, true);
        });
        RenderEvents();
    }

    private StackPanel CreateMonth(DateOnly month)
    {
        var panel = new StackPanel { Spacing = 6 };
        var heading = new TextBlock
        {
            Text = month.ToString("Y", _strings.Culture),
            FontSize = 17,
            FontWeight = month == _month ? FontWeights.SemiBold : FontWeights.Normal,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
        panel.Children.Add(heading);
        var grid = new Grid { ColumnSpacing = 2, RowSpacing = 2 };
        grid.XYFocusKeyboardNavigation = Microsoft.UI.Xaml.Input.XYFocusKeyboardNavigationMode.Enabled;
        panel.Children.Add(grid);
        var firstDay = (int)_strings.Culture.DateTimeFormat.FirstDayOfWeek;
        var offset = ((int)month.DayOfWeek - firstDay + 7) % 7;
        var dayCount = DateTime.DaysInMonth(month.Year, month.Month);
        var weeks = (offset + dayCount + 6) / 7;
        for (var week = 0; week <= weeks; week++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        for (var column = 0; column < 7; column++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var dayOfWeek = (DayOfWeek)((firstDay + column) % 7);
            var label = new TextBlock
            {
                Text = _strings.Culture.DateTimeFormat.GetShortestDayName(dayOfWeek),
                TextAlignment = TextAlignment.Center
            };
            AutomationProperties.SetName(label, _strings.Culture.DateTimeFormat.GetDayName(dayOfWeek));
            Grid.SetColumn(label, column);
            grid.Children.Add(label);
        }
        for (var day = 0; day < dayCount; day++)
        {
            AddDay(grid, month.AddDays(day), offset + day);
        }
        return panel;
    }

    private void AddDay(Grid grid, DateOnly date, int position)
    {
        var summary = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        var content = new StackPanel { Spacing = 1 };
        content.Children.Add(new TextBlock { Text = date.Day.ToString(_strings.Culture), FontSize = 13 });
        content.Children.Add(summary);
        var button = new ToggleButton
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            MinWidth = 0,
            Height = 44,
            Padding = new Thickness(3, 2, 3, 2),
            IsChecked = _selectedDay == date
        };
        if (date.DayOfWeek is DayOfWeek.Sunday or DayOfWeek.Friday)
        {
            button.Style = (Style)Resources[date.DayOfWeek == DayOfWeek.Sunday ? "CalendarSundayStyle" : "CalendarFridayStyle"];
        }
        button.Click += (_, _) => SelectDay(date);
        Grid.SetColumn(button, position % 7);
        Grid.SetRow(button, position / 7 + 1);
        grid.Children.Add(button);
        _cells.Add(date, (button, summary));
    }

    private void SelectDay(DateOnly date)
    {
        if (_selectedDay is { } previous && _cells.TryGetValue(previous, out var previousCell))
        {
            previousCell.Button.IsChecked = false;
        }
        _selectedDay = date;
        _cells[date].Button.IsChecked = true;
    }

    private void RenderEvents()
    {
        foreach (var (date, cell) in _cells)
        {
            var titles = VisibleEvents(date)
                .OrderBy(item => item.Kind == CelestialEventKind.Holiday ? 0 : item.Kind == CelestialEventKind.Saint ? 1 : 2)
                .Select(_eventTitle).Distinct().ToArray();
            cell.Summary.Text = titles.FirstOrDefault() ?? string.Empty;
            var name = date.ToString("D", _strings.Culture);
            AutomationProperties.SetName(cell.Button, titles.Length == 0 ? name : $"{name} · {string.Join(" · ", titles)}");
            ToolTipService.SetToolTip(cell.Button, titles.Length == 0 ? null : string.Join("\n", titles));
        }
    }

    private IEnumerable<CelestialAgendaEvent> VisibleEvents(DateOnly day) =>
        _eventsByDate[day].Where(item => CalendarFilter.SelectedIndex <= 0 || CalendarIndex(item.Kind) == CalendarFilter.SelectedIndex);

    private static int CalendarIndex(CelestialEventKind kind) => kind switch
    {
        CelestialEventKind.Saint => 1,
        CelestialEventKind.Holiday => 2,
        _ => 3
    };

    private static DateOnly EventDate(CelestialAgendaEvent item) => item.CalendarDate ?? DateOnly.FromDateTime(item.StartLocal.DateTime);

    private void MonthScroll_SizeChanged(object sender, SizeChangedEventArgs e) => ResizeStrip();

    private void ResizeStrip() => MonthStrip.Width = Math.Max(MonthScroll.ActualWidth, MonthStrip.ColumnDefinitions.Count * (_showAdjacent ? 256d : 0));

    private static void LabelCommand(FrameworkElement command, string label)
    {
        AutomationProperties.SetName(command, label);
        ToolTipService.SetToolTip(command, label);
    }

    private string T(string key) => _strings.Translate(key);
}
