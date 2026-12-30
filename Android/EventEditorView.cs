using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using DaysCounter2.Utils;

namespace DaysCounter2.Mobile;

internal sealed class EventEditorView : UserControl
{
    private const int MaximumLoopCount = 9999;
    private readonly Grid viewport = new();
    private readonly TextBox name;
    private readonly TextBlock yearLabel;
    private readonly TextBlock monthLabel;
    private readonly TextBlock dayLabel;
    private readonly NumericUpDown year;
    private readonly NumericUpDown month;
    private readonly NumericUpDown day;
    private readonly NumericUpDown hour;
    private readonly NumericUpDown minute;
    private readonly NumericUpDown second;
    private readonly ComboBox calendarPicker;
    private readonly ComboBox timeZonePicker;
    private readonly List<TimeZoneData> timeZones;
    private readonly CheckBox loop;
    private readonly NumericUpDown loopCount;
    private readonly ComboBox loopType;
    private readonly CheckBox customColor;
    private readonly Border colorSwatch;
    private readonly Button saveButton;
    private readonly Action<Event> save;
    private CalendarTypes calendar;
    private Color color;
    private MobileColorPicker? colorPicker;
    private bool updatingDate;

    public EventEditorView(Event? ev, CalendarTypes defaultCalendar, Action<Event> save, Action cancel)
    {
        this.save = save;
        color = ev is { customizeColor: true } ? ev.color : Color.FromRgb(102, 204, 255);

        var date = ev?.Start.Clone() ?? EventDateFields.NewEventDate(DateTimeOffset.Now);
        date.InitializeTimeZone();
        int timeZone = date.timeZoneDelta!.Value;

        var form = new StackPanel { Margin = new Thickness(16, 8, 16, 20), Spacing = 14 };

        name = new TextBox
        {
            Text = ev?.name ?? string.Empty, MaxLength = 200, MinHeight = 44, TextWrapping = TextWrapping.Wrap
        };
        AutomationProperties.SetName(name, Lang.Resources.editor_name);
        form.Children.Add(Field(Label(Lang.Resources.editor_name), name));

        yearLabel = Label(Lang.Resources.editor_date_year, 13);
        monthLabel = Label(Lang.Resources.editor_date_month, 13);
        dayLabel = Label(Lang.Resources.editor_date_day, 13);
        year = Number(EventDateFields.FirstGregorianYear, EventDateFields.LastGregorianYear, Lang.Resources.editor_date_year);
        month = Number(1, 12, Lang.Resources.editor_date_month);
        day = Number(1, 31, Lang.Resources.editor_date_day);
        form.Children.Add(Field(Label(Lang.Resources.editor_date), ThreeFields(
            Field(yearLabel, year), Field(monthLabel, month), Field(dayLabel, day))));

        calendarPicker = Picker(Lang.Resources.editor_calendar, CalendarSystems.Names(Lang.Resources.Culture));
        form.Children.Add(Field(Label(Lang.Resources.editor_calendar), calendarPicker));

        hour = Number(0, 23, Lang.Resources.editor_time_hour, "00");
        minute = Number(0, 59, Lang.Resources.editor_time_minute, "00");
        second = Number(0, 59, Lang.Resources.editor_time_second, "00");
        form.Children.Add(Field(Label(Lang.Resources.editor_time), ThreeFields(
            Field(Label(Lang.Resources.editor_time_hour, 13), hour),
            Field(Label(Lang.Resources.editor_time_minute, 13), minute),
            Field(Label(Lang.Resources.editor_time_second, 13), second))));

        timeZones = TimeZoneManager.timeZoneData;
        if (!timeZones.Exists(zone => zone.delta == timeZone))
        {
            long magnitude = Math.Abs((long)timeZone);
            string sign = timeZone < 0 ? "-" : "+";
            string label = FormattableString.Invariant($"UTC{sign}{magnitude / 60:00}:{magnitude % 60:00}");
            timeZones.Add(new TimeZoneData(timeZone, label, string.Empty));
            timeZones.Sort((left, right) => left.delta.CompareTo(right.delta));
        }
        timeZonePicker = Picker(Lang.Resources.editor_time_timeZone, timeZones.ConvertAll(zone => zone.DisplayName));
        timeZonePicker.FlowDirection = FlowDirection.LeftToRight;
        form.Children.Add(Field(Label(Lang.Resources.editor_time_timeZone), timeZonePicker));

        loop = Toggle(Lang.Resources.editor_loop, ev is not null && ev.loopType != LoopTypes.None);
        loopCount = Number(1, MaximumLoopCount, Lang.Resources.editor_loop);
        loopCount.Value = Math.Clamp(ev?.loopValue ?? 1, 1, MaximumLoopCount);
        loopType = Picker(Lang.Resources.editor_loop,
        [
            Lang.Resources.editor_loop_second, Lang.Resources.editor_loop_minute, Lang.Resources.editor_loop_hour,
            Lang.Resources.editor_loop_day, Lang.Resources.editor_loop_month, Lang.Resources.editor_loop_year
        ]);
        loopType.SelectedIndex = ev is not null && ev.loopType is >= LoopTypes.Seconds and <= LoopTypes.Years
            ? (int)ev.loopType : (int)LoopTypes.Years;
        var loopFields = new StackPanel
        {
            Spacing = 6,
            IsVisible = loop.IsChecked == true,
            Children = { Columns(104, loopCount, loopType), Label(Lang.Resources.editor_loop_warn, 13) }
        };
        form.Children.Add(new StackPanel { Children = { loop, loopFields } });

        customColor = Toggle(Lang.Resources.editor_color, ev?.customizeColor == true);
        colorSwatch = new Border
        {
            Width = 24, Height = 24, CornerRadius = new CornerRadius(5),
            BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray
        };
        UpdateSwatch();
        var colorButtonContent = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8 };
        colorSwatch.VerticalAlignment = VerticalAlignment.Center;
        colorButtonContent.Children.Add(colorSwatch);
        var chooseColorLabel = Label(Lang.Resources.color_select);
        chooseColorLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chooseColorLabel, 1);
        colorButtonContent.Children.Add(chooseColorLabel);
        var chooseColor = new Button
        {
            MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = colorButtonContent
        };
        AutomationProperties.SetName(chooseColor, Lang.Resources.color_select);
        var colorFields = new StackPanel
        {
            Spacing = 6,
            IsVisible = customColor.IsChecked == true,
            Children = { chooseColor, Label(Lang.Resources.editor_color_warn, 13) }
        };
        form.Children.Add(new StackPanel { Children = { customColor, colorFields } });

        string titleText = ev is null ? Lang.Resources.ui_new : Lang.Resources.editor_title;
        var title = Label(titleText, 24);
        title.FontWeight = FontWeight.SemiBold;
        title.Margin = new Thickness(16, 12, 16, 4);

        var cancelButton = new Button
        {
            Content = MobileApp.ButtonText(MobileText.Cancel), MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center
        };
        saveButton = new Button
        {
            Content = MobileApp.ButtonText(Lang.Resources.editor_save), MinHeight = 44,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center
        };
        saveButton.Classes.Add("accent");
        var actions = Columns(92, cancelButton, saveButton);
        actions.Margin = new Thickness(16, 8, 16, 12);
        viewport.Children.Add(MobileApp.FormLayout(form, title, actions));
        Content = viewport;

        name.TextChanged += (_, _) => RefreshSave();
        year.ValueChanged += (_, _) => UpdateDateFields();
        month.ValueChanged += (_, _) => UpdateDateFields();
        day.ValueChanged += (_, _) => UpdateDateFields();
        hour.ValueChanged += (_, _) => RefreshSave();
        minute.ValueChanged += (_, _) => RefreshSave();
        second.ValueChanged += (_, _) => RefreshSave();
        calendarPicker.SelectionChanged += (_, _) => ChangeCalendar();
        timeZonePicker.SelectionChanged += (_, _) => RefreshSave();
        loop.IsCheckedChanged += (_, _) => { loopFields.IsVisible = loop.IsChecked == true; RefreshSave(); };
        loopCount.ValueChanged += (_, _) => RefreshSave();
        loopType.SelectionChanged += (_, _) => RefreshSave();
        customColor.IsCheckedChanged += (_, _) => colorFields.IsVisible = customColor.IsChecked == true;
        chooseColor.Click += (_, _) => ShowColorPicker();
        cancelButton.Click += (_, _) => cancel();
        saveButton.Click += (_, _) => Save();
        LoadDate(date, ev?.calendar ?? defaultCalendar, timeZone);
    }

    internal bool DismissColorPicker()
    {
        if (colorPicker is null)
        {
            return false;
        }
        viewport.Children.Remove(colorPicker);
        colorPicker = null;
        return true;
    }

    private void ShowColorPicker()
    {
        if (colorPicker is not null)
        {
            return;
        }
        colorPicker = new MobileColorPicker(color, selection =>
        {
            color = selection;
            UpdateSwatch();
            DismissColorPicker();
        }, () => DismissColorPicker());
        viewport.Children.Add(colorPicker);
    }

    private void UpdateSwatch()
    {
        colorSwatch.Background = new SolidColorBrush(color);
    }

    private void LoadDate(MyDateTime date, CalendarTypes newCalendar, int timeZone)
    {
        var fields = EventDateFields.FromDate(date, newCalendar);
        updatingDate = true;
        try
        {
            calendar = newCalendar;
            calendarPicker.SelectedIndex = CalendarSystems.IndexOf(calendar);
            timeZonePicker.SelectedIndex = timeZones.FindIndex(zone => zone.delta == timeZone);
            SetRange(year, EventDateFields.YearRange(calendar));
            year.Value = Math.Clamp(fields.Year, (int)year.Minimum, (int)year.Maximum);
            SetRange(month, EventDateFields.MonthRange(calendar, (int)year.Value));
            month.Value = Math.Clamp(fields.Month, (int)month.Minimum, (int)month.Maximum);
            SetRange(day, EventDateFields.DayRange(calendar, (int)year.Value, (int)month.Value));
            day.Value = Math.Clamp(fields.Day, (int)day.Minimum, (int)day.Maximum);
            hour.Value = date.hour;
            minute.Value = date.minute;
            second.Value = date.second;
        }
        finally
        {
            updatingDate = false;
        }
        RefreshDateLabels();
        RefreshSave();
    }

    private void ChangeCalendar()
    {
        if (updatingDate || calendarPicker.SelectedIndex < 0)
        {
            return;
        }

        var newCalendar = CalendarSystems.EventAt(calendarPicker.SelectedIndex);
        if (newCalendar == calendar) return;
        if (ReadDate() is { timeZoneDelta: int timeZone } date)
        {
            LoadDate(date, newCalendar, timeZone);
        }
        else
        {
            calendar = newCalendar;
            UpdateDateFields();
        }
    }

    private void UpdateDateFields()
    {
        if (updatingDate)
        {
            return;
        }
        updatingDate = true;
        try
        {
            SetRange(year, EventDateFields.YearRange(calendar));
            ClampYearMonthOrDay(year);
            if (ReadNumber(year, out int selectedYear))
            {
                SetRange(month, EventDateFields.MonthRange(calendar, selectedYear));
                ClampYearMonthOrDay(month);
                if (ReadNumber(month, out int selectedMonth))
                {
                    SetRange(day, EventDateFields.DayRange(calendar, selectedYear, selectedMonth));
                    ClampYearMonthOrDay(day);
                }
            }
        }
        finally
        {
            updatingDate = false;
        }
        RefreshDateLabels();
        RefreshSave();
    }

    private void RefreshDateLabels()
    {
        yearLabel.Text = Lang.Resources.editor_date_year;
        monthLabel.Text = Lang.Resources.editor_date_month;
        dayLabel.Text = Lang.Resources.editor_date_day;
        if (!ReadNumber(year, out int selectedYear))
        {
            return;
        }
        yearLabel.Text += EventDateFields.YearSuffix(calendar, selectedYear);
        if (ReadNumber(month, out int selectedMonth))
        {
            monthLabel.Text += EventDateFields.MonthSuffix(calendar, selectedYear, selectedMonth);
            if (ReadNumber(day, out int selectedDay))
            {
                dayLabel.Text += EventDateFields.DaySuffix(calendar, selectedYear, selectedMonth, selectedDay);
            }
        }
    }

    private MyDateTime? ReadDate()
    {
        if (timeZonePicker.SelectedIndex < 0
            || !ReadNumber(year, out int y) || !ReadNumber(month, out int m) || !ReadNumber(day, out int d)
            || !ReadNumber(hour, out int h) || !ReadNumber(minute, out int min) || !ReadNumber(second, out int s))
        {
            return null;
        }
        return EventDateFields.ToDate(calendar, y, m, d, h, min, s, timeZones[timeZonePicker.SelectedIndex].delta);
    }

    private bool ReadLoop(out LoopTypes unit, out int count)
    {
        unit = LoopTypes.None;
        count = 1;
        if (loop.IsChecked != true)
        {
            return true;
        }
        if (loopType.SelectedIndex < 0 || !ReadNumber(loopCount, out count))
        {
            return false;
        }
        unit = (LoopTypes)loopType.SelectedIndex;
        return true;
    }

    private void RefreshSave()
    {
        if (!updatingDate)
        {
            saveButton.IsEnabled = !string.IsNullOrEmpty(name.Text) && ReadLoop(out _, out _) && ReadDate() is not null;
        }
    }

    private void Save()
    {
        if (string.IsNullOrEmpty(name.Text) || !ReadLoop(out var unit, out var count) || ReadDate() is not { } date)
        {
            return;
        }

        var result = new Event
        {
            name = name.Text,
            dateTime = date,
            calendar = calendar,
            loopType = unit,
            loopValue = count,
            customizeColor = customColor.IsChecked == true
        };
        if (result.customizeColor)
        {
            result.color = color;
        }
        save(result);
    }

    private static bool ReadNumber(NumericUpDown field, out int value)
    {
        if (field.Value is decimal number && number == decimal.Truncate(number)
            && number >= field.Minimum && number <= field.Maximum)
        {
            value = (int)number;
            return true;
        }
        value = 0;
        return false;
    }

    private static void ClampYearMonthOrDay(NumericUpDown field)
    {
        if (field.Value is decimal current)
        {
            field.Value = Math.Clamp(current, field.Minimum, field.Maximum);
        }
    }

    private static void SetRange(NumericUpDown field, (int Minimum, int Maximum) range)
    {
        // Avalonia coerces each new limit against the other limit immediately.
        if (range.Minimum > field.Maximum)
        {
            field.Maximum = range.Maximum;
            field.Minimum = range.Minimum;
        }
        else
        {
            field.Minimum = range.Minimum;
            field.Maximum = range.Maximum;
        }
    }

    private static NumericUpDown Number(int minimum, int maximum, string label, string format = "0")
    {
        var field = MobileApp.WithFontSize(new NumericUpDown
        {
            Minimum = minimum, Maximum = maximum, FormatString = format, MinHeight = 44,
            ShowButtonSpinner = false, ParsingNumberStyle = NumberStyles.Integer,
            TextConverter = DisplayNumbers.InputConverter(Lang.Resources.Culture, format),
            FlowDirection = FlowDirection.LeftToRight
        }, 16);
        if (minimum >= 0)
        {
            TextInputOptions.SetContentType(field, TextInputContentType.Number);
        }
        AutomationProperties.SetName(field, label);
        return field;
    }

    private static ComboBox Picker(string label, IEnumerable<string> options)
    {
        var field = MobileApp.WithFontSize(new ComboBox
        {
            ItemsSource = options,
            MinHeight = 44, MaxDropDownHeight = 300,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        }, 16);
        WrappedSelector.Configure<string>(field, text => Label(text));
        AutomationProperties.SetName(field, label);
        return field;
    }

    private static CheckBox Toggle(string text, bool isChecked) =>
        new()
        {
            Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            IsChecked = isChecked,
            MinHeight = 44
        };

    private static TextBlock Label(string text, double fontSize = 16) =>
        MobileApp.WithFontSize(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, fontSize);

    private static StackPanel Field(TextBlock label, Control field) =>
        new() { Spacing = 5, VerticalAlignment = VerticalAlignment.Bottom, Children = { label, field } };

    // Only the labels wrap. Reserve room for a signed or five-digit year even
    // when Android requests large text, keeping all six numbers the same size.
    private static UniformGrid ThreeFields(StackPanel first, StackPanel second, StackPanel third) =>
        new DateTimeRow { Columns = 3, ColumnSpacing = 8, Children = { first, second, third } };

    private sealed class DateTimeRow : UniformGrid
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            double width = (availableSize.Width - 2 * ColumnSpacing) / 3;
            // Allow 20 dp for padding, borders and the caret, and 3.2 em for the digits.
            double size = Math.Min(MobileApp.ScaledFontSize(16), Math.Max(14, (width - 20) / 3.2));
            foreach (StackPanel panel in Children)
                if (panel.Children[1] is NumericUpDown input && input.FontSize != size)
                    input.SetCurrentValue(TemplatedControl.FontSizeProperty, size);
            return base.MeasureOverride(availableSize);
        }
    }

    private static UniformGrid Columns(double minimumWidth, params Control[] items)
    {
        var columns = new ResponsiveColumns(minimumWidth) { ColumnSpacing = 8, RowSpacing = 8 };
        columns.Children.AddRange(items);
        return columns;
    }

    private sealed class ResponsiveColumns(double minimumWidth) : UniformGrid
    {
        protected override Size MeasureOverride(Size availableSize)
        {
            int count = Children.Count;
            double groupWidth = count * minimumWidth * Math.Max(1, MobileApp.FontScale) + (count - 1) * ColumnSpacing;
            Columns = availableSize.Width >= groupWidth ? count : 1;
            return base.MeasureOverride(availableSize);
        }
    }
}
