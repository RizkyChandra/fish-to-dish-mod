using MelonLoader;

namespace FishToDishMods.Patches
{
    /// <summary>
    /// Placeholder for Dave/fishing Harmony patches. The active-fishing methods (BigHooked,
    /// HookCallBack, pull paths) take game-specific args we confirm from HotfixDump.txt; until
    /// then the Fishing window drives them defensively via reflection at runtime. Wiring concrete
    /// patches here is the planned follow-up once the dump is captured.
    /// </summary>
    public static class DavePatches
    {
        public static void Apply(HarmonyLib.Harmony harmony)
        {
            MelonLogger.Msg("[DavePatches] ready (active-fishing tweaks handled by the Fishing window for now).");
        }
    }
}
