using MelonLoader;
using UnityEngine;
using FishToDishMods.Core;
using FishToDishMods.Windows;
using FishToDishMods.Patches;

[assembly: MelonInfo(typeof(FishToDishMods.Core.Mod), "Fish to Dish Mod Menu", "1.0.0", "FishToDishMods")]
[assembly: MelonGame("Kygua", "Fish to Dish")]

namespace FishToDishMods.Core
{
    public class Mod : MelonMod
    {
        public static Mod Instance { get; private set; }
        public static WindowManager Windows { get; private set; }

        private MelonPreferences_Category _cfg;
        private MelonPreferences_Entry<KeyCode> _toggleKey;

        private HarmonyLib.Harmony _harmony;
        private bool _bound;
        private float _retry;

        public override void OnInitializeMelon()
        {
            Instance = this;
            _cfg = MelonPreferences.CreateCategory("FishToDishMods");
            _toggleKey = _cfg.CreateEntry("ToggleKey", KeyCode.F1, "Menu toggle key");
            Windows = new WindowManager();
            MelonLogger.Msg("Fish to Dish Mod Menu loaded. Waiting for game (Hotfix) to load…");
        }

        public override void OnLateInitializeMelon()
        {
            // Spawn a persistent MonoBehaviour to own OnGUI/Update for the overlay.
            var go = new GameObject("FishToDishModsGUI");
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<ModGuiBehaviour>();
        }

        public override void OnUpdate()
        {
            if (_bound) return;
            // Poll until the runtime-loaded Hotfix assembly appears, then bind once.
            _retry -= Time.deltaTime;
            if (_retry > 0f) return;
            _retry = 1f;

            if (!GameReflection.TryBind()) return;
            _bound = true;
            OnHotfixReady();
        }

        private void OnHotfixReady()
        {
            // Capture exact signatures from the live runtime (first run only) + a resolution probe.
            HotfixDumper.DumpOnce();
            Probe.Run();

            // Apply Harmony patches (each guards itself if its target is missing).
            try
            {
                _harmony = new HarmonyLib.Harmony("FishToDishMods");
                EconomyPatches.Apply(_harmony);
                DavePatches.Apply(_harmony);
                FishingPatches.Apply(_harmony);
                StealthPatches.Apply(_harmony);
            }
            catch (System.Exception e) { MelonLogger.Warning("Harmony patch error: " + e.Message); }

            // Register the four category windows.
            Windows.Register(new EconomyWindow());
            Windows.Register(new FishingWindow());
            Windows.Register(new IdleIncomeWindow());
            Windows.Register(new UpgradesWindow());
            Windows.Register(new StealthWindow());

            MelonLogger.Msg("Hotfix bound — mod menu ready. Press " + _toggleKey.Value + " to open.");
        }

        public KeyCode ToggleKey => _toggleKey != null ? _toggleKey.Value : KeyCode.F1;
        public bool Ready => _bound;
    }
}
