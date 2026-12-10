using System;
using Avalonia.Media;
using DaysCounter2.Utils.AlHijri;
using DaysCounter2.Utils.ChineseLunisolar;
using DaysCounter2.Utils.Hebrew;
using DaysCounter2.Utils.Persian;

namespace DaysCounter2.Utils
{
    public enum LoopTypes
    {
        None = -1,
        Seconds = 0,
        Minutes = 1,
        Hours = 2,
        Days = 3,
        Months = 4,
        Years = 5,
    }

    public enum CalendarTypes
    {
        Gregorian = 0,
        ChineseLunisolar = 1,
        AlHijri = 2,
        Persian = 3,
        Hebrew = 4,
    }

    public class Event
    {
        public string uuid = Guid.NewGuid().ToString(), name = "Unnamed";
        public MyDateTime dateTime = new MyDateTime();
        public LoopTypes loopType = LoopTypes.None;
        public int loopValue = 1;
        public CalendarTypes calendar = CalendarTypes.Gregorian;
        public bool customizeColor = false;
        public byte color_a = 0, color_r = 0, color_g = 0, color_b = 0;

        public Color color
        {
            get
            {
                return Color.FromArgb(color_a, color_r, color_g, color_b);
            }
            set
            {
                color_a = value.A;
                color_r = value.R;
                color_g = value.G;
                color_b = value.B;
            }
        }

        long GetLoopDestJulian(MyDateTime now, long nowJulian)
        {
            MyDateTime destDateTime = dateTime.Clone();
            destDateTime.InitializeTimeZone();
            now.InitializeTimeZone();
            if (destDateTime.timeZoneDelta == null) { return -1; } // Impossible
            if (now.timeZoneDelta == null) { return -1; } // Impossible
            long destJulian;
            if (loopType == LoopTypes.Years)
            {
                if (calendar == CalendarTypes.ChineseLunisolar)
                {
                    int timeZone = destDateTime.timeZoneDelta.Value;
                    LunisolarDateTime lunar = LunisolarDateTime.FromJulianDay(destDateTime.GetJulianDay(), timeZone);
                    LunisolarDateTime nowLunar = LunisolarDateTime.FromJulianDay((nowJulian + 0.5) / 86400, timeZone);
                    int loopsCount = (nowLunar.year - lunar.year + loopValue - 1) / loopValue;
                    int destYear = lunar.year + loopsCount * loopValue;
                    int destMonth = lunar.month;
                    int destDay = lunar.day;
                    if (destMonth > 100)
                    {
                        if (LunisolarDateTime.GetLeapMonth(destYear) != destMonth - 100)
                        {
                            destMonth -= 100;
                        }
                    }
                    int dayCountOfMonth = LunisolarDateTime.GetDayCountOfMonth(destYear, destMonth);
                    if (destDay > dayCountOfMonth)
                    {
                        destDay = dayCountOfMonth;
                    }
                    LunisolarDateTime destLunar = new LunisolarDateTime(destYear, destMonth, destDay, lunar.hour, lunar.minute, lunar.second, timeZone);
                    if (destLunar.EarlierThan(nowLunar))
                    {
                        destYear = lunar.year + loopsCount * loopValue + loopValue;
                        destMonth = lunar.month;
                        destDay = lunar.day;
                        if (destMonth > 100)
                        {
                            if (LunisolarDateTime.GetLeapMonth(destYear) != destMonth - 100)
                            {
                                destMonth -= 100;
                            }
                        }
                        dayCountOfMonth = LunisolarDateTime.GetDayCountOfMonth(destYear, destMonth);
                        if (destDay > dayCountOfMonth)
                        {
                            destDay = dayCountOfMonth;
                        }
                        destLunar = new LunisolarDateTime(destYear, destMonth, destDay, lunar.hour, lunar.minute, lunar.second, timeZone);
                    }
                    destDateTime = MyDateTime.FromJulianDay(destLunar.GetJulianDay(), timeZone);
                }
                else if (calendar == CalendarTypes.AlHijri)
                {
                    AlHijriDateTime alHijri = AlHijriDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    AlHijriDateTime nowAlHijri = AlHijriDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    int loopsCount = (nowAlHijri.year - alHijri.year + loopValue - 1) / loopValue;
                    AlHijriDateTime alHijri2 = alHijri.Clone();
                    alHijri2.year += loopsCount * loopValue;
                    alHijri2.AdjustData();
                    if (alHijri2.EarlierThan(nowAlHijri))
                    {
                        alHijri.year = alHijri2.year + loopValue;
                        alHijri.AdjustData();
                    }
                    else
                    {
                        alHijri = alHijri2;
                    }
                    destDateTime = MyDateTime.FromJulianDay(alHijri.GetJulianDay(), alHijri.timeZoneDelta);
                }
                else if (calendar == CalendarTypes.Persian)
                {
                    PersianDateTime persian = PersianDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    PersianDateTime nowPersian = PersianDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    int loopsCount = (nowPersian.year - persian.year + loopValue - 1) / loopValue;
                    PersianDateTime persian2 = persian.Clone();
                    persian2.year += loopsCount * loopValue;
                    persian2.AdjustData();
                    if (persian2.EarlierThan(nowPersian))
                    {
                        persian.year = persian2.year + loopValue;
                        persian.AdjustData();
                    }
                    else
                    {
                        persian = persian2;
                    }
                    destDateTime = MyDateTime.FromJulianDay(persian.GetJulianDay(), persian.timeZoneDelta);
                }
                else if (calendar == CalendarTypes.Hebrew)
                {
                    HebrewDateTime hebrew = HebrewDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    HebrewDateTime nowHebrew = HebrewDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    int loopsCount = (nowHebrew.year - hebrew.year + loopValue - 1) / loopValue;
                    HebrewDateTime hebrew2 = hebrew.Clone();
                    hebrew2.year += loopsCount * loopValue;
                    hebrew2.AdjustData();
                    if (hebrew2.EarlierThan(nowHebrew))
                    {
                        hebrew.year = hebrew2.year + loopValue;
                        hebrew.AdjustData();
                    }
                    else
                    {
                        hebrew = hebrew2;
                    }
                    destDateTime = MyDateTime.FromJulianDay(hebrew.GetJulianDay(), hebrew.timeZoneDelta);
                }
                else
                {
                    int loopsCount = (now.year - dateTime.year + loopValue - 1) / loopValue;
                    MyDateTime destDateTime2 = destDateTime.Clone();
                    destDateTime2.year += loopsCount * loopValue;
                    destDateTime2.AdjustData();
                    if (destDateTime2.EarlierThan(now))
                    {
                        destDateTime.year = destDateTime2.year + loopValue;
                    }
                    else
                    {
                        destDateTime = destDateTime2;
                    }
                }
            }
            else if (loopType == LoopTypes.Months)
            {
                if (calendar == CalendarTypes.ChineseLunisolar)
                {
                    int count = 0;
                    int timeZone = destDateTime.timeZoneDelta.Value;
                    LunisolarDateTime destLunar = LunisolarDateTime.FromJulianDay(destDateTime.GetJulianDay(), timeZone);
                    int day = destLunar.day;
                    LunisolarDateTime nowLunar = LunisolarDateTime.FromJulianDay((nowJulian + 0.5) / 86400, timeZone);
                    while (count % loopValue != 0 || destLunar.EarlierThan(nowLunar))
                    {
                        count++;
                        var nextMonthResult = LunisolarDateTime.NextMonth(destLunar.year, destLunar.month);
                        int year = nextMonthResult.Item1, month = nextMonthResult.Item2;
                        int nday = Math.Min(day, LunisolarDateTime.GetDayCountOfMonth(year, month));
                        destLunar.year = year;
                        destLunar.month = month;
                        destLunar.day = nday;
                    }
                    destDateTime = MyDateTime.FromJulianDay(destLunar.GetJulianDay(), timeZone);
                }
                else if (calendar == CalendarTypes.AlHijri)
                {
                    AlHijriDateTime alHijri = AlHijriDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    AlHijriDateTime nowAlHijri = AlHijriDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    int dateTimeMonths = alHijri.year * 12 + alHijri.month - 1;
                    int nowMonths = nowAlHijri.year * 12 + nowAlHijri.month - 1;
                    int loopsCount = (nowMonths - dateTimeMonths + loopValue - 1) / loopValue;
                    int destDateTimeMonths = dateTimeMonths + loopsCount * loopValue;
                    AlHijriDateTime alHijri2 = alHijri.Clone();
                    alHijri2.year = destDateTimeMonths / 12;
                    alHijri2.month = destDateTimeMonths % 12 + 1;
                    alHijri2.AdjustData();
                    if (alHijri2.EarlierThan(nowAlHijri))
                    {
                        destDateTimeMonths += 1;
                        alHijri.year = destDateTimeMonths / 12;
                        alHijri.month = destDateTimeMonths % 12 + 1;
                        alHijri.AdjustData();
                    }
                    else
                    {
                        alHijri = alHijri2;
                    }
                    destDateTime = MyDateTime.FromJulianDay(alHijri.GetJulianDay(), alHijri.timeZoneDelta);
                }
                else if (calendar == CalendarTypes.Persian)
                {
                    PersianDateTime persian = PersianDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    PersianDateTime nowPersian = PersianDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    int dateTimeMonths = persian.year * 12 + persian.month - 1;
                    int nowMonths = nowPersian.year * 12 + nowPersian.month - 1;
                    int loopsCount = (nowMonths - dateTimeMonths + loopValue - 1) / loopValue;
                    int destDateTimeMonths = dateTimeMonths + loopsCount * loopValue;
                    PersianDateTime persian2 = persian.Clone();
                    persian2.year = destDateTimeMonths / 12;
                    persian2.month = destDateTimeMonths % 12 + 1;
                    persian2.AdjustData();
                    if (persian2.EarlierThan(nowPersian))
                    {
                        destDateTimeMonths += 1;
                        persian.year = destDateTimeMonths / 12;
                        persian.month = destDateTimeMonths % 12 + 1;
                        persian.AdjustData();
                    }
                    else
                    {
                        persian = persian2;
                    }
                    destDateTime = MyDateTime.FromJulianDay(persian.GetJulianDay(), persian.timeZoneDelta);
                }
                else if (calendar == CalendarTypes.Hebrew)
                {
                    int count = 0;
                    HebrewDateTime destHebrew = HebrewDateTime.FromJulianDay(destDateTime.GetJulianDay(), (int)destDateTime.timeZoneDelta);
                    int day = destHebrew.day;
                    HebrewDateTime nowHebrew = HebrewDateTime.FromJulianDay(nowJulian / 86400.0, (int)now.timeZoneDelta);
                    while (count % loopValue != 0 || destHebrew.EarlierThan(nowHebrew))
                    {
                        count++;
                        var nextMonthResult = HebrewDateTime.NextMonth(destHebrew.year, destHebrew.month);
                        int year = nextMonthResult.Item1, month = nextMonthResult.Item2;
                        int nday = Math.Min(day, HebrewDateTime.GetDayCountOfMonth(year, month));
                        destHebrew.year = year;
                        destHebrew.month = month;
                        destHebrew.day = nday;
                    }
                    destDateTime = MyDateTime.FromJulianDay(destHebrew.GetJulianDay(), destHebrew.timeZoneDelta);
                }
                else
                {
                    int dateTimeMonths = dateTime.year * 12 + dateTime.month - 1;
                    int nowMonths = now.year * 12 + now.month - 1;
                    int loopsCount = (nowMonths - dateTimeMonths + loopValue - 1) / loopValue;
                    int destDateTimeMonths = dateTimeMonths + loopsCount * loopValue;
                    MyDateTime destDateTime2 = destDateTime.Clone();
                    destDateTime2.year = destDateTimeMonths / 12;
                    destDateTime2.month = destDateTimeMonths % 12 + 1;
                    destDateTime2.AdjustData();
                    if (destDateTime.EarlierThan(now))
                    {
                        destDateTimeMonths += 1;
                        destDateTime.year = destDateTimeMonths / 12;
                        destDateTime.month = destDateTimeMonths % 12 + 1;
                        destDateTime.AdjustData();
                    }
                    else
                    {
                        destDateTime = destDateTime2;
                    }
                }
            }
            destDateTime.AdjustData();
            destJulian = destDateTime.GetJulianSecond();
            long loopSeconds = -1;
            if (loopType == LoopTypes.Days)
            {
                loopSeconds = loopValue * 86400;
            }
            else if (loopType == LoopTypes.Hours)
            {
                loopSeconds = loopValue * 3600;
            }
            else if (loopType == LoopTypes.Minutes)
            {
                loopSeconds = loopValue * 60;
            }
            else if (loopType == LoopTypes.Seconds)
            {
                loopSeconds = loopValue;
            }
            if (loopSeconds != -1)
            {
                long loopsCount = (nowJulian - destJulian + loopSeconds - 1) / loopSeconds;
                destJulian += loopsCount * loopSeconds;
            }
            return destJulian;
        }

        public long GetDestinationJulian(MyDateTime now, long nowJulian)
        {
            if (loopType != LoopTypes.None && dateTime.EarlierThan(now))
            {
                return GetLoopDestJulian(now, nowJulian);
            }
            else
            {
                return dateTime.GetJulianSecond();
            }
        }

        public static long displayRangeStart = 199190664000L; // 1600/1/1 0:00 UTC
        public static long displayRangeEnd = 464268974400L; // 9999/12/31 0:00 UTC

        public long GetDelta(MyDateTime now, long nowJulian)
        {
            return GetDestinationJulian(now, nowJulian) - nowJulian;
        }
        
        public DateTime? GetDestinationDateTime(MyDateTime now, long nowJulian)
        {
            return GetDestinationDateTime(GetDestinationJulian(now, nowJulian));
        }

        internal static DateTime? GetDestinationDateTime(long destinationJulian)
        {
            if (destinationJulian < displayRangeStart || destinationJulian > displayRangeEnd)
            {
                return null;
            }
            DateTime destDateTime = new DateTime(1600, 1, 1, 0, 0, 0);
            long timeDelta = destinationJulian - displayRangeStart;
            destDateTime = destDateTime.AddSeconds(timeDelta).ToLocalTime();
            return destDateTime;
        }
    }
}
