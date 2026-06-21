using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MelonLoader;
using MelonLoader.Utils;

namespace FishToDishMods.Core
{
    /// <summary>
    /// One-shot resolution report for every member the windows use: found? static? declaring type?
    /// instance resolvable? settable? Written to UserData/FishToDishMods_diag.txt so cheat wiring can
    /// be verified without seeing the screen.
    /// </summary>
    public static class Probe
    {
        private static readonly string[] Methods =
        {
            "SetTotalMoney", "AddTotalMoney", "SubTotalMoney", "CallRefreshTotalMoney",
            "AddUnlockScene", "AddFishingSpeed", "AddFishSpeedCount", "AddActorSpeedCount",
            "_RefreshReward", "GetGoToFishPole", "GetEntity"
        };
        private static readonly string[] Fields =
        {
            "_moneyMaxValue", "DaveAiPullFishTime", "DaveAiPullFishDelay", "DaveShowClickCount",
            "DaveShowClickTime", "DaveHarvestFishCD", "DaveFishCheckCD", "NoLeaveReward"
        };
        private static readonly string[] Props =
        {
            "TotalMoney", "TotalMoneyStr", "MoneyMaxValue", "aquariumReward"
        };

        public static void Run()
        {
            if (!GameReflection.Bound) return;
            var sb = new StringBuilder();
            sb.AppendLine("# Fish to Dish mod — member resolution probe");
            sb.AppendLine();

            sb.AppendLine("## METHODS");
            foreach (var name in Methods)
            {
                var ms = GameReflection.FindMethods(name);
                if (ms.Count == 0) { sb.AppendLine($"  {name}: NOT FOUND"); continue; }
                foreach (var m in ms)
                {
                    string ps = string.Join(",", m.GetParameters().Select(p => p.ParameterType.Name).ToArray());
                    string inst = m.IsStatic ? "static" :
                        (GameReflection.ResolveInstance(m.DeclaringType) != null ? "inst OK" : "inst NULL");
                    sb.AppendLine($"  {name}({ps}) <- {m.DeclaringType?.Name} [{inst}]");
                }
            }

            sb.AppendLine();
            sb.AppendLine("## FIELDS");
            foreach (var name in Fields)
            {
                var fs = GameReflection.FindFields(name);
                if (fs.Count == 0) { sb.AppendLine($"  {name}: NOT FOUND"); continue; }
                foreach (var f in fs)
                {
                    string kind = f.IsLiteral ? "const" : f.IsInitOnly ? "readonly" : f.IsStatic ? "static" : "instance";
                    string val = "?";
                    try { val = "" + f.GetValue(f.IsStatic ? null : GameReflection.ResolveInstance(f.DeclaringType)); } catch (Exception e) { val = "ERR:" + e.Message; }
                    sb.AppendLine($"  {name} <- {f.DeclaringType?.Name} [{kind} {f.FieldType.Name}] = {val}");
                }
            }

            sb.AppendLine();
            sb.AppendLine("## PROPERTIES");
            foreach (var name in Props)
            {
                var p = GameReflection.FindProperty(name);
                if (p == null) { sb.AppendLine($"  {name}: NOT FOUND"); continue; }
                var getter = p.GetGetMethod(true);
                string val = "?";
                try { val = "" + p.GetValue(getter != null && getter.IsStatic ? null : GameReflection.ResolveInstance(p.DeclaringType), null); }
                catch (Exception e) { val = "ERR:" + e.Message; }
                sb.AppendLine($"  {name} <- {p.DeclaringType?.Name} [{p.PropertyType.Name} w={p.CanWrite}] = {val}");
            }

            try
            {
                var path = Path.Combine(MelonEnvironment.UserDataDirectory, "FishToDishMods_diag.txt");
                File.WriteAllText(path, sb.ToString());
                MelonLogger.Msg("[Probe] wrote " + path);
            }
            catch (Exception e) { MelonLogger.Warning("[Probe] " + e.Message); }
        }
    }
}
