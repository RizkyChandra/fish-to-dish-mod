using System.Reflection;
using HarmonyLib;
using MelonLoader;
using FishToDishMods.Core;
using FishToDishMods.Windows;

namespace FishToDishMods.Patches
{
    /// <summary>
    /// Neutralises the game's local detection so cheated values aren't reverted or reported:
    ///   * "Checker" save/value anti-tamper (DoValidation / CheckValid)
    ///   * Steam stat reporting (StoreStats / SetStat / SetStats)
    ///   * Steam achievement auto-unlock (SetAchievement)
    /// All gated behind StealthWindow toggles (default OFF). The hot-update + server-time
    /// network calls are deliberately left alone — the game needs them to run.
    /// </summary>
    public static class StealthPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            int n = 0;

            // --- save/value checker -> never report "invalid" ---
            // Only target methods declared on an actual *Checker* type; otherwise we'd wrongly hit
            // unrelated framework validators like LGame.LTweenerBase.CheckValid (DOTween).
            foreach (var name in new[] { "DoValidation", "CheckValid", "Check", "Validate" })
                foreach (var m in GameReflection.FindMethods(name))
                    if (m.DeclaringType != null &&
                        m.DeclaringType.Name.IndexOf("Checker", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        n += PatchChecker(harmony, m);
            if (n == 0)
                MelonLogger.Msg("[StealthPatches] no dedicated 'Checker' method found — relying on official setters to keep values valid.");

            // --- Steam stats: skip the upload while blocking ---
            var blockStats = new HarmonyMethod(typeof(StealthPatches).GetMethod(nameof(BlockStatsPrefix), Flags));
            foreach (var name in new[] { "StoreStats", "SetStat", "SetStats", "ClearStats", "ClearAllStats" })
                foreach (var m in GameReflection.FindMethods(name))
                    n += TrySkip(harmony, m, blockStats);

            // --- Steam achievements: skip unlock while blocking ---
            var blockAch = new HarmonyMethod(typeof(StealthPatches).GetMethod(nameof(BlockAchPrefix), Flags));
            foreach (var name in new[] { "SetAchievement" })
                foreach (var m in GameReflection.FindMethods(name))
                    n += TrySkip(harmony, m, blockAch);

            MelonLogger.Msg("[StealthPatches] patched " + n + " detection-related method(s).");
        }

        private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Static;

        private static int PatchChecker(HarmonyLib.Harmony harmony, MethodInfo m)
        {
            if (m.IsAbstract || m.ContainsGenericParameters) return 0;
            try
            {
                if (m.ReturnType == typeof(bool))
                {
                    harmony.Patch(m, postfix: new HarmonyMethod(
                        typeof(StealthPatches).GetMethod(nameof(CheckerBoolPostfix), Flags)));
                }
                else
                {
                    harmony.Patch(m, prefix: new HarmonyMethod(
                        typeof(StealthPatches).GetMethod(nameof(CheckerSkipPrefix), Flags)));
                }
                return 1;
            }
            catch (System.Exception e) { MelonLogger.Warning("[StealthPatches] " + m.Name + ": " + e.Message); return 0; }
        }

        private static int TrySkip(HarmonyLib.Harmony harmony, MethodInfo m, HarmonyMethod prefix)
        {
            if (m.IsAbstract || m.ContainsGenericParameters) return 0;
            try { harmony.Patch(m, prefix: prefix); return 1; }
            catch (System.Exception e) { MelonLogger.Warning("[StealthPatches] " + m.Name + ": " + e.Message); return 0; }
        }

        // ---- hook bodies ----
        public static bool CheckerSkipPrefix() => !StealthWindow.BypassChecker;            // skip -> no revert
        public static void CheckerBoolPostfix(ref bool __result) { if (StealthWindow.BypassChecker) __result = true; }
        public static bool BlockStatsPrefix() => !StealthWindow.BlockSteamStats;           // skip Steam stat upload
        public static bool BlockAchPrefix() => !StealthWindow.BlockAchievements;           // skip achievement unlock
    }
}
