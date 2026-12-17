using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Media;
using DaysCounter2.Utils;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;

namespace DaysCounter2
{
    public partial class EventEditor : Window
    {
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

        void InitializeEditor()
        {
            InitializeComponent();
            var converter = DisplayNumbers.InputConverter(Lang.Resources.Culture, "0");
            foreach (var input in new[] { YearValue, MonthValue, DayValue, HourValue, MinuteValue, SecondValue, LoopValue })
            {
                input.TextConverter = converter;
            }
            LoopValue.Value = 1;
            TimeZoneSelector.ItemsSource = timeZoneData;
            PickColor.BorderBrush = new SolidColorBrush(Color.FromRgb(128, 128, 128));
        }

        public EventEditor()
        {
            InitializeEditor();
            DateTime now = DateTime.Now;
            defaultTimeZone = (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
            LoadDate(new MyDateTime(now.Year, now.Month, now.Day, timeZoneDelta: defaultTimeZone),
                CalendarTypes.Gregorian);
            selectedColor = Color.FromRgb(102, 204, 255);
            SelectedColorChanged();
        }

        public EventEditor(Event ev)
        {
            InitializeEditor();
            EventNameValue.Text = ev.name;
            var date = ev.dateTime.Clone();
            defaultTimeZone = date.timeZoneDelta!.Value;
            LoadDate(date, ev.calendar);
            LoopCheck.IsChecked = (ev.loopType != LoopTypes.None);
            if (ev.loopType != LoopTypes.None)
            {
                LoopType.SelectedIndex = (int)ev.loopType;
                LoopValue.Value = ev.loopValue;
            }
            ColorCheck.IsChecked = ev.customizeColor;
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
            var (year, month, day) = EventDateFields.FromDate(date, calendar);
            int timeZone = date.timeZoneDelta ?? defaultTimeZone;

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
            PickColor.Content = DisplayNumbers.Format(
                $"A: {selectedColor.A}, R: {selectedColor.R}, G: {selectedColor.G}, B: {selectedColor.B}");
        }

        void ModifyDayLimits()
        {
            if (YearValue.Value is decimal year && MonthValue.Value is decimal month)
            {
                var (minimum, maximum) = EventDateFields.DayRange(editedCalendar, (int)year, (int)month);
                SetLimits(DayValue, minimum, maximum);
            }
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
            if (YearValue.Value is decimal year)
            {
                var (minimum, maximum) = EventDateFields.MonthRange(editedCalendar, (int)year);
                SetLimits(MonthValue, minimum, maximum);
            }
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
            var (minimum, maximum) = EventDateFields.YearRange(editedCalendar);
            SetLimits(YearValue, minimum, maximum);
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

        MyDateTime? GetInputDateTime()
        {
            if (!TryReadValue(YearValue, out int year) || !TryReadValue(MonthValue, out int month)
                || !TryReadValue(DayValue, out int day) || !TryReadValue(HourValue, out int hour)
                || !TryReadValue(MinuteValue, out int minute) || !TryReadValue(SecondValue, out int second))
            {
                return null;
            }

            return EventDateFields.ToDate(editedCalendar, year, month, day, hour, minute, second, GetSelectedTimeZone());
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
                YearText.Text += DisplayNumbers.Format(string.Format(era, 1 - year));
            }
            if (editedCalendar == CalendarTypes.ChineseLunisolar && MonthValue.Value == 0)
            {
                MonthText.Text += DisplayNumbers.Format(string.Format(Lang.Resources.editor_month_leap,
                    LunisolarDateTime.GetLeapMonth((int)year)));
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
