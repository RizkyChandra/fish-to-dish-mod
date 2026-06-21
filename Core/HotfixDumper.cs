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
    /// The Hotfix assembly is anti-decompilation hardened (ILSpy can't read it) but Mono loads it
    /// fine. So we dump full, exact signatures from the live runtime to UserData/HotfixDump.txt.
    /// This is the ground truth used to wire up / refine the cheats.
    /// </summary>
    public static class HotfixDumper
    {
        private const BindingFlags Members =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.DeclaredOnly;

        public static string DumpPath =>
            Path.Combine(MelonEnvironment.UserDataDirectory, "HotfixDump.txt");

        public static void DumpOnce()
        {
            try
            {
                if (File.Exists(DumpPath)) return; // only the first run
                Dump();
            }
            catch (Exception e) { MelonLogger.Warning("[HotfixDumper] " + e.Message); }
        }

        public static string Dump()
        {
            if (!GameReflection.Bound) return null;
            var asm = GameReflection.Hotfix;
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }

            var sb = new StringBuilder();
            sb.AppendLine("# Hotfix assembly dump — exact signatures from live Mono runtime");
            sb.AppendLine("# types: " + types.Length);
            sb.AppendLine();

            foreach (var t in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
            {
                if (t.IsNested) continue; // listed under their declaring type below
                DumpType(sb, t, 0);
            }

            var path = DumpPath;
            File.WriteAllText(path, sb.ToString());
            MelonLogger.Msg("[HotfixDumper] wrote " + path + " (" + types.Length + " types)");
            return path;
        }

        private static void DumpType(StringBuilder sb, Type t, int indent)
        {
            string pad = new string(' ', indent * 2);
            string kind = t.IsEnum ? "enum" : t.IsValueType ? "struct" : t.IsInterface ? "interface" : "class";
            sb.Append(pad).Append(kind).Append(' ').Append(t.FullName);
            if (t.BaseType != null && t.BaseType != typeof(object) && !t.IsEnum)
                sb.Append(" : ").Append(t.BaseType.Name);
            sb.AppendLine();

            if (t.IsEnum)
            {
                foreach (var n in Enum.GetNames(t)) sb.Append(pad).Append("  = ").AppendLine(n);
                sb.AppendLine();
                return;
            }

            FieldInfo[] fields; PropertyInfo[] props; MethodInfo[] methods;
            try { fields = t.GetFields(Members); } catch { fields = new FieldInfo[0]; }
            try { props = t.GetProperties(Members); } catch { props = new PropertyInfo[0]; }
            try { methods = t.GetMethods(Members); } catch { methods = new MethodInfo[0]; }

            foreach (var f in fields)
                sb.Append(pad).Append("  field ").Append(St(f.IsStatic)).Append(Short(f.FieldType)).Append(' ').AppendLine(f.Name);

            foreach (var p in props)
                sb.Append(pad).Append("  prop  ").Append(Short(p.PropertyType)).Append(' ').AppendLine(p.Name);

            foreach (var m in methods)
            {
                if (m.IsSpecialName) continue; // skip get_/set_/op_ noise
                var ps = string.Join(", ", m.GetParameters().Select(p => Short(p.ParameterType) + " " + p.Name).ToArray());
                sb.Append(pad).Append("  method ").Append(St(m.IsStatic))
                  .Append(Short(m.ReturnType)).Append(' ').Append(m.Name).Append('(').Append(ps).AppendLine(")");
            }

            foreach (var nt in t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                DumpType(sb, nt, indent + 1);

            sb.AppendLine();
        }

        private static string St(bool isStatic) => isStatic ? "static " : "";
        private static string Short(Type t) => t == null ? "void" : t.Name;
    }
}
