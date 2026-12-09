using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace TempStormHud
{
    // The next sunset (during the day) or sunrise (at night) at the player's position, as a clock time.
    //
    // The game counts it as day while the sun is above the horizon:
    // Calendar.GetSunPosition(pos, totalDays).Y >= 0 (VSSurvival, drifter spawning in TemporalStability).
    // The sun's position is a fixed function of the date and the latitude (the Z coordinate), so the
    // next change can be found ahead of time. With no change within a day (polar day or polar night)
    // only a dash is shown.
    public class SunForecast
    {
        // Hourly steps up to a day plus a little, then halving inside the hour of the change
        // (7 steps: under a minute).
        const int ExtraHours = 2;
        const int RefineSteps = 7;
        // The forecast holds while the player stays within this north-south distance (blocks)
        // from where it was made; the latitude changes slowly with Z.
        const double ValidDistanceZ = 200;
        // Upper bound on how often a forecast is made, whatever happens.
        const long MinScanIntervalMs = 5000;

        readonly ICoreClientAPI capi;

        bool hasForecast;
        bool forecastDay;          // day when the forecast was made
        double changeTotalDays;    // first moment of the other state; NaN = none within the horizon
        double scanTotalDays;
        double scanZ;
        long lastScanMs = -MinScanIntervalMs;
        SunState last;

        public SunForecast(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        // The part of the date line: an icon and the time.
        public static string SunPart(SunState sun)
        {
            if (sun == null) return null;
            string icon = sun.Day ? "sunset" : "sunrise";
            string time = double.IsNaN(sun.Clock) ? "—" : WeatherInfo.FormatClock(sun.Clock);
            return "<icon path=\"tempstormhud:icons/" + icon + ".svg\"></icon> <strong>" + time + "</strong>";
        }

        // Called once per tick (1 s) while shown. Null = nothing to show.
        public SunState Read()
        {
            var plr = capi.World.Player?.Entity;
            if (plr == null) return null;

            IGameCalendar cal = capi.World.Calendar;
            Vec3d pos = plr.Pos.XYZ;
            double now = cal.TotalDays;
            float hoursPerDay = cal.HoursPerDay;
            if (hoursPerDay <= 0) return null;
            bool day = IsDay(pos, now);

            if (hasForecast && !StillValid(day, now, pos.Z, hoursPerDay)) hasForecast = false;

            if (!hasForecast)
            {
                // Keep the last value until a new forecast is allowed.
                if (capi.ElapsedMilliseconds - lastScanMs < MinScanIntervalMs) return last;

                Scan(pos, now, hoursPerDay, day);
                hasForecast = true;
                forecastDay = day;
                scanTotalDays = now;
                scanZ = pos.Z;
                lastScanMs = capi.ElapsedMilliseconds;
            }

            return last = new SunState
            {
                Day = forecastDay,
                Clock = double.IsNaN(changeTotalDays) ? double.NaN : (changeTotalDays - Math.Floor(changeTotalDays)) * hoursPerDay
            };
        }

        bool StillValid(bool day, double now, double z, float hoursPerDay)
        {
            if (day != forecastDay) return false;                     // changed (or earlier than expected)
            if (now < scanTotalDays) return false;                    // time set back
            if (Math.Abs(z - scanZ) > ValidDistanceZ) return false;   // travelled north or south
            // No change within the horizon: look again after an hour.
            if (double.IsNaN(changeTotalDays)) return now < scanTotalDays + 1.0 / hoursPerDay;
            return now < changeTotalDays;
        }

        // At most HoursPerDay + 2 + 7 sun position lookups.
        void Scan(Vec3d pos, double now, float hoursPerDay, bool day)
        {
            changeTotalDays = double.NaN;
            int horizon = (int)Math.Ceiling(hoursPerDay) + ExtraHours;
            for (int h = 1; h <= horizon; h++)
            {
                double t = now + h / (double)hoursPerDay;
                if (IsDay(pos, t) == day) continue;

                // The change lies between lo (same state) and hi (the other state).
                double lo = now + (h - 1) / (double)hoursPerDay;
                double hi = t;
                for (int i = 0; i < RefineSteps; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (IsDay(pos, mid) == day) lo = mid;
                    else hi = mid;
                }
                changeTotalDays = hi;
                return;
            }
        }

        bool IsDay(Vec3d pos, double totalDays) => capi.World.Calendar.GetSunPosition(pos, totalDays).Y >= 0;
    }
}
