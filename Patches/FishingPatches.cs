using System.Reflection;
using HarmonyLib;
using MelonLoader;
using FishToDishMods.Core;
using FishToDishMods.Windows;

namespace FishToDishMods.Patches
{
    /// <summary>
    /// Instant bite: force FishPole.FishingDuration to 0 so a cast rod is hooked immediately through
    /// the game's normal pipeline (no waiting, and the natural catch flow still runs). Also zero the
    /// pull-fish delay/time getters if present. Gated by FishingWindow.InstantBite.
    /// </summary>
    public static class FishingPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            var zeroInt = new HarmonyMethod(typeof(FishingPatches).GetMethod(nameof(ZeroIntPostfix),
                BindingFlags.Public | BindingFlags.Static));

            int n = 0;
            // Auto-property getters are special-name; resolve them by name at runtime.
            foreach (var getter in new[] { "get_FishingDuration", "get_FishingDelay", "get_FishingWaitTime" })
                foreach (var m in GameReflection.FindMethods(getter))
                {
                    if (m.ReturnType != typeof(int) || m.IsAbstract || m.ContainsGenericParameters) continue;
                    try { harmony.Patch(m, postfix: zeroInt); n++; }
                    catch (System.Exception e) { MelonLogger.Warning("[FishingPatches] " + m.Name + ": " + e.Message); }
                }

            MelonLogger.Msg("[FishingPatches] instant-bite getters patched: " + n);
        }

        // When InstantBite is on, report duration/delay as 0 -> rod is hooked instantly.
        public static void ZeroIntPostfix(ref int __result)
        {
            if (FishingWindow.InstantBite) __result = 0;
        }
    }
}
