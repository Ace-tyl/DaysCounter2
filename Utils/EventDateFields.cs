using System;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.Persian;
using DaysCounter2.Utils.UmmAlQura;

namespace DaysCounter2.Utils
{
    internal static class EventDateFields
    {
        internal const int FirstGregorianYear = -4712;
        internal const int LastGregorianYear = 9999;

        // The editor starts at 00:00 but defaults to the offset in effect when it opens.
        internal static MyDateTime NewEventDate(DateTimeOffset clock) =>
            new(clock.Year, clock.Month, clock.Day, timeZoneDelta: (int)clock.Offset.TotalMinutes);

        // Calculate the exact month and day only when the user edits a boundary year.
        private const int FirstUmmAlQuraYear = -5498;
        private const int LastUmmAlQuraYear = 9666;
        private static readonly Lazy<UmmAlQuraDateTime> FirstUmmAlQuraDate = new(() =>
            UmmAlQuraDateTime.FromJulianSecond(new MyDateTime(FirstGregorianYear, 1, 1, timeZoneDelta: 0).GetJulianSecond()));
        private static readonly Lazy<UmmAlQuraDateTime> LastUmmAlQuraDate = new(() =>
            UmmAlQuraDateTime.FromJulianSecond(new MyDateTime(LastGregorianYear, 12, 31, timeZoneDelta: 0).GetJulianSecond()));

        internal static (int Minimum, int Maximum) YearRange(CalendarTypes calendar) => calendar switch
        {
            CalendarTypes.ChineseLunisolar => (-4713, 9999),
            CalendarTypes.UmmAlQura => (FirstUmmAlQuraYear, LastUmmAlQuraYear),
            CalendarTypes.Persian => (-5334, 9378),
            CalendarTypes.Hebrew => (-952, 13760),
            _ => (FirstGregorianYear, LastGregorianYear),
        };

        internal static (int Minimum, int Maximum) MonthRange(CalendarTypes calendar, int year)
        {
            int minimum = 1;
            int maximum = 12;
            if (calendar == CalendarTypes.ChineseLunisolar)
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
            else if (calendar == CalendarTypes.UmmAlQura)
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
            else if (calendar == CalendarTypes.Persian)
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
            else if (calendar == CalendarTypes.Hebrew)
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
            return (minimum, maximum);
        }

        internal static (int Minimum, int Maximum) DayRange(CalendarTypes calendar, int year, int month)
        {
            int minimum = 1;
            int maximum;
            if (calendar == CalendarTypes.ChineseLunisolar)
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
            else if (calendar == CalendarTypes.UmmAlQura)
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
            else if (calendar == CalendarTypes.Persian)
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
            else if (calendar == CalendarTypes.Hebrew)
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
            return (minimum, maximum);
        }

        internal static (int Year, int Month, int Day) FromDate(MyDateTime date, CalendarTypes calendar)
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

            return (year, month, day);
        }

        internal static MyDateTime? ToDate(CalendarTypes calendar, int year, int month, int day,
            int hour, int minute, int second, int timeZone)
        {
            MyDateTime result = calendar switch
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
            return result.year is >= FirstGregorianYear and <= LastGregorianYear && result.IsValidData() ? result : null;
        }
    }
}
