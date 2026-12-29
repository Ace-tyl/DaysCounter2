using System;
using System.Text.Json.Serialization;
using Avalonia.Media;
using DaysCounter2.Utils.ChineseLunisolar;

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
        UmmAlQura = 2,
        Persian = 3,
        Hebrew = 4,
        IndianNational = 5,
        Ethiopian = 6,
    }

    public class Event : IJsonOnDeserializing, IJsonOnDeserialized
    {
        [JsonRequired]
        public string uuid = Guid.NewGuid().ToString(), name = "Unnamed";
        [JsonRequired]
        public MyDateTime dateTime = new MyDateTime();
        public LoopTypes loopType = LoopTypes.None;
        public int loopValue = 1;
        public CalendarTypes calendar = CalendarTypes.Gregorian;
        public bool customizeColor = false;
        public byte color_a = 0, color_r = 0, color_g = 0, color_b = 0;

        // Older workspaces, exports and sync snapshots store the civil date from
        // the astronomical calendar. Keep that representation for this UUID:
        // opening the same event on two devices must not create competing edits.
        private int? lunarVersion = 2;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? lunarCalendarVersion
        {
            // Leave modern dates byte-compatible with older sync clients.
            get => calendar == CalendarTypes.ChineseLunisolar && lunarVersion.HasValue &&
                dateTime?.IsValidData() == true && HistoricalLunisolarTable.ContainsDay(dateTime.CivilDayNumber)
                ? lunarVersion : null;
            set => lunarVersion = value;
        }

        private MyDateTime? migratedStart;
        internal MyDateTime Start => migratedStart ?? dateTime;
        internal (int Year, int Month, int Day)? MissingLunarDate { get; private set; }

        void IJsonOnDeserializing.OnDeserializing() => lunarVersion = null;

        void IJsonOnDeserialized.OnDeserialized()
        {
            if (calendar != CalendarTypes.ChineseLunisolar || lunarVersion is >= 2 ||
                dateTime?.IsValidData() != true) return;
            migratedStart = LunarMigration.Convert(dateTime, out var missing);
            MissingLunarDate = missing;
        }

        internal Event WithNewId() => WithId(Guid.NewGuid().ToString());

        internal Event WithId(string id)
        {
            var copy = (Event)MemberwiseClone();
            copy.uuid = id;
            return copy;
        }

        [JsonIgnore]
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

        public long GetDestinationJulian(MyDateTime now, long nowJulian)
        {
            // Legacy events can omit the offset. Resolving it must not change
            // the original payload or the sync identity of the saved event.
            var start = Start.timeZoneDelta == null ? Start.Clone() : Start;
            long initial = start.GetJulianSecond();
            if (nowJulian <= initial || loopType == LoopTypes.None || loopValue <= 0) return initial;

            if (loopType is LoopTypes.Months or LoopTypes.Years)
                return CalendarSystems.For(calendar).NextOccurrence(initial, nowJulian,
                    start.timeZoneDelta!.Value, loopType, loopValue);

            long seconds = loopType switch
            {
                LoopTypes.Days => 86400L,
                LoopTypes.Hours => 3600L,
                LoopTypes.Minutes => 60L,
                LoopTypes.Seconds => 1L,
                _ => throw new ArgumentOutOfRangeException(nameof(loopType))
            };
            long interval = seconds * loopValue;
            return initial + (nowJulian - initial + interval - 1) / interval * interval;
        }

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
            // Dates before the Gregorian reform use Julian rules in the editor.
            // Return null if converting through DateTime would change or clamp the date.
            if (destinationJulian < CalendarDate.DotNetEpoch ||
                destinationJulian > CalendarDate.DotNetEpoch + DateTime.MaxValue.Ticks / TimeSpan.TicksPerSecond)
                return null;
            var utc = new DateTime((destinationJulian - CalendarDate.DotNetEpoch) * TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            long localTicks = utc.Ticks + TimeZoneInfo.Local.GetUtcOffset(utc).Ticks;
            if (localTicks < new DateTime(1582, 10, 15).Ticks || localTicks > DateTime.MaxValue.Ticks)
                return null;
            return utc.ToLocalTime();
        }
    }
}
