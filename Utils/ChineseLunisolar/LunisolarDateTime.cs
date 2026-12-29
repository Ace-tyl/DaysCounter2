using System;
using System.Collections.Concurrent;

namespace DaysCounter2.Utils.ChineseLunisolar
{
    internal class LunisolarDateTime : IFormattable
    {
        // Month value: 1~12 indicats ordinary month, 101~112 indicates leap month
        public int year, month, day, hour, minute, second;
        public readonly int timeZoneDelta;

        public override string ToString() => ToString(null, null);
        public string ToString(string? format) => ToString(format, null);
        public string ToString(IFormatProvider? provider) => ToString(null, provider);
        public string ToString(string? format, IFormatProvider? provider) =>
            CalendarDateFormatter.For(provider, DisplayCalendarTypes.ChineseLunisolar)
                .Format(new CalendarDate(year, month, day, (long)Math.Floor(GetJulianDay() * 86400), timeZoneDelta), format);

        public LunisolarDateTime(int year, int month, int day, int hour = 0, int minute = 0, int second = 0,
            int? timeZoneDelta = null)
        {
            this.year = year;
            this.month = month;
            this.day = day;
            this.hour = hour;
            this.minute = minute;
            this.second = second;
            this.timeZoneDelta = timeZoneDelta ?? (int)TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes;
            if (this.month == 0)
            {
                this.month = 100 + GetLeapMonth(year);
            }
        }

        const int ChineseCalendarTimeZoneMinutes = 480;
        const double ChineseTimeOffset = ChineseCalendarTimeZoneMinutes / 1440.0;

        // Get 17 zhongqis from Winter Solstice
        static double[] ZhongqiSinceWinterSolstice(int year)
        {
            double[] zhongqi = new double[17];
            var lastYearSt = SolarTerm.LastYearSolarTerms(year);

            // 3 items: Winter Solstice, Great Cold, Rain Water
            for (int i = 18; i < 24; i += 2)
            {
                zhongqi[(i - 18) / 2] = lastYearSt[i] + ChineseTimeOffset;
            }

            var st = SolarTerm.AdjustedSolarTerms(year);

            // 13 items
            for (int i = 0; i < 28; i += 2)
            {
                zhongqi[i / 2 + 3] = st[i] + ChineseTimeOffset;
            }

            return zhongqi;
        }

        // Get 17 new moon points from previous 11th month
        static double[] NewMoonPointsSinceMonth11(int year, double winterSolstice)
        {
            double[] newMoonPoints = new double[21];
            static int NovemberLunation(int y) => Astronomy.ReferenceLunarMonthNumber(
                new MyDateTime(y, 11, 1, timeZoneDelta: ChineseCalendarTimeZoneMinutes).GetJulianDay());
            int kn = NovemberLunation(year - 1);
            int next = NovemberLunation(year);

            // Get 21 new moon points
            for (int i = 0; i < 21; i++)
            {
                int k = kn + i;
                newMoonPoints[i] = Astronomy.TrueNewMoon(k) + ChineseTimeOffset;
                // Adjacent tables overlap. Use the same delta T for the same moon,
                // or a near-midnight conjunction can land on two different dates.
                newMoonPoints[i] -= k >= next ? Astronomy.DeltaTDays(year + 1, k - next - 1)
                    : Astronomy.DeltaTDays(year, i - 1);
            }

            int begin = 0;
            for (int i = 0; i < 20; i++)
            {
                if (Math.Floor(newMoonPoints[i] + 0.5) > Math.Floor(winterSolstice + 0.5))
                {
                    // The first new moon point after Winter Solstice
                    begin = i;
                    break;
                }
            }

            double[] result = new double[17];
            for (int i = 0; i < 17; i++)
            {
                result[i] = newMoonPoints[begin - 1 + i];
            }
            return result;
        }

        // Find leap month in codes since previous month 11
        // Returns month index + 2 (1 and 2 indicates previous month 11, 12)
        // Returns 0 if no leap month found
        static int LeapMonthPos(int[] monthCodes)
        {
            int leap = 0;
            for (int i = 1; i <= 15; i++)
            {
                if (monthCodes[i] > 100)
                {
                    leap = monthCodes[i] - 100;
                    break;
                }
            }
            return leap;
        }

        public static int GetLeapMonth(int year)
        {
            if (HistoricalLunisolarTable.ContainsYear(year))
                return HistoricalLunisolarTable.LeapMonth(year);

            return Math.Max(0, LeapMonthPos(LunarMonthInfo(year).Item3) - 2);
        }

        public static Tuple<int, int> NextMonth(int year, int month)
        {
            int leap = GetLeapMonth(year);
            int nmonth = month + 1;
            if (month > 100)
            {
                nmonth = month - 100 + 1;
            }
            if (leap == month)
            {
                nmonth = month + 100;
            }
            if (nmonth == 13)
            {
                year++;
                nmonth = 1;
            }
            return new(year, nmonth);
        }

        // Updating the clock or another event in the same year reuses the whole table.
        private static readonly ConcurrentDictionary<int, Tuple<double[], double[], int[]>> YearTables = new();

        static Tuple<double[], double[], int[]> LunarMonthInfo(int year) =>
            YearTables.GetOrAdd(year, CalculateMonths);

        // Lunar Month Information
        // Item1: 17 Zhongqis from previous Winter Solstice
        // Item2: 17 New Moon Points from previous 11th month
        // Item3: Moon codes, larger than 100 indecates leap month
        static Tuple<double[], double[], int[]> CalculateMonths(int year)
        {
            int[] monthCodes = new int[17];
            double[] zhongqis = ZhongqiSinceWinterSolstice(year);
            double[] newMoons = NewMoonPointsSinceMonth11(year, zhongqis[0]);

            int flag = 0; // Have met leap month?
            if (Math.Floor(zhongqis[12] + 0.5) >= Math.Floor(newMoons[13] + 0.5))
            {
                // The 13th zhongqi is later than the 14th new moon
                // A leap month is required
                // The first month without zhongqi is leap month
                monthCodes[0] = 1;
                for (int i = 1; i <= 14; i++)
                {
                    // First month without zhongqi
                    if (Math.Floor(newMoons[i] + 0.5) > Math.Floor(zhongqis[i - 1 - flag] + 0.5)
                        && Math.Floor(newMoons[i + 1] + 0.5) <= Math.Floor(zhongqis[i - flag] + 0.5))
                    {
                        monthCodes[i] = i + 100;
                        flag = 1;
                    }
                    else
                    {
                        monthCodes[i] = i - flag + 1;
                    }
                }
            }
            else
            {
                // No leap month until month 11
                for (int i = 0; i <= 12; i++)
                {
                    monthCodes[i] = i + 1;
                }
                // Leap month may occur after month 11
                for (int i = 13; i <= 14; i++)
                {
                    if (Math.Floor(newMoons[i] + 0.5) > Math.Floor(zhongqis[i - 1 - flag] + 0.5)
                        && Math.Floor(newMoons[i + 1] + 0.5) <= Math.Floor(zhongqis[i - flag] + 0.5))
                    {
                        monthCodes[i] = i + 100;
                        flag = 1;
                    }
                    else
                    {
                        monthCodes[i] = i - flag + 1;
                    }
                }
            }
            return new(zhongqis, newMoons, monthCodes);
        }

        public static int GetDayCountOfMonth(int year, int month) => MonthInfo(year, month).Days;

        // Convert editor input (0) or a leap month code (101..112) to the
        // chronological position within the year. Both calendars use this order.
        private static int MonthIndex(int month, int leap)
        {
            if (leap != 0 && (month == 0 || month == 100 + leap)) return leap;
            if (month is < 1 or > 12) throw new IndexOutOfRangeException("Invalid lunisolar month");
            return leap != 0 && month > leap ? month : month - 1;
        }

        private static (int Start, int Days) MonthInfo(int year, int month)
        {
            if (HistoricalLunisolarTable.ContainsYear(year))
            {
                int leap = HistoricalLunisolarTable.LeapMonth(year);
                return HistoricalLunisolarTable.Month(year, MonthIndex(month, leap));
            }

            // Astronomical tables start two months before New Year, plus
            // any intercalary month belonging to the preceding year.
            var (_, moons, codes) = LunarMonthInfo(year);
            int position = LeapMonthPos(codes);
            int first = position is 1 or 2 ? 3 : 2;
            int index = first + MonthIndex(month, Math.Max(0, position - 2));
            int start = (int)Math.Floor(moons[index] + 0.5);
            return (start, (int)Math.Floor(moons[index + 1] + 0.5) - start);
        }

        public bool IsValidData()
        {
            if (year < -4713) return false;
            try
            {
                return IsValidData(GetDayCountOfMonth(year, month));
            }
            catch (IndexOutOfRangeException)
            {
                return false;
            }
        }

        private bool IsValidData(int daysInMonth)
        {
            if (year < -4713 || (year == -4713 && month < 10) || (year == -4713 && month == 10 && day < 22))
            {
                return false;
            }
            if (day < 1 || day > daysInMonth) return false;
            if (hour < 0 || hour > 23)
            {
                // Invalid hour value
                return false;
            }
            if (minute < 0 || minute > 59)
            {
                // Invalid minute value
                return false;
            }
            if (second < 0 || second > 59)
            {
                // Invalid second value
                return false;
            }
            return true;
        }

        // Convert from LunisolarDateTime to Julian Day
        public double GetJulianDay()
        {
            var (start, days) = MonthInfo(year, month);
            if (!IsValidData(days))
                throw new IndexOutOfRangeException("Invalid datetime");

            double jd = start + day - 1;
            jd += ((hour - 12) * 3600 + minute * 60 + second + 0.5) / 86400.0;
            // The month starts already use Chinese calendar day labels. The
            // event's clock time and UTC offset determine its actual instant.
            jd -= timeZoneDelta / 1440.0;
            return jd;
        }

        // Convert from Julian Day to LunisolarDateTime
        public static LunisolarDateTime FromJulianDay(double jd, int timeZoneDelta)
        {
            MyDateTime localTime = MyDateTime.FromJulianDay(jd, timeZoneDelta);
            int njd = (int)Math.Floor(jd + 0.5 + timeZoneDelta / 1440.0);
            var date = HistoricalLunisolarTable.ContainsDay(njd)
                ? HistoricalLunisolarTable.FromDay(njd)
                : AstronomicalDate(localTime.year, njd);
            return new LunisolarDateTime(date.Year, date.Month, date.Day,
                localTime.hour, localTime.minute, localTime.second, timeZoneDelta);
        }

        // The pre-table calendar used this calculation for all civil dates.
        internal static (int Year, int Month, int Day) AstronomicalDate(int year, int njd)
        {
            var lunarMonthInfo = LunarMonthInfo(year);
            double[] newMoons = lunarMonthInfo.Item2;
            int[] monthCodes = lunarMonthInfo.Item3;
            bool previous = false;
            if (njd < Math.Floor(newMoons[0] + 0.5))
            {
                previous = true;
                lunarMonthInfo = LunarMonthInfo(year - 1);
                newMoons = lunarMonthInfo.Item2;
                monthCodes = lunarMonthInfo.Item3;
            }
            int monthIndex = 0;
            for (int i = 0; i <= 15; i++)
            {
                if (njd >= Math.Floor(newMoons[i] + 0.5) && njd < Math.Floor(newMoons[i + 1] + 0.5))
                {
                    monthIndex = i;
                    break;
                }
            }
            if (monthCodes[monthIndex] % 100 < 3 || previous)
            {
                year--;
            }
            int month = (monthCodes[monthIndex] % 100 + 9) % 12 + 1;
            if (monthCodes[monthIndex] > 100)
            {
                // Leap month
                month += 100;
            }
            int day = njd - (int)Math.Floor(newMoons[monthIndex] + 0.5) + 1;
            return (year, month, day);
        }

        public bool EarlierThan(LunisolarDateTime another)
        {
            return GetJulianDay() < another.GetJulianDay();
        }
    }
}
