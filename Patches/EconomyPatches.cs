using System.Reflection;
using HarmonyLib;
using MelonLoader;
using FishToDishMods.Core;
using FishToDishMods.Windows;

namespace FishToDishMods.Patches
{
    /// <summary>
    /// "Freeze money": skip the original Sub*TotalMoney* calls so spending never reduces the wallet.
    /// Combined with a one-shot huge "Set money", this makes everything effectively free.
    /// </summary>
    public static class EconomyPatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(EconomyPatches).GetMethod(nameof(FreezePrefix),
                BindingFlags.Public | BindingFlags.Static));

            int n = 0;
            foreach (var name in new[] { "SubTotalMoney", "SubTotalMoneyWithIntValue" })
            {
                foreach (var m in GameReflection.FindMethods(name))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters) continue;
                    try { harmony.Patch(m, prefix: prefix); n++; }
                    catch (System.Exception e) { MelonLogger.Warning("[EconomyPatches] " + m.Name + ": " + e.Message); }
                }
            }
            MelonLogger.Msg("[EconomyPatches] patched " + n + " money-sub method(s).");
        }

        // return false => skip the original subtraction (only while Freeze is enabled).
        public static bool FreezePrefix() => !EconomyWindow.FreezeMoney;
    }
}
