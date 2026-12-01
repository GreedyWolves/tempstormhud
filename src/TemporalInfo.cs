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

        public string BuildRiftLine()
        {
            // Private field of ModSystemRiftWeather; null until the server sends its packet.
            object pattern = Get(riftSys, "curPattern");
            if (pattern == null) return null;

            string code = Get(pattern, "Code")?.ToString();
            if (string.IsNullOrEmpty(code)) return null;

            // The game's own translation, with only the first letter lowercased.
            string level = Lang.Get("rift-activity-" + code);
            if (level.Length > 0) level = char.ToLower(level[0], Culture) + level.Substring(1);

            double hoursLeft = Convert.ToDouble(Get(pattern, "UntilTotalHours")) - capi.World.Calendar.ElapsedHours;
            return L("rift-activity", level, FormatHours(hoursLeft));
        }

        public string BuildStormLine()
        {
            if (tempSys == null) return null;
            if (capi.World.Config?.GetString("temporalStorms") == "off") return null;

            object data = Get(tempSys, "StormData");
            if (data == null) return null;

            double now = capi.World.Calendar.TotalDays;
            float hoursPerDay = capi.World.Calendar.HoursPerDay;

            bool active = Convert.ToBoolean(Get(data, "nowStormActive"));
            string strength = Strength(Get(data, "nextStormStrength")?.ToString());

            if (active)
            {
                double endDays = Convert.ToDouble(Get(data, "stormActiveTotalDays"));
                return L("storm-active", strength, FormatTime(endDays - now, hoursPerDay));
            }

            double nextDays = Convert.ToDouble(Get(data, "nextStormTotalDays"));
            return L("storm-upcoming", strength, FormatTime(nextDays - now, hoursPerDay));
        }

        // Temporal stability of the place where the player is: 0-150%
        // (SystemTemporalStability.GetTemporalStability, lowered during a storm).
        public string BuildStabilityLine()
        {
            if (tempSys == null) return null;
            // With stability off the game returns a constant 200%.
            if (capi.World.Config?.GetBool("temporalStability", true) == false) return null;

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

            int percent = (int)Math.Round(Math.Clamp(here, 0, 1.5) * 100);
            return L("stability", percent.ToString(Culture));
        }

        static string Strength(string s) => s switch
        {
            "Light" => L("strength-light"),
            "Medium" => L("strength-medium"),
            "Heavy" => L("strength-heavy"),
            _ => "?"
        };
    }
}
