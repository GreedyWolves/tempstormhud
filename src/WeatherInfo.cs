using System;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using static TempStormHud.TempStormHudSystem;

namespace TempStormHud
{
    // HUD lines about the date, the temperature and the wind.
    public class WeatherInfo
    {
        readonly ICoreClientAPI capi;
        ModSystem weatherSys;
        MethodInfo regionMethod;

        public WeatherInfo(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        // Date and time without the year (the game's "Environment" window shows the full date),
        // the temperature where the player stands and the next sunrise/sunset (SunForecast).
        // Each part can be switched off; null = not shown.
        public string BuildHeaderLine(bool showDate, float? temperature, bool fahrenheit, string sun)
        {
            string date = showDate ? FormatDate() : null;
            string temp = temperature.HasValue ? FormatTemperature(temperature.Value, fahrenheit) : null;

            string line = null;
            foreach (string part in new[] { date, temp, sun })
            {
                if (part == null) continue;
                line = line == null ? part : line + " · " + part;
            }
            return line;
        }

        static string FormatTemperature(float celsius, bool fahrenheit)
        {
            // The game has no Fahrenheit display; rounded to the nearest degree.
            if (fahrenheit)
            {
                int f = (int)Math.Round(celsius * 9 / 5 + 32, MidpointRounding.AwayFromZero);
                return L("temperature-f", f.ToString(Culture));
            }
            // Cut off, not rounded, like the "Environment" window: (int)ClimateCondition.Temperature.
            return L("temperature", ((int)celsius).ToString(Culture));
        }

        // "5. January, 14:30": the month name is the game's own translation (also used by
        // IGameCalendar.PrettyDate, key "month-" + month).
        string FormatDate()
        {
            IGameCalendar cal = capi.World.Calendar;
            if (cal.DaysPerMonth <= 0) return null;

            int day = cal.DayOfYear % cal.DaysPerMonth + 1;
            string month = Lang.Get("month-" + cal.MonthName);
            return L("date", day.ToString(Culture), month, FormatClock(cal.HourOfDay));
        }

        // "14:30" from the hour of the day as a decimal.
        internal static string FormatClock(double hourOfDay)
        {
            int hour = (int)hourOfDay;
            int minute = Math.Clamp((int)((hourOfDay - hour) * 60), 0, 59);
            return hour.ToString(Culture) + ":" + minute.ToString("00", Culture);
        }

        // Wind strength where the player is, as the game computes it for windmills and particles
        // (a blend of the 4 nearest weather regions, stronger with height), and the time until the
        // wind pattern of the player's own region changes. The next pattern is chosen at random by
        // the server, so nothing more can be told about it.
        public string BuildWindLine()
        {
            var plr = capi.World.Player?.Entity;
            if (plr == null) return null;

            Vec3d pos = plr.Pos.XYZ;
            Vec3d wind = capi.World.BlockAccessor.GetWindSpeedAt(pos);
            if (wind == null) return null;
            // As the windmill's "Wind speed: X%".
            string percent = ((int)(wind.X * 100)).ToString(Culture);

            double? hoursLeft = PatternHoursLeft(pos);
            return hoursLeft.HasValue
                ? L("wind", percent, FormatHours(hoursLeft.Value))
                : L("wind-strength", percent);
        }

        // WeatherSystemClient.getOrCreateWeatherSimForRegion(regionX, regionZ).CurWindPattern.State
        // (VSEssentials). The game calls it for the regions around the player on every frame, so
        // the region already exists. ActiveUntilTotalHours is in Calendar.TotalHours.
        double? PatternHoursLeft(Vec3d pos)
        {
            weatherSys ??= capi.ModLoader.GetModSystem("Vintagestory.GameContent.WeatherSystemClient");
            if (weatherSys == null) return null;
            regionMethod ??= weatherSys.GetType().GetMethod("getOrCreateWeatherSimForRegion", new[] { typeof(int), typeof(int) });
            if (regionMethod == null) return null;

            int regionSize = capi.World.BlockAccessor.RegionSize;
            if (regionSize <= 0) return null;
            object sim = regionMethod.Invoke(weatherSys, new object[] { (int)pos.X / regionSize, (int)pos.Z / regionSize });
            object state = Get(Get(sim, "CurWindPattern"), "State");
            object until = Get(state, "ActiveUntilTotalHours");
            if (until == null) return null;

            return Convert.ToDouble(until) - capi.World.Calendar.TotalHours;
        }
    }
}
