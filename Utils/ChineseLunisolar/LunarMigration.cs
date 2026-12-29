namespace DaysCounter2.Utils.ChineseLunisolar;

internal static class LunarMigration
{
    internal static MyDateTime Convert(MyDateTime original, out (int Year, int Month, int Day)? missing)
    {
        missing = null;
        int dayNumber = original.CivilDayNumber;
        if (!HistoricalLunisolarTable.ContainsDay(dayNumber)) return original;

        var old = LunisolarDateTime.AstronomicalDate(original.year, dayNumber);
        if (old == HistoricalLunisolarTable.FromDay(dayNumber)) return original;

        // Keep the exact leap month (101..112). Editor month 0 would select
        // whichever month happens to be intercalary in the historical table.
        var lunar = new LunisolarDateTime(old.Year, old.Month, old.Day,
            original.hour, original.minute, original.second, timeZoneDelta: 0);
        if (!lunar.IsValidData())
        {
            missing = old;
            return original;
        }

        var result = MyDateTime.FromJulianDay(lunar.GetJulianDay());
        result.timeZoneDelta = original.timeZoneDelta;
        return result;
    }
}
