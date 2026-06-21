using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using FishToDishMods.Core;

namespace FishToDishMods.Windows
{
    /// <summary>
    /// Upgrades &amp; unlocks. AquariumController/FishpondController.LevelUp() are entity methods;
    /// AddUnlockScene(int) is on Gamer. With Economy "Freeze money" on, in-game upgrade buttons are
    /// also effectively free.
    /// </summary>
    public class UpgradesWindow : IModWindow
    {
        public string Title => "Upgrades & Unlocks";
        public bool Visible { get; set; }
        public Rect DefaultRect => new Rect(80f, 160f, 300f, 280f);

        private string _status = "";
        private string _scene = "1";
        private int _levels = 10;
        private int _sushiLevel = 50;
        private int _sushiExp = 100000;

        public void OnUpdate() { }

        public void DrawContents()
        {
            Gui.Header("Make everything affordable");
            bool freeze = Gui.Toggle("Freeze money (shared with Economy)", EconomyWindow.FreezeMoney);
            if (freeze != EconomyWindow.FreezeMoney) { EconomyWindow.FreezeMoney = freeze; _status = "Freeze " + (freeze ? "ON" : "OFF"); }

            Gui.Header("Level up (x" + _levels + ")");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Count", GUILayout.Width(50f));
            int.TryParse(GUILayout.TextField(_levels.ToString(), GUILayout.Width(50f)), out _levels);
            GUILayout.EndHorizontal();
            Gui.Button("Aquarium level up",  () => Repeat("AquariumController", _levels), ref _status);
            Gui.Button("Fishpond level up",  () => Repeat("FishpondController", _levels), ref _status);

            Gui.Header("Sushi Bar");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Level", GUILayout.Width(50f));
            int.TryParse(GUILayout.TextField(_sushiLevel.ToString(), GUILayout.Width(60f)), out _sushiLevel);
            Gui.Button("Set sushi-bar level", SetSushiLevel, ref _status);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Exp", GUILayout.Width(50f));
            int.TryParse(GUILayout.TextField(_sushiExp.ToString(), GUILayout.Width(80f)), out _sushiExp);
            Gui.Button("Add cook exp", AddCookExp, ref _status);
            GUILayout.EndHorizontal();
            Gui.Status("Sushi-bar level: " + GetCookLevel());

            Gui.Header("Sushi menu (food)");
            Gui.Button("Max ALL sushi menu (free)", MaxAllSushi, ref _status);

            Gui.Header("Dave (diver)");
            Gui.Button("Max Dave (all parts)", MaxDave, ref _status);
            Gui.Status("Dave entities: " + Count("DaveController"));

            Gui.Header("Unlocks");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Scene id", GUILayout.Width(60f));
            _scene = GUILayout.TextField(_scene, GUILayout.Width(50f));
            Gui.Button("Unlock scene", UnlockScene, ref _status);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            Gui.Status(_status);
            Gui.Status("Other systems (cook/sushi) level up via in-game buttons — use Freeze money.");
        }

        private void Repeat(string typeName, int times)
        {
            int last = 0;
            for (int i = 0; i < times; i++) last = GameReflection.InvokeOnEntities(typeName, "LevelUp");
            _status = last > 0 ? typeName + " LevelUp x" + times : "no live " + typeName + " (enter that area first)";
        }

        private void UnlockScene()
        {
            int id = 0; int.TryParse(_scene, out id);
            _status = GameReflection.TryInvoke("AddUnlockScene", out _, id)
                ? "scene " + id + " unlocked"
                : "AddUnlockScene failed (in-game?)";
        }

        private void SetSushiLevel()
        {
            int n = GameReflection.InvokeOnEntities("CookController", "GmSetLevel", _sushiLevel);
            if (n == 0) n = GameReflection.InvokeOnEntities("CookController", "SetCookLevel", _sushiLevel);
            _status = n > 0 ? "sushi-bar level = " + _sushiLevel : "no live CookController (open the bar first)";
        }

        private void AddCookExp()
        {
            int n = GameReflection.InvokeOnEntities("CookController", "AddExp", _sushiExp);
            _status = n > 0 ? "cook exp +" + _sushiExp : "no live CookController (open the bar first)";
        }

        private void MaxAllSushi()
        {
            var cookT = GameReflection.FindType("CookController", "LGame.CookController");
            if (cookT == null) { _status = "CookController not found"; return; }
            var cooks = GameReflection.AllEntitiesOfType(cookT);
            if (cooks.Count == 0) { _status = "no live CookController (open the bar/restaurant first)"; return; }
            var upgrade = cookT.GetMethod("Upgrade", new[] { typeof(int), typeof(bool) });
            if (upgrade == null) { _status = "Upgrade(int,bool) missing"; return; }

            var ids = SushiIds();
            if (ids.Count == 0) { _status = "no sushi ids found in config"; return; }

            int levels = 0;
            foreach (var cook in cooks)
                foreach (var id in ids)
                    for (int i = 0; i < 80; i++)
                    {
                        bool ok;
                        try { ok = (bool)upgrade.Invoke(cook, new object[] { id, true }); } catch { break; }
                        if (!ok) break;
                        levels++;
                    }
            _status = "sushi maxed: " + levels + " levels over " + ids.Count + " items";
        }

        /// <summary>Distinct sushi ids from cfg.TbSushi.Instance.DataList.</summary>
        private static HashSet<int> SushiIds()
        {
            var set = new HashSet<int>();
            var tbT = GameReflection.FindType("cfg.TbSushi", "TbSushi");
            if (tbT == null) return set;
            object inst = null;
            var instP = tbT.GetProperty("Instance", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (instP != null) { try { inst = instP.GetValue(null, null); } catch { } }
            if (inst == null) return set;
            var listP = tbT.GetProperty("DataList");
            var list = listP != null ? listP.GetValue(inst, null) as IEnumerable : null;
            if (list == null) return set;

            foreach (var cfg in list)
            {
                if (cfg == null) continue;
                int id = GetCfgInt(cfg, "id");
                if (id != int.MinValue) set.Add(id);
            }
            return set;
        }

        private static int GetCfgInt(object cfg, string name)
        {
            var t = cfg.GetType();
            var p = t.GetProperty(name) ?? t.GetProperty(char.ToUpper(name[0]) + name.Substring(1));
            if (p != null) { try { return System.Convert.ToInt32(p.GetValue(cfg, null)); } catch { } }
            var f = t.GetField("<" + name + ">k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) { try { return System.Convert.ToInt32(f.GetValue(cfg)); } catch { } }
            return int.MinValue;
        }

        private void MaxDave()
        {
            var t = GameReflection.FindType("DaveController", "LGame.DaveController");
            if (t == null) { _status = "DaveController type not found"; return; }
            var es = GameReflection.AllEntitiesOfType(t);
            if (es.Count == 0) { _status = "no live DaveController (enter Dave/diver area)"; return; }

            var getMax = t.GetMethod("GetPartMaxLevel");   // (int)->int
            var setLvl = t.GetMethod("SetPartLevel");      // (int,int)
            if (getMax == null || setLvl == null) { _status = "Dave part methods missing"; return; }

            int done = 0;
            foreach (var dave in es)
                for (int partId = 1; partId <= 40; partId++)
                {
                    try
                    {
                        int max = System.Convert.ToInt32(getMax.Invoke(dave, new object[] { partId }));
                        if (max > 0) { setLvl.Invoke(dave, new object[] { partId, max }); done++; }
                    }
                    catch { }
                }
            _status = "Dave parts maxed: " + done;
        }

        private static int Count(string typeName)
        {
            var t = GameReflection.FindType(typeName, "LGame." + typeName);
            return t == null ? 0 : GameReflection.AllEntitiesOfType(t).Count;
        }

        private static string GetCookLevel()
        {
            var t = GameReflection.FindType("CookController", "LGame.CookController");
            if (t == null) return "?";
            var e = GameReflection.AllEntitiesOfType(t);
            if (e.Count == 0) return "-";
            try { return "" + t.GetProperty("Level").GetValue(e[0], null); } catch { return "?"; }
        }
    }
}
