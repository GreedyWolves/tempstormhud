using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using static TempStormHud.TempStormHudSystem;

namespace TempStormHud
{
    // When the precipitation at the player's position starts or ends, up to 24 in-game hours ahead.
    //
    // In the game, precipitation is a fixed function of position and time (VSEssentials,
    // WeatherSystemBase.GetRainCloudness: world-seed noise + worldgen rainfall + RainCloudDaysOffset),
    // so the client can evaluate it for future dates, the same way the server command
    // /whenwillitstopraining does. The rain pattern drifts by hundreds of blocks per day, so a
    // forecast holds only near the place it was made: after the player walks away, a new one is
    // made once they stand still (no scanning while travelling).
    public class PrecipitationForecast
    {
        // ClimateCondition.Rainfall above which the game shows precipitation particles
        // (WeatherSimulationParticles).
        const float RainThreshold = 0.02f;
        const int HorizonHours = 24;
        // 10-minute steps inside the hour in which the state changes.
        const int RefineSteps = 6;
        // A forecast holds within this horizontal distance (blocks) from where it was made.
        const double ValidRadius = 24;
        // Moving less than this (blocks) between ticks counts as standing still...
        const double StillDistance = 1;
        // ...and this many ticks (1 s each) of standing still allow a new forecast.
        const int StillTicksNeeded = 2;
        // Upper bound on how often a forecast is made, whatever happens.
        const long MinScanIntervalMs = 5000;

        readonly ICoreClientAPI capi;
        ModSystem weatherSys;

        bool hasForecast;
        bool hasScanPos;
        bool forecastRaining;     // raining when the forecast was made
        double changeTotalDays;   // when it starts/stops; NaN = not within the horizon
        double scanTotalDays;
        double scanDaysOffset;
        double scanX, scanZ;
        long lastScanMs = -MinScanIntervalMs;
        PrecipState last;

        double stillX, stillZ;
        int stillTicks;

        public PrecipitationForecast(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        public static string Line(PrecipState precip)
        {
            if (precip == null) return null;
            if (precip.StandStill) return L("precip-stand-still");
            string when = double.IsNaN(precip.HoursLeft) ? L("time-over-day") : FormatHours(precip.HoursLeft);
            return L(precip.Raining ? "precip-ends" : "precip-starts", when);
        }

        // Called once per tick (1 s) while the line is shown, with the climate at the player's
        // position (GetClimateAt, NowValues). Null = nothing to show.
        public PrecipState Read(ClimateCondition conds)
        {
            weatherSys ??= capi.ModLoader.GetModSystem("Vintagestory.GameContent.WeatherSystemClient");
            var plr = capi.World.Player?.Entity;
            if (weatherSys == null || plr == null) return null;

            // "/weather setprecip": the precipitation stays as it is, nothing to forecast.
            if (Get(weatherSys, "OverridePrecipitation") != null)
            {
                hasForecast = false;
                return null;
            }

            double x = plr.Pos.X;
            double z = plr.Pos.Z;
            TrackStill(x, z);

            if (conds == null) return null;
            BlockPos pos = plr.Pos.AsBlockPos;

            bool raining = conds.Rainfall > RainThreshold;
            double now = capi.World.Calendar.TotalDays;
            float hoursPerDay = capi.World.Calendar.HoursPerDay;
            // Changed by /weather stoprain (sent to all clients).
            double daysOffset = Convert.ToDouble(Get(weatherSys, "RainCloudDaysOffset") ?? 0.0);

            bool movedAway = !hasScanPos || Distance(x, z, scanX, scanZ) > ValidRadius;
            if (hasForecast && (movedAway || !StillValid(raining, now, hoursPerDay, daysOffset)))
            {
                hasForecast = false;
            }

            if (!hasForecast)
            {
                // Away from the last forecast: wait until the player stands still.
                if (movedAway && stillTicks < StillTicksNeeded) return last = new PrecipState { StandStill = true };
                // Same place, the forecast just ran out: keep the last line until a scan is allowed.
                if (capi.ElapsedMilliseconds - lastScanMs < MinScanIntervalMs) return last;

                Scan(pos, now, hoursPerDay, raining);
                hasForecast = true;
                hasScanPos = true;
                forecastRaining = raining;
                scanTotalDays = now;
                scanDaysOffset = daysOffset;
                scanX = x;
                scanZ = z;
                lastScanMs = capi.ElapsedMilliseconds;
            }

            return last = new PrecipState
            {
                Raining = forecastRaining,
                HoursLeft = double.IsNaN(changeTotalDays) ? double.NaN : (changeTotalDays - now) * hoursPerDay
            };
        }

        bool StillValid(bool raining, double now, float hoursPerDay, double daysOffset)
        {
            if (raining != forecastRaining) return false;     // changed earlier than expected
            if (daysOffset != scanDaysOffset) return false;   // /weather stoprain
            if (now < scanTotalDays) return false;            // time set back
            // Nothing within the horizon: look again after an hour.
            if (double.IsNaN(changeTotalDays)) return now < scanTotalDays + 1.0 / hoursPerDay;
            return now < changeTotalDays;
        }

        // Finds the first moment within the horizon when the state differs from "raining":
        // hourly steps (as /whenwillitstopraining), then 10-minute steps inside that hour.
        // At most 24 + 5 climate lookups (about 0.03 ms in an in-game test).
        void Scan(BlockPos pos, double now, float hoursPerDay, bool raining)
        {
            changeTotalDays = double.NaN;
            for (int h = 1; h <= HorizonHours; h++)
            {
                if (IsRaining(pos, now + h / (double)hoursPerDay) == raining) continue;

                changeTotalDays = now + h / (double)hoursPerDay;
                for (int i = 1; i < RefineSteps; i++)
                {
                    double t = now + (h - 1 + i / (double)RefineSteps) / hoursPerDay;
                    if (IsRaining(pos, t) != raining)
                    {
                        changeTotalDays = t;
                        break;
                    }
                }
                break;
            }
        }

        bool IsRaining(BlockPos pos, double totalDays)
        {
            ClimateCondition conds = capi.World.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.ForSuppliedDateValues, totalDays);
            return conds != null && conds.Rainfall > RainThreshold;
        }

        void TrackStill(double x, double z)
        {
            if (Distance(x, z, stillX, stillZ) > StillDistance)
            {
                stillX = x;
                stillZ = z;
                stillTicks = 0;
            }
            else
            {
                stillTicks++;
            }
        }

        static double Distance(double x1, double z1, double x2, double z2)
        {
            double dx = x1 - x2;
            double dz = z1 - z2;
            return Math.Sqrt(dx * dx + dz * dz);
        }
    }
}
