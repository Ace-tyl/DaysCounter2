using System;
using System.Collections.Concurrent;

namespace DaysCounter2.Utils
{
    internal class SolarTerm
    {
        // Mean solar terms of specific years
        private static readonly ConcurrentDictionary<int, double[]> mstCache = new();

        // Get adjusted solar terms by Delta T and Perturbation from Vernal Equinox
        public static double[] AdjustedSolarTerms(int year, int start = 0, int end = 27)
        {
            double[] mst = mstCache.GetOrAdd(year, Astronomy.MeanSolarTerms);

            double[] jieqi = new double[mst.Length]; // Length is 28
            for (int i = 0; i < 28; i++)
            {
                if (i < start || i > end)
                {
                    continue;
                }
                double jd = mst[i];
                double perturbation = Astronomy.Perturbation(jd);
                double deltaT = Astronomy.DeltaTDays(year, (i + 1) / 2 + 3);
                jieqi[i] = jd + perturbation - deltaT;
            }
            return jieqi;
        }

        // Last year solar terms from Winter Solstice (index from 18 to 23)
        public static double[] LastYearSolarTerms(int year)
        {
            return AdjustedSolarTerms(year - 1, 18, 23);
        }
    }
}
