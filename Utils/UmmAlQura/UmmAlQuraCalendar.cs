using System;
using System.Collections.Generic;

namespace DaysCounter2.Utils.UmmAlQura
{
    /// <summary>Computes the Saudi civil calendar from astronomical rules.</summary>
    /// <remarks>
    /// Rule history: https://astronomycenter.net/sau.html?l=en and
    /// https://webspace.science.uu.nl/~gent0113/islam/ummalqura_rules.htm.
    /// The historic rules and far-date continuation provide estimates of civil month
    /// beginnings. Observational or administrative adjustments are not modeled.
    /// </remarks>
    internal static class UmmAlQuraCalendar
    {
        private const double MeccaLatitude = 21.4225;
        private const double MeccaLongitude = 39.8262;
        private const double MeccaUtcOffsetDays = 3.0 / 24;

        // Meeus lunation 27 names Muharram 1423, whose civil day 1 was 2002-03-15.
        private const int ReferenceYear = 1423;
        private const long ReferenceLunation = 27;
        private const long ModernStartDay = 2452349;
        private const long MoonsetOnlyStartLunation = ReferenceLunation - 36;
        private const long MidnightRuleStartLunation = ReferenceLunation + (1392 - ReferenceYear) * 12 + 1;
        private const long MoonsetOnlyStartDay = 2451286; // 1420-01-01, 1999-04-17

        // The series are approximations of physical orbits. Outside this broad interval
        // (~7700 BCE to 11700 CE), continue with mean lunations anchored to its endpoints.
        private const long FirstAstronomicalLunation = -120_000;
        private const long LastAstronomicalLunation = 120_000;

        private const long FirstRepresentableLunation = ((long)int.MinValue - ReferenceYear) * 12 + ReferenceLunation;
        private const long LastRepresentableLunation = ((long)int.MaxValue - ReferenceYear) * 12 + 11 + ReferenceLunation;

        private static readonly object MonthStartsLock = new();
        private static readonly List<long> EarlyStarts = [MidnightRuleStart(MidnightRuleStartLunation)];
        private static readonly List<long> MoonsetOnlyStarts = [MoonsetOnlyStartDay];
        private static readonly List<long> ModernStarts = [ModernStartDay];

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

            if (lunation >= MidnightRuleStartLunation && lunation < MoonsetOnlyStartLunation)
            {
                return MidnightRuleStart(lunation);
            }

            lock (MonthStartsLock)
            {
                if (lunation < MidnightRuleStartLunation)
                {
                    return GetEarlyStart(lunation);
                }

                return lunation < ReferenceLunation
                    ? GetForwardStart(MoonsetOnlyStarts, MoonsetOnlyStartLunation, lunation, moonsetOnly: true)
                    : GetForwardStart(ModernStarts, ReferenceLunation, lunation, moonsetOnly: false);
            }
        }

        internal static long FindLunation(long civilDay)
        {
            double estimate = Math.Floor((civilDay - (double)ModernStartDay) / Astronomy.MSM) + ReferenceLunation;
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

        private static long GetForwardStart(List<long> starts, long firstLunation, long targetLunation, bool moonsetOnly)
        {
            int index = (int)(targetLunation - firstLunation);
            while (starts.Count <= index)
            {
                long lunation = firstLunation + starts.Count;
                long previousStart = starts[^1];

                // Check at sunset on civil day 29 of the month that is ending.
                double? conjunction = moonsetOnly ? null : NewMoonUt(lunation);
                bool shortMonth = PassesSunsetRule(previousStart + 28, conjunction);
                long start = previousStart + (shortMonth ? 29 : 30);

                if (moonsetOnly)
                {
                    // Join the published boundary even if a near-horizon event changes the estimate.
                    long monthsLeft = ReferenceLunation - lunation;
                    start = Math.Clamp(start, ModernStartDay - 30 * monthsLeft, ModernStartDay - 29 * monthsLeft);
                }

                starts.Add(start);
            }

            return starts[index];
        }

        private static long GetEarlyStart(long targetLunation)
        {
            // The early calendar did not consistently follow one known rule.
            // Back-project the modern rule and join the first known rule era.
            int index = (int)(MidnightRuleStartLunation - targetLunation);
            while (EarlyStarts.Count <= index)
            {
                long lunation = MidnightRuleStartLunation - EarlyStarts.Count;
                double conjunction = NewMoonUt(lunation);
                long conjunctionDay = (long)Math.Floor(conjunction + 0.5 + MeccaUtcOffsetDays);
                long predictedStart = conjunctionDay + (PassesSunsetRule(conjunctionDay, conjunction) ? 1 : 2);

                long followingStart = EarlyStarts[^1];
                EarlyStarts.Add(Math.Clamp(predictedStart, followingStart - 30, followingStart - 29));
            }

            return EarlyStarts[index];
        }

        private static bool PassesSunsetRule(long civilDay, double? conjunction)
        {
            double sunset = Astronomy.GetSunset(civilDay - 0.5, MeccaLatitude, MeccaLongitude);
            return (conjunction is null || conjunction.Value < sunset)
                && Astronomy.IsMoonAboveHorizon(sunset, MeccaLatitude, MeccaLongitude);
        }

        // From the rule-era boundary in March 1972 until 1420 AH, day 1 is the
        // civil date after the UTC date of conjunction.
        private static long MidnightRuleStart(long lunation)
        {
            return (long)Math.Floor(NewMoonUt(lunation) + 0.5) + 1;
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
