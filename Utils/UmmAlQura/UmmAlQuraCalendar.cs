using System;
using System.Collections.Generic;
using System.Globalization;

namespace DaysCounter2.Utils.UmmAlQura
{
    /// <summary>Uses the Saudi civil calendar's published table and projects beyond it.</summary>
    /// <remarks>
    /// Rule history: https://astronomycenter.net/sau.html?l=en and
    /// https://webspace.science.uu.nl/~gent0113/islam/ummalqura_rules.htm.
    /// Outside the published table, month beginnings are estimated from the modern
    /// astronomical rule. The far-date continuation uses mean lunations.
    /// </remarks>
    internal static class UmmAlQuraCalendar
    {
        private const double MeccaLatitude = 21.4225;
        private const double MeccaLongitude = 39.8262;
        private const double MeccaUtcOffsetDays = 3.0 / 24;

        // Meeus lunation 27 names Muharram 1423.
        private const int ReferenceYear = 1423;
        private const long ReferenceLunation = 27;
        private const long ReferenceDay = 2452349; // 1423-01-01, 2002-03-15
        private const long GregorianEpochDay = 1721426; // 0001-01-01, proleptic Gregorian

        // The series are approximations of physical orbits. Outside this broad interval
        // (~7700 BCE to 11700 CE), continue with mean lunations anchored to its endpoints.
        private const long FirstAstronomicalLunation = -120_000;
        private const long LastAstronomicalLunation = 120_000;

        private const long FirstRepresentableLunation = ((long)int.MinValue - ReferenceYear) * 12 + ReferenceLunation;
        private const long LastRepresentableLunation = ((long)int.MaxValue - ReferenceYear) * 12 + 11 + ReferenceLunation;

        private static readonly UmAlQuraCalendar PublishedCalendar = new();
        private static readonly long FirstPublishedLunation = GetPublishedLunation(PublishedCalendar.MinSupportedDateTime);
        private static readonly long LastPublishedLunation = GetPublishedLunation(PublishedCalendar.MaxSupportedDateTime);
        private static readonly long FirstPublishedDay = GregorianDay(PublishedCalendar.MinSupportedDateTime);
        private static readonly long DayAfterPublishedTable = GregorianDay(PublishedCalendar.MaxSupportedDateTime) + 1;

        private static readonly object MonthStartsLock = new();
        private static readonly List<long> EarlyStarts = [FirstPublishedDay];
        private static readonly List<long> FutureStarts = [DayAfterPublishedTable];

        private static long GetPublishedLunation(DateTime date)
        {
            return ToLunation(PublishedCalendar.GetYear(date), PublishedCalendar.GetMonth(date));
        }

        private static long GregorianDay(DateTime date) => GregorianEpochDay + date.Ticks / TimeSpan.TicksPerDay;

        internal static long ToLunation(int year, int month)
        {
            if (month is < 1 or > 12)
            {
                throw new ArgumentOutOfRangeException(nameof(month));
            }

            return ((long)year - ReferenceYear) * 12 + month - 1 + ReferenceLunation;
        }

        internal static (int Year, int Month) GetYearAndMonth(long lunation)
        {
            long years = Math.DivRem(lunation - ReferenceLunation, 12, out long month);
            if (month < 0)
            {
                years--;
                month += 12;
            }

            return (checked((int)(ReferenceYear + years)), (int)month + 1);
        }

        /// <summary>The first civil day of the month, expressed as an integer Julian day number.</summary>
        internal static long GetMonthStart(long lunation)
        {
            if (lunation < FirstAstronomicalLunation)
            {
                return Extrapolate(FirstAstronomicalLunation, GetMonthStart(FirstAstronomicalLunation), lunation);
            }

            if (lunation > LastAstronomicalLunation)
            {
                return Extrapolate(LastAstronomicalLunation, GetMonthStart(LastAstronomicalLunation), lunation);
            }

            if (lunation >= FirstPublishedLunation && lunation <= LastPublishedLunation)
            {
                var (year, month) = GetYearAndMonth(lunation);
                return GregorianDay(PublishedCalendar.ToDateTime(year, month, 1, 0, 0, 0, 0));
            }

            lock (MonthStartsLock)
            {
                return lunation < FirstPublishedLunation ? GetEarlyStart(lunation) : GetFutureStart(lunation);
            }
        }

        internal static long FindLunation(long civilDay)
        {
            double estimate = Math.Floor((civilDay - (double)ReferenceDay) / Astronomy.MSM) + ReferenceLunation;
            long lunation = (long)Math.Clamp(estimate, FirstRepresentableLunation, LastRepresentableLunation);
            while (lunation > FirstRepresentableLunation && civilDay < GetMonthStart(lunation))
            {
                lunation--;
            }

            while (lunation < LastRepresentableLunation && civilDay >= GetMonthStart(lunation + 1))
            {
                lunation++;
            }

            if (civilDay < GetMonthStart(lunation) || civilDay >= GetMonthStart(lunation + 1))
            {
                throw new ArgumentOutOfRangeException(nameof(civilDay));
            }

            return lunation;
        }

        private static long GetFutureStart(long targetLunation)
        {
            long firstLunation = LastPublishedLunation + 1;
            int index = (int)(targetLunation - firstLunation);
            while (FutureStarts.Count <= index)
            {
                long lunation = firstLunation + FutureStarts.Count;
                long previousStart = FutureStarts[^1];

                // Check at sunset on civil day 29 of the month that is ending.
                bool shortMonth = PassesSunsetRule(previousStart + 28, NewMoonUt(lunation));
                FutureStarts.Add(previousStart + (shortMonth ? 29 : 30));
            }

            return FutureStarts[index];
        }

        private static long GetEarlyStart(long targetLunation)
        {
            // Back-project the modern rule, anchored to the first published month.
            int index = (int)(FirstPublishedLunation - targetLunation);
            while (EarlyStarts.Count <= index)
            {
                long lunation = FirstPublishedLunation - EarlyStarts.Count;
                double conjunction = NewMoonUt(lunation);
                long conjunctionDay = (long)Math.Floor(conjunction + 0.5 + MeccaUtcOffsetDays);
                long predictedStart = conjunctionDay + (PassesSunsetRule(conjunctionDay, conjunction) ? 1 : 2);

                long followingStart = EarlyStarts[^1];
                EarlyStarts.Add(Math.Clamp(predictedStart, followingStart - 30, followingStart - 29));
            }

            return EarlyStarts[index];
        }

        private static bool PassesSunsetRule(long civilDay, double conjunction)
        {
            double sunset = Astronomy.GetSunset(civilDay - 0.5, MeccaLatitude, MeccaLongitude);
            return conjunction < sunset
                && Astronomy.IsMoonAboveHorizon(sunset, MeccaLatitude, MeccaLongitude);
        }

        private static double NewMoonUt(long lunation)
        {
            double conjunctionTt = Astronomy.TrueNewMoon(lunation);
            return conjunctionTt - Astronomy.DeltaTDays(conjunctionTt);
        }

        private static long Extrapolate(long anchorLunation, long anchorDay, long lunation)
        {
            return anchorDay + (long)Math.Floor((lunation - anchorLunation) * Astronomy.MSM + 0.5);
        }
    }
}
