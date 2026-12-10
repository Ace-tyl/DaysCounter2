using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Media;
using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.Persian;
using DaysCounter2.Utils.UmmAlQura;

namespace DaysCounter2
{
    public partial class EventEditor : Window
    {
        private const int FirstGregorianYear = -4712;
        private const int LastGregorianYear = 9999;

        // Calculate the exact month and day only when the user edits a boundary year.
        private const int FirstUmmAlQuraYear = -5498;
        private const int LastUmmAlQuraYear = 9666;
        private static readonly Lazy<UmmAlQuraDateTime> FirstUmmAlQuraDate = new(() =>
            UmmAlQuraDateTime.FromJulianSecond(new MyDateTime(FirstGregorianYear, 1, 1, timeZoneDelta: 0).GetJulianSecond()));
        private static readonly Lazy<UmmAlQuraDateTime> LastUmmAlQuraDate = new(() =>
            UmmAlQuraDateTime.FromJulianSecond(new MyDateTime(LastGregorianYear, 12, 31, timeZoneDelta: 0).GetJulianSecond()));

        public Event? savedEvent;
        List<TimeZoneData> timeZoneData { get; set; } = TimeZoneManager.timeZoneData;
        Color selectedColor;
        CalendarTypes editedCalendar = CalendarTypes.Gregorian;
        int defaultTimeZone;
        bool updatingDate;

        void SelectTimeZone(int timeZoneDeltaValue)
        {
            TimeZoneSelector.SelectedIndex = timeZoneData.FindIndex(x => x.delta == timeZoneDeltaValue);
        }

        public EventEditor()
        {
            InitializeComponent();
            TimeZoneSelector.ItemsSource = timeZoneData;
            DateTime now = DateTime.Now;
            defaultTimeZone = (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
            LoadDate(new MyDateTime(now.Year, now.Month, now.Day, timeZoneDelta: defaultTimeZone),
                CalendarTypes.Gregorian);
            PickColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            selectedColor = Color.FromRgb(102, 204, 255);
            SelectedColorChanged();
        }

        public EventEditor(Event ev)
        {
            InitializeComponent();
            TimeZoneSelector.ItemsSource = timeZoneData;
            EventNameValue.Text = ev.name;
            ev.dateTime.InitializeTimeZone();
            defaultTimeZone = ev.dateTime.timeZoneDelta!.Value;
            LoadDate(ev.dateTime, ev.calendar);
            LoopCheck.IsChecked = (ev.loopType != LoopTypes.None);
            if (ev.loopType != LoopTypes.None)
            {
                LoopType.SelectedIndex = (int)ev.loopType;
                LoopValue.Value = ev.loopValue;
            }
            ColorCheck.IsChecked = ev.customizeColor;
            PickColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            if (ev.customizeColor)
            {
                selectedColor = ev.color;
            }
            else
            {
                selectedColor = Color.FromRgb(102, 204, 255);
            }
            SelectedColorChanged();
        }

        void LoadDate(MyDateTime date, CalendarTypes calendar)
        {
            int year = date.year;
            int month = date.month;
            int day = date.day;
            int timeZone = date.timeZoneDelta ?? (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
            switch (calendar)
            {
                case CalendarTypes.ChineseLunisolar:
                    var lunar = LunisolarDateTime.FromJulianDay(date.GetJulianDay(), timeZone);
                    (year, month, day) = (lunar.year, lunar.month > 100 ? 0 : lunar.month, lunar.day);
                    break;
                case CalendarTypes.UmmAlQura:
                    var ummAlQura = UmmAlQuraDateTime.FromJulianSecond(date.GetJulianSecond(), timeZone);
                    (year, month, day) = (ummAlQura.Year, ummAlQura.Month, ummAlQura.Day);
                    break;
                case CalendarTypes.Persian:
                    var persian = PersianDateTime.FromJulianDay(date.GetJulianDay(), timeZone);
                    (year, month, day) = (persian.year, persian.month, persian.day);
                    break;
                case CalendarTypes.Hebrew:
                    var hebrew = HebrewDateTime.FromJulianDay(date.GetJulianDay(), timeZone);
                    (year, month, day) = (hebrew.year, hebrew.month, hebrew.day);
                    break;
            }

            // Install each field's limits before assigning its new value.
            updatingDate = true;
            try
            {
                editedCalendar = calendar;
                CalendarSelector.SelectedIndex = (int)calendar;
                SelectTimeZone(timeZone);
                ModifyYearLimits();
                YearValue.Value = year;
                ModifyYearValue();
                ModifyMonthLimits();
                MonthValue.Value = month;
                ModifyMonthValue();
                ModifyDayLimits();
                DayValue.Value = day;
                ModifyDayValue();
                HourValue.Value = date.hour;
                MinuteValue.Value = date.minute;
                SecondValue.Value = date.second;
            }
            finally
            {
                updatingDate = false;
            }

            UpdateDateLabels();
            ModifySaveButton();
        }

        void SelectedColorChanged()
        {
            PickColor.Background = new SolidColorBrush(selectedColor);
            if (selectedColor.A > 128)
            {
                PickColor.Foreground = new SolidColorBrush(Color.FromRgb(
                    (byte)((selectedColor.A + 128) % 256), (byte)((selectedColor.G + 128) % 256), (byte)((selectedColor.B + 128) % 256)));
            }
            else
            {
                PickColor.Foreground = new SolidColorBrush(Color.FromRgb(128, 128, 128));
            }
            PickColor.Content = string.Format("A: {0}, R: {1}, G: {2}, B: {3}", selectedColor.A, selectedColor.R, selectedColor.G, selectedColor.B);
        }

        void ModifyDayLimits()
        {
            if (YearValue.Value == null || MonthValue.Value == null)
            {
                return;
            }
            int year = (int)YearValue.Value;
            int month = (int)MonthValue.Value;
            decimal minimum = 1;
            decimal maximum;
            if (CalendarSelector.SelectedIndex == (int)CalendarTypes.ChineseLunisolar)
            {
                if (year == -4713 && month == 10)
                {
                    minimum = 22;
                }
                if (year == 9999 && month == 12)
                {
                    maximum = 3;
                }
                else
                {
                    maximum = LunisolarDateTime.GetDayCountOfMonth(year, month);
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.UmmAlQura)
            {
                if (year == FirstUmmAlQuraYear && month == FirstUmmAlQuraDate.Value.Month)
                {
                    minimum = FirstUmmAlQuraDate.Value.Day;
                }
                if (year == LastUmmAlQuraYear && month == LastUmmAlQuraDate.Value.Month)
                {
                    maximum = LastUmmAlQuraDate.Value.Day;
                }
                else
                {
                    maximum = UmmAlQuraDateTime.GetDayCountOfMonth(year, month);
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Persian)
            {
                if (year == -5334 && month == 9)
                {
                    minimum = 2;
                }
                if (year == 9378 && month == 10)
                {
                    maximum = 15;
                }
                else
                {
                    maximum = PersianDateTime.GetDayCountOfMonth(year, month);
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Hebrew)
            {
                if (year == -952 && month == 4)
                {
                    minimum = 18;
                }
                if (year == 13760 && month == 2)
                {
                    maximum = 28;
                }
                else
                {
                    maximum = HebrewDateTime.GetDayCountOfMonth(year, month);
                }
            }
            else
            {
                maximum = MyDateTime.GetDayCountOfMonth(year, month);
            }
            SetLimits(DayValue, minimum, maximum);
        }

        void ModifyDayValue()
        {
            if (DayValue.Value > DayValue.Maximum)
            {
                DayValue.Value = DayValue.Maximum;
            }
            if (DayValue.Value < DayValue.Minimum)
            {
                DayValue.Value = DayValue.Minimum;
            }
            if (YearValue.Value == null || MonthValue.Value == null)
            {
                return;
            }
            // To address October 1582
            int year = (int)YearValue.Value;
            int month = (int)MonthValue.Value;
            if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Gregorian && year == 1582 && month == 10)
            {
                if (DayValue.Value >= 5 && DayValue.Value < 14)
                {
                    DayValue.Value = 15;
                }
                if (DayValue.Value == 14)
                {
                    DayValue.Value = 4;
                }
            }
        }

        void ModifyMonthLimits()
        {
            if (YearValue.Value == null)
            {
                return;
            }
            int year = (int)YearValue.Value;
            decimal minimum = 1;
            decimal maximum = 12;
            if (CalendarSelector.SelectedIndex == (int)CalendarTypes.ChineseLunisolar)
            {
                if (year == -4713)
                {
                    minimum = 10;
                }
                else if (LunisolarDateTime.GetLeapMonth(year) != 0)
                {
                    minimum = 0;
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.UmmAlQura)
            {
                if (year == FirstUmmAlQuraYear)
                {
                    minimum = FirstUmmAlQuraDate.Value.Month;
                }
                if (year == LastUmmAlQuraYear)
                {
                    maximum = LastUmmAlQuraDate.Value.Month;
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Persian)
            {
                if (year == -5334)
                {
                    minimum = 9;
                }
                if (year == 9378)
                {
                    maximum = 10;
                }
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Hebrew)
            {
                if (year == -952)
                {
                    minimum = 4;
                }
                if (year == 13760)
                {
                    maximum = 2;
                }
                else if (HebrewCalendarHelper.IsLeapYear(year))
                {
                    maximum = 13;
                }
            }
            SetLimits(MonthValue, minimum, maximum);
        }

        static void SetLimits(NumericUpDown control, decimal minimum, decimal maximum)
        {
            if (minimum > control.Maximum)
            {
                control.Maximum = maximum;
                control.Minimum = minimum;
            }
            else
            {
                control.Minimum = minimum;
                control.Maximum = maximum;
            }
        }

        void ModifyMonthValue()
        {
            if (MonthValue.Value < MonthValue.Minimum)
            {
                MonthValue.Value = MonthValue.Minimum;
            }
            if (MonthValue.Value > MonthValue.Maximum)
            {
                MonthValue.Value = MonthValue.Maximum;
            }
        }

        void ModifyYearLimits()
        {
            if (CalendarSelector.SelectedIndex == (int)CalendarTypes.ChineseLunisolar)
            {
                YearValue.Minimum = -4713;
                YearValue.Maximum = 9999;
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.UmmAlQura)
            {
                YearValue.Minimum = FirstUmmAlQuraYear;
                YearValue.Maximum = LastUmmAlQuraYear;
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Persian)
            {
                YearValue.Minimum = -5334;
                YearValue.Maximum = 9378;
            }
            else if (CalendarSelector.SelectedIndex == (int)CalendarTypes.Hebrew)
            {
                YearValue.Minimum = -952;
                YearValue.Maximum = 13760;
            }
            else
            {
                YearValue.Minimum = FirstGregorianYear;
                YearValue.Maximum = LastGregorianYear;
            }
        }

        void ModifyYearValue()
        {
            if (YearValue.Value < YearValue.Minimum)
            {
                YearValue.Value = YearValue.Minimum;
            }
            if (YearValue.Value > YearValue.Maximum)
            {
                YearValue.Value = YearValue.Maximum;
            }
        }

        int GetSelectedTimeZone()
        {
            return TimeZoneSelector.SelectedItem is TimeZoneData selectedZone
                ? selectedZone.delta : defaultTimeZone;
        }

        static bool IsInEditorRange(MyDateTime date) => date.year is >= FirstGregorianYear and <= LastGregorianYear;

        MyDateTime? GetInputDateTime()
        {
            if (!TryReadValue(YearValue, out int year) || !TryReadValue(MonthValue, out int month)
                || !TryReadValue(DayValue, out int day) || !TryReadValue(HourValue, out int hour)
                || !TryReadValue(MinuteValue, out int minute) || !TryReadValue(SecondValue, out int second))
            {
                return null;
            }

            int timeZone = GetSelectedTimeZone();
            MyDateTime result = editedCalendar switch
            {
                CalendarTypes.ChineseLunisolar => MyDateTime.FromJulianDay(
                    new LunisolarDateTime(year, month, day, hour, minute, second, timeZone).GetJulianDay(), timeZone),
                CalendarTypes.UmmAlQura => MyDateTime.FromJulianDay(
                    new UmmAlQuraDateTime(year, month, day, hour, minute, second, timeZone).GetJulianDay(), timeZone),
                CalendarTypes.Persian => MyDateTime.FromJulianDay(
                    new PersianDateTime(year, month, day, hour, minute, second, timeZone).GetJulianDay(), timeZone),
                CalendarTypes.Hebrew => MyDateTime.FromJulianDay(
                    new HebrewDateTime(year, month, day, hour, minute, second, timeZone).GetJulianDay(), timeZone),
                _ => new MyDateTime(year, month, day, hour, minute, second, timeZone),
            };
            return IsInEditorRange(result) && result.IsValidData() ? result : null;
        }

        static bool TryReadValue(NumericUpDown control, out int value)
        {
            if (control.Value is decimal number && number >= control.Minimum && number <= control.Maximum
                && number == decimal.Truncate(number))
            {
                value = (int)number;
                return true;
            }
            value = 0;
            return false;
        }

        void ModifySaveButton()
        {
            if (updatingDate || SaveButton == null)
            {
                return;
            }
            SaveButton.IsEnabled = !string.IsNullOrEmpty(EventNameValue.Text)
                && GetInputDateTime() != null;
        }

        void UpdateDateFields()
        {
            updatingDate = true;
            try
            {
                ModifyYearLimits();
                ModifyYearValue();
                ModifyMonthLimits();
                ModifyMonthValue();
                ModifyDayLimits();
                ModifyDayValue();
            }
            finally
            {
                updatingDate = false;
            }
            UpdateDateLabels();
            ModifySaveButton();
        }

        void UpdateDateLabels()
        {
            YearText.Text = Lang.Resources.editor_date_year;
            MonthText.Text = Lang.Resources.editor_date_month;
            if (YearValue.Value is not decimal year)
            {
                return;
            }

            if (editedCalendar == CalendarTypes.Hebrew)
            {
                YearText.Text += HebrewCalendarHelper.IsLeapYear((int)year)
                    ? Lang.Resources.editor_year_leap : Lang.Resources.editor_year_common;
            }
            else if (year <= 0)
            {
                string era = editedCalendar is CalendarTypes.UmmAlQura or CalendarTypes.Persian
                    ? Lang.Resources.editor_year_bh : Lang.Resources.editor_year_bc;
                YearText.Text += string.Format(era, 1 - year);
            }
            if (editedCalendar == CalendarTypes.ChineseLunisolar && MonthValue.Value == 0)
            {
                MonthText.Text += string.Format(Lang.Resources.editor_month_leap,
                    LunisolarDateTime.GetLeapMonth((int)year));
            }
        }

        private void DateValue_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
        {
            if (!updatingDate && YearValue != null && MonthValue != null && DayValue != null)
            {
                UpdateDateFields();
            }
        }

        private void TimeValue_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e)
        {
            ModifySaveButton();
        }

        private void LoopCheck_IsCheckedChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (LoopCheck.IsChecked == null) { return; }
            LoopWarn.IsVisible = (bool)LoopCheck.IsChecked;
            LoopValue.IsVisible = (bool)LoopCheck.IsChecked;
            LoopType.IsVisible = (bool)LoopCheck.IsChecked;
        }

        private void EventNameValue_TextChanged(object? sender, TextChangedEventArgs e)
        {
            ModifySaveButton();
        }

        private void SaveButton_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            MyDateTime? dateTime = GetInputDateTime();
            if (string.IsNullOrEmpty(EventNameValue.Text) || dateTime == null || LoopCheck.IsChecked == null) { return; }
            savedEvent = new Event
            {
                name = EventNameValue.Text,
                dateTime = dateTime,
                calendar = editedCalendar,
                customizeColor = ColorCheck.IsChecked ?? false
            };
            if (LoopCheck.IsChecked == true)
            {
                savedEvent.loopType = (LoopTypes)LoopType.SelectedIndex;
                savedEvent.loopValue = LoopValue.Value == null ? 1 : (int)LoopValue.Value;
            }
            if (ColorCheck.IsChecked == true)
            {
                savedEvent.color = selectedColor;
            }
            Close();
        }

        private void CalendarSelector_SelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (updatingDate || sender is not ComboBox selector || selector.SelectedIndex < 0
                || selector.SelectedIndex == (int)editedCalendar)
            {
                return;
            }

            CalendarTypes selected = (CalendarTypes)selector.SelectedIndex;
            MyDateTime? date = GetInputDateTime();
            if (date != null)
            {
                LoadDate(date, selected);
            }
            else
            {
                editedCalendar = selected;
                UpdateDateFields();
            }
        }

        private void ColorCheck_IsCheckedChanged(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (ColorCheck.IsChecked == null)
            {
                return;
            }
            ColorWarn.IsVisible = (bool)ColorCheck.IsChecked;
            PickColor.IsVisible = (bool)ColorCheck.IsChecked;
        }

        private async void PickColor_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            ColorSelector colorSelector = new(selectedColor);
            await colorSelector.ShowDialog(this);
            if (colorSelector.selectedColor != null)
            {
                selectedColor = (Color)colorSelector.selectedColor;
                SelectedColorChanged();
            }
        }
    }
}
