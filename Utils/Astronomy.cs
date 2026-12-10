using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DaysCounter2.Utils.ChineseLunisolar;

namespace DaysCounter2.Utils
{
    internal class Astronomy
    {
        // Mean length of synodic month
        public const double MSM = 29.530588853;

        // Benchmark New Moon: Jan 6, 2000 14:20:37
        public const double BNM = 2451550.0976504628;

        // Delta time between Earth time and UTC
        public static double DeltaTSeconds(double year, double month)
        {
            // Reference: https://eclipse.gsfc.nasa.gov/SEhelp/deltatpoly2004.html

            double y = year + (month - 0.5) / 12;
            double dt;

            if (year < -500)
            {
                double u = (y - 1820) / 100;
                dt = -20 + 32 * u * u;
            }
            else if (year < 500)
            {
                double u = y / 100;
                dt = 10583.6 - 1014.41 * u
                    + 33.78311 * u * u
                    - 5.952053 * u * u * u
                    - 0.1798452 * u * u * u * u
                    + 0.022174192 * u * u * u * u * u
                    + 0.0090316521 * u * u * u * u * u * u;
            }
            else if (year < 1600)
            {
                double u = (y - 1000) / 100;
                dt = 1574.2 - 556.01 * u
                    + 71.23472 * u * u
                    + 0.319781 * u * u * u
                    - 0.8503463 * u * u * u * u
                    - 0.005050998 * u * u * u * u * u
                    + 0.0083572073 * u * u * u * u * u * u;
            }
            else if (year < 1700)
            {
                double t = y - 1600;
                dt = 120 - 0.9808 * t
                    - 0.01532 * t * t
                    + t * t * t / 7129;
            }
            else if (year < 1800)
            {
                double t = y - 1700;
                dt = 8.83 + 0.1603 * t
                    - 0.0059285 * t * t
                    + 0.00013336 * t * t * t
                    - t * t * t * t / 1174000;
            }
            else if (year < 1860)
            {
                double t = y - 1800;
                dt = 13.72 - 0.332447 * t
                    + 0.0068612 * t * t
                    + 0.0041116 * t * t * t
                    - 0.00037436 * t * t * t * t
                    + 0.0000121272 * t * t * t * t * t
                    - 0.0000001699 * t * t * t * t * t * t
                    + 0.000000000875 * t * t * t * t * t * t * t;
            }
            else if (year < 1900)
            {
                double t = y - 1860;
                dt = 7.62 + 0.5737 * t
                    - 0.251754 * t * t
                    + 0.01680668 * t * t * t
                    - 0.0004473624 * t * t * t * t
                    + t * t * t * t * t / 233174;
            }
            else if (year < 1920)
            {
                double t = y - 1900;
                dt = -2.79 + 1.494119 * t
                    - 0.0598939 * t * t
                    + 0.0061966 * t * t * t
                    - 0.000197 * t * t * t * t;
            }
            else if (year < 1941)
            {
                double t = y - 1920;
                dt = 21.2 + 0.84493 * t
                    - 0.0761 * t * t
                    + 0.0020936 * t * t * t;
            }
            else if (year < 1961)
            {
                double t = y - 1950;
                dt = 29.07 + 0.407 * t
                    - t * t / 233
                    + t * t * t / 2547;
            }
            else if (year < 1986)
            {
                double t = y - 1975;
                dt = 45.45 + 1.067 * t
                    - t * t / 260
                    - t * t * t / 718;
            }
            else if (year < 2005)
            {
                double t = y - 2000;
                dt = 63.86
                    + 0.3345 * t
                    - 0.060374 * t * t
                    + 0.0017275 * t * t * t
                    + 0.000651814 * t * t * t * t
                    + 0.00002373599 * t * t * t * t * t;
            }
            else if (year < 2050)
            {
                double t = y - 2000;
                dt = 62.92 + 0.32217 * t
                    + 0.005589 * t * t;
            }
            else if (year < 2150)
            {
                double u = (y - 1820) / 100;
                dt = -20 + 32 * u * u
                    - 0.5628 * (2150 - y);
            }
            else
            {
                double u = (y - 1820) / 100;
                dt = -20 + 32 * u * u;
            }

            // All values of ΔT based on Morrison and Stephenson [2004] assume a value for the Moon's secular acceleration of -26 arcsec/cy^2.
            // However, the ELP-2000/82 lunar ephemeris employed in the Canon uses a slightly different value of -25.858 arcsec/cy^2.
            // Thus, a small correction "c" must be added to the values derived from the polynomial expressions for ΔT before they can be used in the Canon
            // Since the values of ΔT for the interval 1955 to 2005 were derived independent of any lunar ephemeris, no correction is needed for this period.
            if (year < 1955 || year >= 2005)
            {
                double c = -0.000012932 * (y - 1955) * (y - 1955);
                dt += c;
            }

            return dt;
        }

        public static double DeltaTDays(double year, double month)
        {
            return DeltaTSeconds(year, month) / 86400;
        }

        // Calculate the perturbation of Earth by other planets given specified Julian day jd
        public static double Perturbation(double jd)
        {
            // Reference: Jean Meeus. Astronomical Algorithms. 1991. Page 177

            int[] A = [485, 203, 199, 182, 156, 136, 77, 74, 70, 58, 52, 50, 45, 44, 29, 18, 17, 16, 14, 12, 12, 12, 9, 8];
            double[] B = [324.96, 337.23, 342.08, 27.85, 73.14, 171.52, 222.54, 296.72, 243.58, 119.81, 297.17, 21.02, 247.54,
                325.15,60.93, 155.12, 288.79, 198.04, 199.76, 95.39, 287.11, 320.81, 227.73, 15.45];
            double[] C = [1934.136, 32964.467, 20.186, 445267.112, 45036.886, 22518.443, 65928.934, 3034.906, 9037.513,
                33718.147, 150.678, 2281.226, 29929.562, 31555.956, 4443.417, 67555.328, 4562.452, 62894.029, 31436.921,
                14577.848, 31931.756, 34777.259, 1222.114, 16859.074];

            double T = Julian.JulianCentury(jd);

            double s = 0;
            for (int k = 0; k <= 23; k++)
            {
                s += A[k] * Math.Cos(Mathematics.Deg2Rad(B[k] + C[k] * T));
            }

            double W = Mathematics.Deg2Rad(35999.373 * T - 2.47);
            double l = 1 + 0.0334 * Math.Cos(W) + 0.0007 * Math.Cos(2 * W);
            return 0.00001 * s / l;
        }

        // Calculate the JD of Vernal Equinox (春分) in specific year
        public static double VernalEquinox(int year)
        {
            // Reference: Jean Meeus. Astronomical Algorithms. 1991. Page 177

            if (year >= 1000 && year <= 3000)
            {
                double m = (year - 2000) / 1000.0;
                return 2451623.80984 + 365242.37404 * m + 0.05169 * m * m - 0.00411 * m * m * m - 0.00057 * m * m * m * m;
            }
            else
            {
                double m = year / 1000.0;
                return 1721139.29189 + 365242.1374 * m + 0.06134 * m * m + 0.00111 * m * m * m - 0.00071 * m * m * m * m;
            }
        }

        // Calculate the length of tropical year of specific year
        public static double TropicalYearDays(int year)
        {
            return VernalEquinox(year + 1) - VernalEquinox(year);
        }

        // 24 solar terms of specific year
        // To cover a whole year, 4 more solar terms are fetched
        public static double[] MeanSolarTerms(int year)
        {
            // Vernal Equinox jd
            double ve = VernalEquinox(year);

            // Tropical year length
            double ty = VernalEquinox(year + 1) - ve;

            double ath = Math.PI / 12;

            double T = Julian.JulianThousandYear(ve);
            double e = 0.0167086342 - 0.0004203654 * T
                - 0.0000126734 * T * T
                + 0.0000001444 * T * T * T
                - 0.0000000002 * T * T * T * T
                + 0.0000000003 * T * T * T * T * T;

            double TT = year / 1000.0;
            // The angle between the vernal equinox and the perihelion (degree)
            double d = 111.25586939 - 17.0119934518333 * TT
                - 0.044091890166673 * TT * TT
                - 4.37356166661345E-04 * TT * TT * TT
                + 8.16716666602386E-06 * TT * TT * TT * TT;
            double rvp = Mathematics.Deg2Rad(d);

            double[] peri = new double[28];
            for (int i = 0; i < 28; i++)
            {
                int flag = 0;
                double th = ath * i + rvp;
                if (th > Math.PI && th <= 3 * Math.PI)
                {
                    th = 2 * Math.PI - th;
                    flag = 1;
                }
                if (th > 3 * Math.PI)
                {
                    th = 4 * Math.PI - th;
                    flag = 2;
                }

                double f1 = 2 * Math.Atan(Math.Sqrt((1 - e) / (1 + e)) * Math.Tan(th / 2));
                double f2 = e * Math.Sqrt(1 - e * e) * Math.Sin(th) / (1 + e * Math.Cos(th));
                double f = (f1 - f2) * ty / 2 / Math.PI;
                if (flag == 1)
                {
                    f = ty - f;
                }
                if (flag == 2)
                {
                    f = 2 * ty - f;
                }
                peri[i] = f;
            }

            double[] mst = new double[28];
            for (int i = 0; i < 28; i++)
            {
                mst[i] = ve + peri[i] - peri[0];
            }
            return mst;
        }

        // True new moon jd
        public static double TrueNewMoon(double k)
        {
            double nme = BNM + MSM * k;

            double t = Julian.JulianCentury(nme);
            double t2 = t * t;
            double t3 = t * t * t;
            double t4 = t * t * t * t;

            // mean time of phase
            double mnm = nme + 0.0001337 * t2 - 0.00000015 * t3 + 0.00000000073 * t4;

            // Sun's mean anomaly
            double m = 2.5534 + 29.10535669 * k - 0.0000218 * t2 - 0.00000011 * t3;

            // Moon's mean anomaly
            double ms = 201.5643 + 385.81693528 * k + 0.0107438 * t2 + 0.00001239 * t3 - 0.000000058 * t4;

            // Moon's argument of latitude
            double f = 160.7108 + 390.67050274 * k - 0.0016341 * t2 - 0.00000227 * t3 + 0.000000011 * t4;

            // Longitude of the ascending node of the lunar orbit
            double omega = 124.7746 - 1.5637558 * k + 0.0020691 * t2 + 0.00000215 * t3;

            double e = 1 - 0.002516 * t - 0.0000074 * t2;

            double apt1 = -0.4072 * Math.Sin(Math.PI / 180 * ms);
            apt1 += 0.17241 * e * Math.Sin(Math.PI / 180 * m);
            apt1 += 0.01608 * Math.Sin(Math.PI / 180 * 2 * ms);
            apt1 += 0.01039 * Math.Sin(Math.PI / 180 * 2 * f);
            apt1 += 0.00739 * e * Math.Sin(Math.PI / 180 * (ms - m));
            apt1 -= 0.00514 * e * Math.Sin(Math.PI / 180 * (ms + m));
            apt1 += 0.00208 * e * e * Math.Sin(Math.PI / 180 * (2 * m));
            apt1 -= 0.00111 * Math.Sin(Math.PI / 180 * (ms - 2 * f));
            apt1 -= 0.00057 * Math.Sin(Math.PI / 180 * (ms + 2 * f));
            apt1 += 0.00056 * e * Math.Sin(Math.PI / 180 * (2 * ms + m));
            apt1 -= 0.00042 * Math.Sin(Math.PI / 180 * 3 * ms);
            apt1 += 0.00042 * e * Math.Sin(Math.PI / 180 * (m + 2 * f));
            apt1 += 0.00038 * e * Math.Sin(Math.PI / 180 * (m - 2 * f));
            apt1 -= 0.00024 * e * Math.Sin(Math.PI / 180 * (2 * ms - m));
            apt1 -= 0.00017 * Math.Sin(Math.PI / 180 * omega);
            apt1 -= 0.00007 * Math.Sin(Math.PI / 180 * (ms + 2 * m));
            apt1 += 0.00004 * Math.Sin(Math.PI / 180 * (2 * ms - 2 * f));
            apt1 += 0.00004 * Math.Sin(Math.PI / 180 * (3 * m));
            apt1 += 0.00003 * Math.Sin(Math.PI / 180 * (ms + m - 2 * f));
            apt1 += 0.00003 * Math.Sin(Math.PI / 180 * (2 * ms + 2 * f));
            apt1 -= 0.00003 * Math.Sin(Math.PI / 180 * (ms + m + 2 * f));
            apt1 += 0.00003 * Math.Sin(Math.PI / 180 * (ms - m + 2 * f));
            apt1 -= 0.00002 * Math.Sin(Math.PI / 180 * (ms - m - 2 * f));
            apt1 -= 0.00002 * Math.Sin(Math.PI / 180 * (3 * ms + m));
            apt1 += 0.00002 * Math.Sin(Math.PI / 180 * (4 * ms));

            double apt2 = 0.000325 * Math.Sin(Math.PI / 180 * (299.77 + 0.107408 * k - 0.009173 * t2));
            apt2 += 0.000165 * Math.Sin(Math.PI / 180 * (251.88 + 0.016321 * k));
            apt2 += 0.000164 * Math.Sin(Math.PI / 180 * (251.83 + 26.651886 * k));
            apt2 += 0.000126 * Math.Sin(Math.PI / 180 * (349.42 + 36.412478 * k));
            apt2 += 0.00011 * Math.Sin(Math.PI / 180 * (84.66 + 18.206239 * k));
            apt2 += 0.000062 * Math.Sin(Math.PI / 180 * (141.74 + 53.303771 * k));
            apt2 += 0.00006 * Math.Sin(Math.PI / 180 * (207.14 + 2.453732 * k));
            apt2 += 0.000056 * Math.Sin(Math.PI / 180 * (154.84 + 7.30686 * k));
            apt2 += 0.000047 * Math.Sin(Math.PI / 180 * (34.52 + 27.261239 * k));
            apt2 += 0.000042 * Math.Sin(Math.PI / 180 * (207.19 + 0.121824 * k));
            apt2 += 0.00004 * Math.Sin(Math.PI / 180 * (291.34 + 1.844379 * k));
            apt2 += 0.000037 * Math.Sin(Math.PI / 180 * (161.72 + 24.198154 * k));
            apt2 += 0.000035 * Math.Sin(Math.PI / 180 * (239.56 + 25.513099 * k));
            apt2 += 0.000023 * Math.Sin(Math.PI / 180 * (331.55 + 3.592518 * k));

            return mnm + apt1 + apt2;
        }

        // Mean time of phase
        public static double MeanTimeOfPhase(double k)
        {
            double nme = BNM + k * MSM;
            double t = Julian.JulianCentury(nme);

            return nme + 0.0001337 * t * t - 0.00000015 * t * t * t + 0.00000000073 * t * t * t * t;
        }

        // Reference lunar month number
        public static int ReferenceLunarMonthNumber(double jd)
        {
            return (int)Math.Floor((jd - BNM) / MSM);
        }

        private const double RefractionDegrees = 34.0 / 60;
        private const double EarthEquatorialRadiusKm = 6378.137;
        private const double EarthEccentricitySquared = 0.00669437999014;
        private const double MoonRadiusKm = 1737.4;

        private const int FirstObservedDeltaTYear = 2005;
        private const double SecondsPerDay = 86400;

        // USNO monthly TT−UT1 determinations, sampled each January 1.
        // https://maia.usno.navy.mil/ser7/deltat.data
        private static readonly double[] ObservedDeltaTSeconds =
        [
            64.688, 64.845, 65.146, 65.457, 65.777, 66.070, 66.325, 66.603, 66.907, 67.281,
            67.644, 68.102, 68.593, 68.968, 69.220, 69.361, 69.359, 69.294, 69.204, 69.175,
            69.138, 69.110,
        ];

        // Jean Meeus, Astronomical Algorithms, 2nd ed., Tables 47.A and 47.B.
        // Multipliers are for the mean lunar elongation, solar anomaly, lunar anomaly
        // and lunar latitude argument. Coefficients are in microdegrees and meters.
        private static readonly (int Elongation, int SolarAnomaly, int LunarAnomaly, int LatitudeArgument,
            int Longitude, int Distance)[] LunarLongitudeAndDistance =
        [
            (0, 0, 1, 0, 6288774, -20905355),
            (2, 0, -1, 0, 1274027, -3699111),
            (2, 0, 0, 0, 658314, -2955968),
            (0, 0, 2, 0, 213618, -569925),
            (0, 1, 0, 0, -185116, 48888),
            (0, 0, 0, 2, -114332, -3149),
            (2, 0, -2, 0, 58793, 246158),
            (2, -1, -1, 0, 57066, -152138),
            (2, 0, 1, 0, 53322, -170733),
            (2, -1, 0, 0, 45758, -204586),
            (0, 1, -1, 0, -40923, -129620),
            (1, 0, 0, 0, -34720, 108743),
            (0, 1, 1, 0, -30383, 104755),
            (2, 0, 0, -2, 15327, 10321),
            (0, 0, 1, 2, -12528, 0),
            (0, 0, 1, -2, 10980, 79661),
            (4, 0, -1, 0, 10675, -34782),
            (0, 0, 3, 0, 10034, -23210),
            (4, 0, -2, 0, 8548, -21636),
            (2, 1, -1, 0, -7888, 24208),
            (2, 1, 0, 0, -6766, 30824),
            (1, 0, -1, 0, -5163, -8379),
            (1, 1, 0, 0, 4987, -16675),
            (2, -1, 1, 0, 4036, -12831),
            (2, 0, 2, 0, 3994, -10445),
            (4, 0, 0, 0, 3861, -11650),
            (2, 0, -3, 0, 3665, 14403),
            (0, 1, -2, 0, -2689, -7003),
            (2, 0, -1, 2, -2602, 0),
            (2, -1, -2, 0, 2390, 10056),
            (1, 0, 1, 0, -2348, 6322),
            (2, -2, 0, 0, 2236, -9884),
            (0, 1, 2, 0, -2120, 5751),
            (0, 2, 0, 0, -2069, 0),
            (2, -2, -1, 0, 2048, -4950),
            (2, 0, 1, -2, -1773, 4130),
            (2, 0, 0, 2, -1595, 0),
            (4, -1, -1, 0, 1215, -3958),
            (0, 0, 2, 2, -1110, 0),
            (3, 0, -1, 0, -892, 3258),
            (2, 1, 1, 0, -810, 2616),
            (4, -1, -2, 0, 759, -1897),
            (0, 2, -1, 0, -713, -2117),
            (2, 2, -1, 0, -700, 2354),
            (2, 1, -2, 0, 691, 0),
            (2, -1, 0, -2, 596, 0),
            (4, 0, 1, 0, 549, -1423),
            (0, 0, 4, 0, 537, -1117),
            (4, -1, 0, 0, 520, -1571),
            (1, 0, -2, 0, -487, -1739),
            (2, 1, 0, -2, -399, 0),
            (0, 0, 2, -2, -381, -4421),
            (1, 1, 1, 0, 351, 0),
            (3, 0, -2, 0, -340, 0),
            (4, 0, -3, 0, 330, 0),
            (2, -1, 2, 0, 327, 0),
            (0, 2, 1, 0, -323, 1165),
            (1, 1, -1, 0, 299, 0),
            (2, 0, 3, 0, 294, 0),
            (2, 0, -1, -2, 0, 8752),
        ];

        private static readonly (int Elongation, int SolarAnomaly, int LunarAnomaly,
            int LatitudeArgument, int Latitude)[] LunarLatitude =
        [
            (0, 0, 0, 1, 5128122),
            (0, 0, 1, 1, 280602),
            (0, 0, 1, -1, 277693),
            (2, 0, 0, -1, 173237),
            (2, 0, -1, 1, 55413),
            (2, 0, -1, -1, 46271),
            (2, 0, 0, 1, 32573),
            (0, 0, 2, 1, 17198),
            (2, 0, 1, -1, 9266),
            (0, 0, 2, -1, 8822),
            (2, -1, 0, -1, 8216),
            (2, 0, -2, -1, 4324),
            (2, 0, 1, 1, 4200),
            (2, 1, 0, -1, -3359),
            (2, -1, -1, 1, 2463),
            (2, -1, 0, 1, 2211),
            (2, -1, -1, -1, 2065),
            (0, 1, -1, -1, -1870),
            (4, 0, -1, -1, 1828),
            (0, 1, 0, 1, -1794),
            (0, 0, 0, 3, -1749),
            (0, 1, -1, 1, -1565),
            (1, 0, 0, 1, -1491),
            (0, 1, 1, 1, -1475),
            (0, 1, 1, -1, -1410),
            (0, 1, 0, -1, -1344),
            (1, 0, 0, -1, -1335),
            (0, 0, 3, 1, 1107),
            (4, 0, 0, -1, 1021),
            (4, 0, -1, 1, 833),
            (0, 0, 1, -3, 777),
            (4, 0, -2, 1, 671),
            (2, 0, 0, -3, 607),
            (2, 0, 2, -1, 596),
            (2, -1, 1, -1, 491),
            (2, 0, -2, 1, -451),
            (0, 0, 3, -1, 439),
            (2, 0, 2, 1, 422),
            (2, 0, -3, -1, 421),
            (2, 1, -1, 1, -366),
            (2, 1, 0, 1, -351),
            (4, 0, 0, 1, 331),
            (2, -1, 1, 1, 315),
            (2, -2, 0, -1, 302),
            (0, 0, 1, 3, -283),
            (2, 1, 1, -1, -229),
            (1, 1, 0, -1, 223),
            (1, 1, 0, 1, 223),
            (0, 1, -2, -1, -220),
            (2, 1, -1, -1, -220),
            (1, 0, 1, 1, -185),
            (2, -1, -2, -1, 181),
            (0, 1, 2, 1, -177),
            (4, 0, -2, -1, 176),
            (4, -1, -1, -1, 166),
            (1, 0, 1, -1, -164),
            (4, 0, 1, -1, 132),
            (1, 0, -1, -1, -119),
            (4, -1, 0, -1, 115),
            (2, -2, 0, 1, 107),
        ];

        // The input is UTC midnight of the desired local solar date, rather than the
        // local midnight instant. Returns NaN if the Sun does not set that day.
        internal static double GetSunset(double utcMidnightJulianDay, double latitudeDegrees,
            double longitudeDegrees)
        {
            double longitude = NormalizeDegrees(longitudeDegrees);
            double latitude = Mathematics.Deg2Rad(latitudeDegrees);
            double sinLatitude = Math.Sin(latitude);
            double cosLatitude = Math.Cos(latitude);
            double meanNoon = utcMidnightJulianDay + 0.5 - longitude / 360;
            double before = FindSolarTransit(meanNoon, longitude, 0);
            double after = FindSolarTransit(meanNoon + 0.5, longitude, Math.PI);
            // USNO Rise, Set, and Twilight Definitions (aa.usno.navy.mil/faq/RST_defs).
            double sunsetSine = SinDegrees(-(RefractionDegrees + 16.0 / 60));

            if (!(GetSolarAltitudeSine(before, longitude, sinLatitude, cosLatitude) > sunsetSine)
                || !(GetSolarAltitudeSine(after, longitude, sinLatitude, cosLatitude) < sunsetSine))
            {
                return double.NaN;
            }

            for (int iteration = 0; iteration < 20; iteration++)
            {
                double middle = (before + after) / 2;
                if (GetSolarAltitudeSine(middle, longitude, sinLatitude, cosLatitude) > sunsetSine)
                {
                    before = middle;
                }
                else
                {
                    after = middle;
                }
            }

            return (before + after) / 2;
        }

        // Geometric upper-limb test with standard refraction and a level horizon.
        // This does not predict naked-eye crescent visibility.
        internal static bool IsMoonAboveHorizon(double julianDayUt, double latitudeDegrees,
            double longitudeDegrees)
        {
            SkyFrame sky = GetSkyFrame(julianDayUt, NormalizeDegrees(longitudeDegrees));
            var (longitude, latitude, distance) = GetMoonPosition(sky.TerrestrialCentury);
            var (x, y, z) = ToEquatorial(
                longitude + sky.NutationLongitude, latitude, sky.ObliquityRadians);

            // Rotate to the observer's meridian and subtract the geocentric
            // position of a sea-level observer on the reference ellipsoid.
            double sinLatitude = SinDegrees(latitudeDegrees);
            double cosLatitude = CosDegrees(latitudeDegrees);
            double normalRadius = EarthEquatorialRadiusKm
                / Math.Sqrt(1 - EarthEccentricitySquared * sinLatitude * sinLatitude);
            double sine = Math.Sin(sky.SiderealRadians);
            double cosine = Math.Cos(sky.SiderealRadians);
            double radial = distance * (x * cosine + y * sine) - normalRadius * cosLatitude;
            double east = distance * (y * cosine - x * sine);
            double polar = distance * z - normalRadius * (1 - EarthEccentricitySquared) * sinLatitude;
            double topocentricDistance = Math.Sqrt(radial * radial + east * east + polar * polar);
            double altitudeSine = (radial * cosLatitude + polar * sinLatitude) / topocentricDistance;
            double altitude = Math.Asin(Math.Clamp(altitudeSine, -1, 1));
            double semidiameter = Math.Asin(MoonRadiusKm / topocentricDistance);

            return altitude + semidiameter > -Mathematics.Deg2Rad(RefractionDegrees);
        }

        internal static double DeltaTDays(double julianDay)
        {
            // Approximate the fractional Gregorian year independently of the app's
            // historical calendar cutover. ΔT converts between TT and UT1.
            double approximateYear = 2000 + (Julian.JulianDayFrom2000(julianDay) + 0.5) / 365.2425;
            int lastObservedYear = FirstObservedDeltaTYear + ObservedDeltaTSeconds.Length - 1;
            if (approximateYear >= lastObservedYear)
            {
                double change = LongTermDeltaTSeconds(approximateYear) - LongTermDeltaTSeconds(lastObservedYear);
                return (ObservedDeltaTSeconds[^1] + change) / SecondsPerDay;
            }

            double year = Math.Floor(approximateYear);
            if (year >= FirstObservedDeltaTYear)
            {
                int index = (int)year - FirstObservedDeltaTYear;
                double lower = ObservedDeltaTSeconds[index];
                double upper = ObservedDeltaTSeconds[index + 1];
                return (lower + (upper - lower) * (approximateYear - year)) / SecondsPerDay;
            }

            return Astronomy.DeltaTDays(year, 0.5 + (approximateYear - year) * 12);
        }

        private static double LongTermDeltaTSeconds(double year)
        {
            // Integral of the length-of-day model in Morrison et al. (2021),
            // with its additive constant set by the last observation above.
            // https://www.chengxua.com/lishi/docs/sunMoon.pdf (Eq. 53)
            double century = (year - 1825) / 100;
            double phase = 2 * Math.PI * (century + 0.75) / 14;
            return 31.4115 * century * century + 284.8436 * Math.Cos(phase);
        }

        private static double FindSolarTransit(double initialUt, double longitudeDegrees, double hourAngle)
        {
            double julianDayUt = initialUt;
            for (int iteration = 0; iteration < 4; iteration++)
            {
                SkyFrame sky = GetSkyFrame(julianDayUt, longitudeDegrees);
                var (x, y, _) = GetSolarPosition(sky);
                double angleError = Math.IEEERemainder(sky.SiderealRadians - Math.Atan2(y, x) - hourAngle, 2 * Math.PI);
                julianDayUt -= angleError / (2 * Math.PI);
            }

            return julianDayUt;
        }

        private static double GetSolarAltitudeSine(double julianDayUt, double longitudeDegrees,
            double sinLatitude, double cosLatitude)
        {
            SkyFrame sky = GetSkyFrame(julianDayUt, longitudeDegrees);
            var (x, y, z) = GetSolarPosition(sky);

            // Solar horizontal parallax is under 9 arcseconds and is omitted.
            return cosLatitude * (x * Math.Cos(sky.SiderealRadians) + y * Math.Sin(sky.SiderealRadians))
                + sinLatitude * z;
        }

        private static (double X, double Y, double Z) GetSolarPosition(SkyFrame sky)
        {
            double t = sky.TerrestrialCentury;
            double anomaly = SolarMeanAnomaly(t);
            double equationOfCenter = (1.914602 - t * (0.004817 + t * 0.000014)) * SinDegrees(anomaly)
                + (0.019993 - 0.000101 * t) * SinDegrees(2 * anomaly) + 0.000289 * SinDegrees(3 * anomaly);
            double longitude = MeanSolarLongitude(t) + equationOfCenter + sky.NutationLongitude - 0.00569;
            return ToEquatorial(longitude, 0, sky.ObliquityRadians);
        }

        private static (double Longitude, double Latitude, double Distance) GetMoonPosition(double t)
        {
            double meanLongitude = MeanLunarLongitude(t);
            double elongation = NormalizeDegrees(297.8501921 + t * (445267.1114034 + t * (-0.0018819
                + t * (1.0 / 545868 - t / 113065000))));
            double solarAnomaly = SolarMeanAnomaly(t);
            double lunarAnomaly = NormalizeDegrees(134.9633964 + t * (477198.8675055 + t * (0.0087414
                + t * (1.0 / 69699 - t / 14712000))));
            double latitudeArgument = NormalizeDegrees(93.2720950 + t * (483202.0175233 + t * (-0.0036539
                + t * (-1.0 / 3526000 + t / 863310000))));
            double eccentricity = 1 - t * (0.002516 + 0.0000074 * t);

            double longitudeSum = 0;
            double distanceSum = 0;
            foreach (var term in LunarLongitudeAndDistance)
            {
                double angle = Mathematics.Deg2Rad(term.Elongation * elongation + term.SolarAnomaly * solarAnomaly
                    + term.LunarAnomaly * lunarAnomaly + term.LatitudeArgument * latitudeArgument);
                double correction = EccentricityCorrection(term.SolarAnomaly, eccentricity);
                longitudeSum += correction * term.Longitude * Math.Sin(angle);
                distanceSum += correction * term.Distance * Math.Cos(angle);
            }

            double latitudeSum = 0;
            foreach (var term in LunarLatitude)
            {
                double angle = term.Elongation * elongation + term.SolarAnomaly * solarAnomaly
                    + term.LunarAnomaly * lunarAnomaly + term.LatitudeArgument * latitudeArgument;
                latitudeSum += EccentricityCorrection(term.SolarAnomaly, eccentricity)
                    * term.Latitude * SinDegrees(angle);
            }

            double a1 = 119.75 + 131.849 * t;
            double a2 = 53.09 + 479264.290 * t;
            double a3 = 313.45 + 481266.484 * t;
            longitudeSum += 3958 * SinDegrees(a1) + 1962 * SinDegrees(meanLongitude - latitudeArgument)
                + 318 * SinDegrees(a2);
            latitudeSum += -2235 * SinDegrees(meanLongitude) + 382 * SinDegrees(a3)
                + 175 * (SinDegrees(a1 - latitudeArgument) + SinDegrees(a1 + latitudeArgument))
                + 127 * SinDegrees(meanLongitude - lunarAnomaly) - 115 * SinDegrees(meanLongitude + lunarAnomaly);

            return (meanLongitude + longitudeSum / 1e6, latitudeSum / 1e6, 385000.56 + distanceSum / 1000);
        }

        private static double EccentricityCorrection(int solarAnomalyMultiplier, double eccentricity)
        {
            return Math.Abs(solarAnomalyMultiplier) switch
            {
                1 => eccentricity,
                2 => eccentricity * eccentricity,
                _ => 1,
            };
        }

        private static SkyFrame GetSkyFrame(double julianDayUt, double longitudeDegrees)
        {
            double daysSinceEpoch = Julian.JulianDayFrom2000(julianDayUt);
            double utCentury = Julian.JulianCentury(julianDayUt);
            double terrestrialCentury = Julian.JulianCentury(julianDayUt + DeltaTDays(julianDayUt));
            double t = terrestrialCentury;
            double node = 125.04452 + t * (-1934.136261 + t * (0.0020708 + t / 450000));
            double sunLongitude = MeanSolarLongitude(t);
            double moonLongitude = MeanLunarLongitude(t);

            // Four-term nutation approximation, Meeus Ch. 22.
            double nutationLongitude = (-17.20 * SinDegrees(node) - 1.32 * SinDegrees(2 * sunLongitude)
                - 0.23 * SinDegrees(2 * moonLongitude) + 0.21 * SinDegrees(2 * node)) / 3600;
            double nutationObliquity = (9.20 * CosDegrees(node) + 0.57 * CosDegrees(2 * sunLongitude)
                + 0.10 * CosDegrees(2 * moonLongitude) - 0.09 * CosDegrees(2 * node)) / 3600;
            double obliquity = Mathematics.Deg2Rad(MeanObliquity(t) + nutationObliquity);

            double siderealDegrees = 280.46061837 + 360.98564736629 * daysSinceEpoch
                + utCentury * utCentury * (0.000387933 - utCentury / 38710000)
                + nutationLongitude * Math.Cos(obliquity) + longitudeDegrees;

            return new SkyFrame(terrestrialCentury, Mathematics.Deg2Rad(NormalizeDegrees(siderealDegrees)), obliquity,
                nutationLongitude);
        }

        private static double MeanObliquity(double terrestrialCentury)
        {
            // Meeus Ch. 22, long-term obliquity polynomial in 10,000-year units.
            double u = terrestrialCentury / 100;
            double arcseconds = 84381.448 + u * (-4680.93 + u * (-1.55 + u * (1999.25
                + u * (-51.38 + u * (-249.67 + u * (-39.05 + u * (7.12
                + u * (27.87 + u * (5.79 + u * 2.45)))))))));
            return arcseconds / 3600;
        }

        private static double MeanSolarLongitude(double t) => NormalizeDegrees(280.46646 + t * (36000.76983 + 0.0003032 * t));

        private static double SolarMeanAnomaly(double t) => NormalizeDegrees(357.5291092 + t * (35999.0502909
            + t * (-0.0001536 + t / 24490000)));

        private static double MeanLunarLongitude(double t) => NormalizeDegrees(218.3164477 + t * (481267.88123421
            + t * (-0.0015786 + t * (1.0 / 538841 - t / 65194000))));

        private static (double X, double Y, double Z) ToEquatorial(
            double longitudeDegrees, double latitudeDegrees, double obliquity)
        {
            double x = CosDegrees(latitudeDegrees) * CosDegrees(longitudeDegrees);
            double y = CosDegrees(latitudeDegrees) * SinDegrees(longitudeDegrees);
            double z = SinDegrees(latitudeDegrees);
            double sine = Math.Sin(obliquity);
            double cosine = Math.Cos(obliquity);
            return (x, y * cosine - z * sine, y * sine + z * cosine);
        }

        private static double NormalizeDegrees(double degrees) => Math.IEEERemainder(degrees, 360);
        private static double SinDegrees(double degrees) => Math.Sin(Mathematics.Deg2Rad(degrees));
        private static double CosDegrees(double degrees) => Math.Cos(Mathematics.Deg2Rad(degrees));

        private readonly record struct SkyFrame(double TerrestrialCentury, double SiderealRadians,
            double ObliquityRadians, double NutationLongitude);
    }
}
