using UnityEngine;
using FishToDishMods.Core;

namespace FishToDishMods.Windows
{
    /// <summary>
    /// Anti-detection toggles. This is a single-player game with no VAC/EAC, so there is no Steam
    /// account-ban risk; these options just keep cheated values from being reverted by the local
    /// "Checker" or surfaced to Steam stats/achievements.
    /// </summary>
    public class StealthWindow : IModWindow
    {
        public string Title => "Stealth / Anti-Detect";
        public bool Visible { get; set; }
        public Rect DefaultRect => new Rect(100f, 190f, 320f, 250f);

        public static bool BypassChecker;     // neutralise save/value anti-tamper
        public static bool BlockSteamStats;   // don't upload stats to Steam
        public static bool BlockAchievements; // don't auto-pop achievements while cheating

        public void OnUpdate() { }

        public void DrawContents()
        {
            Gui.Header("Local detection");
            BypassChecker = Gui.Toggle("Bypass save/value 'Checker' (recommended ON when cheating)", BypassChecker);
            BlockSteamStats = Gui.Toggle("Block Steam stat reporting", BlockSteamStats);
            BlockAchievements = Gui.Toggle("Block achievement auto-unlock", BlockAchievements);

            GUILayout.Space(6f);
            Gui.Header("What this does / doesn't");
            Gui.Status(
                "• No VAC / EAC / BattlEye in this game — modding can't get your Steam account banned.\n" +
                "• 'Checker' is a local save anti-tamper; using the game's own setters usually keeps it in sync, " +
                "but enabling Bypass guarantees cheated values aren't reverted.\n" +
                "• Stat/achievement blocking keeps cheated progress off your Steam profile.\n" +
                "• Hot-update & server-time network calls are NOT blocked — the game needs them to run.");
        }
    }
}
