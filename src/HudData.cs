namespace TempStormHud
{
    // What the HUD shows, read once per tick (TempStormHudSystem.ReadData) and then formatted
    // as text lines or as compact tiles. A null part is not shown (switched off or no data).
    public class HudData
    {
        public DateState Date;
        public float? Temperature;      // degrees Celsius
        public SunState Sun;
        public PrecipState Precipitation;
        public double? Speed;           // blocks per second, 0 = not moving
        public WindState Wind;
        public StormState Storm;
        public RiftState Rifts;
        public int? Stability;          // percent, 0-150
    }

    public class DateState
    {
        public int Day;                 // day of the month, from 1
        public string Month;            // IGameCalendar.MonthName ("January", ...)
        public double HourOfDay;
    }

    public class SunState
    {
        public bool Day;                // day now: the next change is a sunset
        public double Clock;            // hour of day of the next sunrise/sunset; NaN = none within a day
    }

    public class PrecipState
    {
        public bool StandStill;         // away from the last forecast: the player has to stop
        public bool Raining;            // raining now (the forecast tells when it stops)
        public double HoursLeft;        // until it starts/stops; NaN = not within a day
    }

    public class WindState
    {
        public int Percent;
        public double? HoursLeft;       // until the wind pattern of the region changes; null = unknown
    }

    public class StormState
    {
        public bool Active;
        public string Strength;         // the game's code: "Light", "Medium", "Heavy"
        public double DaysLeft;         // until it starts (upcoming) or ends (active)
    }

    public class RiftState
    {
        public string Code;             // the game's code: "calm", "low", ... "apocalyptic"
        public double HoursLeft;
    }
}
