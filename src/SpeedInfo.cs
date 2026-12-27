using System;
using Vintagestory.API.Client;
using static TempStormHud.TempStormHudSystem;

namespace TempStormHud
{
    // The player's horizontal speed in blocks (meters) per real second, from the distance covered
    // between two ticks (about 1 s). Measured from the position only, so it needs nothing from the game about
    // how the player travels.
    public class SpeedInfo
    {
        // The HUD is also updated between ticks (a setting changed): keep the last value then.
        const long MinIntervalMs = 500;
        // Not read for a while (HUD hidden, game paused): start over instead of averaging.
        const long MaxIntervalMs = 5000;
        // Faster than any travel: a teleport.
        const double MaxSpeed = 100;
        // Less than this would be shown as 0.0.
        const double MinSpeed = 0.05;

        readonly ICoreClientAPI capi;
        bool hasSample;
        long lastMs;
        double lastX, lastZ;
        double speed;

        public SpeedInfo(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        // Called once per tick while the speed is shown. 0 = not moving (or just teleported).
        public double? Read()
        {
            var plr = capi.World.Player?.Entity;
            if (plr == null)
            {
                hasSample = false;
                return null;
            }

            long now = capi.ElapsedMilliseconds;
            long elapsed = now - lastMs;
            if (hasSample && elapsed >= 0 && elapsed < MinIntervalMs) return speed;

            double x = plr.Pos.X;
            double z = plr.Pos.Z;
            speed = 0;
            if (hasSample && elapsed > 0 && elapsed <= MaxIntervalMs)
            {
                double dx = x - lastX;
                double dz = z - lastZ;
                double measured = Math.Sqrt(dx * dx + dz * dz) * 1000 / elapsed;
                if (measured >= MinSpeed && measured <= MaxSpeed) speed = measured;
            }

            hasSample = true;
            lastMs = now;
            lastX = x;
            lastZ = z;
            return speed;
        }

        // "4.3 m/s", "0 m/s" when not moving.
        public static string Format(double speed) => L("speed-value", speed > 0 ? speed.ToString("0.0", Culture) : "0");

        public static string Line(double? speed) => speed.HasValue ? L("speed", Format(speed.Value)) : null;
    }
}
