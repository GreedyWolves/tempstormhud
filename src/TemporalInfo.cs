using System;
using System.Reflection;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using static TempStormHud.TempStormHudSystem;

namespace TempStormHud
{
    // HUD lines about the temporal storm and the rift activity.
    // The game systems are looked up by name and their data read via reflection:
    // no hard compile-time dependency on VSSurvivalMod.dll, and resilient
    // to fields becoming properties (or vice versa) between game versions.
    public class TemporalInfo
    {
        readonly ICoreClientAPI capi;
        ModSystem tempSys;
        ModSystem riftSys;
        MethodInfo stabilityMethod;

        public TemporalInfo(ICoreClientAPI capi)
        {
            this.capi = capi;
        }

        // Called on every tick, before the lines are built.
        public void FindSystems()
        {
            tempSys ??= capi.ModLoader.GetModSystem("Vintagestory.GameContent.SystemTemporalStability");
            riftSys ??= capi.ModLoader.GetModSystem("Vintagestory.GameContent.ModSystemRiftWeather");
        }

        // World setting. With stability off the game returns a constant 200%.
        public bool StabilityEnabled => capi.World.Config?.GetBool("temporalStability", true) != false;

        // With stability off the game runs no storms either, whatever the storm setting says; the server
        // then still sends the initial storm data (light, day 5), which would show as "0 min left".
        public bool StormsEnabled => StabilityEnabled && capi.World.Config?.GetString("temporalStorms") != "off";

        // Rifts have their own world setting and work with stability off too.
        public RiftState ReadRifts()
        {
            // Private field of ModSystemRiftWeather; null until the server sends its packet.
            object pattern = Get(riftSys, "curPattern");
            if (pattern == null) return null;

            string code = Get(pattern, "Code")?.ToString();
            if (string.IsNullOrEmpty(code)) return null;

            return new RiftState
            {
                Code = code,
                HoursLeft = Convert.ToDouble(Get(pattern, "UntilTotalHours")) - capi.World.Calendar.ElapsedHours
            };
        }

        public static string RiftLine(RiftState rifts)
        {
            if (rifts == null) return null;
            // The game's own translation, with only the first letter lowercased.
            string level = Lang.Get("rift-activity-" + rifts.Code);
            if (level.Length > 0) level = char.ToLower(level[0], Culture) + level.Substring(1);
            return L("rift-activity", level, FormatHours(rifts.HoursLeft));
        }

        public StormState ReadStorm()
        {
            if (tempSys == null || !StormsEnabled) return null;

            object data = Get(tempSys, "StormData");
            if (data == null) return null;

            bool active = Convert.ToBoolean(Get(data, "nowStormActive"));
            double until = Convert.ToDouble(Get(data, active ? "stormActiveTotalDays" : "nextStormTotalDays"));
            return new StormState
            {
                Active = active,
                Strength = Get(data, "nextStormStrength")?.ToString(),
                DaysLeft = until - capi.World.Calendar.TotalDays
            };
        }

        public string StormLine(StormState storm)
        {
            if (storm == null) return null;
            return L(storm.Active ? "storm-active" : "storm-upcoming", Strength(storm.Strength),
                FormatTime(storm.DaysLeft, capi.World.Calendar.HoursPerDay));
        }

        public static string StabilityLine(int? percent) => percent.HasValue ? L("stability", percent.Value.ToString(Culture)) : null;

        // Temporal stability of the place where the player is: 0-150%
        // (SystemTemporalStability.GetTemporalStability, lowered during a storm).
        public int? ReadStability()
        {
            if (tempSys == null || !StabilityEnabled) return null;

            var plr = capi.World.Player?.Entity;
            if (plr == null) return null;

            stabilityMethod ??= tempSys.GetType().GetMethod("GetTemporalStability",
                new[] { typeof(double), typeof(double), typeof(double) });
            if (stabilityMethod == null) return null;

            double here = Convert.ToDouble(stabilityMethod.Invoke(tempSys, new object[] { plr.Pos.X, plr.Pos.Y, plr.Pos.Z }));

            // Next to a rift the game lowers it further for the player
            // (EntityBehaviorTemporalStabilityAffected.stabilityOffset, set by the client's rift renderer).
            object offset = Get(plr.GetBehavior("temporalstabilityaffected"), "stabilityOffset");
            if (offset != null) here += Convert.ToDouble(offset);

            return (int)Math.Round(Math.Clamp(here, 0, 1.5) * 100);
        }

        internal static string Strength(string s) => s switch
        {
            "Light" => L("strength-light"),
            "Medium" => L("strength-medium"),
            "Heavy" => L("strength-heavy"),
            _ => "?"
        };
    }
}
