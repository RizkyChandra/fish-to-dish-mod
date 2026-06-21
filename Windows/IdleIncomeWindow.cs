using UnityEngine;
using FishToDishMods.Core;

namespace FishToDishMods.Windows
{
    /// <summary>
    /// Idle income levers via the AquariumController entity (resolved from LGame.Game.allEntities):
    /// LevelUp() raises passive income, AddLeaveTime(long) inflates offline-reward time.
    /// </summary>
    public class IdleIncomeWindow : IModWindow
    {
        public string Title => "Idle Income";
        public bool Visible { get; set; }
        public Rect DefaultRect => new Rect(60f, 130f, 300f, 240f);

        private string _status = "";
        private int _levels = 10;
        private string _leave = "3600000";

        public void OnUpdate() { }

        public void DrawContents()
        {
            Gui.Header("Aquarium (passive income)");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Levels", GUILayout.Width(60f));
            int.TryParse(GUILayout.TextField(_levels.ToString(), GUILayout.Width(60f)), out _levels);
            Gui.Button("Level up x", () => Repeat("AquariumController", "LevelUp", _levels), ref _status);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("LeaveTime", GUILayout.Width(70f));
            _leave = GUILayout.TextField(_leave, GUILayout.Width(110f));
            Gui.Button("Add", AddLeaveTime, ref _status);
            GUILayout.EndHorizontal();

            Gui.Header("Aquarium status");
            Gui.Status("Aquarium entities: " + Count("AquariumController") +
                       "  Fish: " + GetInt("AquariumController", "FishCount"));

            GUILayout.Space(4f);
            Gui.Status(_status);
            Gui.Status("Tip: easiest idle boost is just setting Money in the Economy window.");
        }

        private void AddLeaveTime()
        {
            long v = 0; long.TryParse(_leave, out v);
            int n = GameReflection.InvokeOnEntities("AquariumController", "AddLeaveTime", v);
            _status = n > 0 ? "AddLeaveTime applied to " + n : "no live AquariumController";
        }

        private void Repeat(string typeName, string method, int times)
        {
            int last = 0;
            for (int i = 0; i < times; i++) last = GameReflection.InvokeOnEntities(typeName, method);
            _status = last > 0 ? method + " x" + times + " on " + last + " " + typeName : "no live " + typeName;
        }

        private static int Count(string typeName)
        {
            var t = GameReflection.FindType(typeName, "LGame." + typeName);
            return t == null ? 0 : GameReflection.AllEntitiesOfType(t).Count;
        }

        private static string GetInt(string typeName, string prop)
        {
            var t = GameReflection.FindType(typeName, "LGame." + typeName);
            if (t == null) return "?";
            var e = GameReflection.AllEntitiesOfType(t);
            if (e.Count == 0) return "-";
            var p = t.GetProperty(prop);
            try { return "" + p.GetValue(e[0], null); } catch { return "?"; }
        }
    }
}
