using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MelonLoader;

namespace FishToDishMods.Core
{
    /// <summary>
    /// Binds to the game's runtime-loaded "Hotfix" assembly and exposes name-based,
    /// null-guarded access to its types / methods / fields. Everything degrades gracefully:
    /// a missing member disables one feature, never the whole menu.
    /// </summary>
    public static class GameReflection
    {
        public static bool Bound { get; private set; }
        public static Assembly Hotfix { get; private set; }

        private static Type[] _types = new Type[0];
        private static readonly Dictionary<Type, object> _instanceCache = new Dictionary<Type, object>();
        private const BindingFlags Any =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        public static bool TryBind()
        {
            if (Bound) return true;
            var asm = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "Hotfix");
            if (asm == null) return false;

            Hotfix = asm;
            try { _types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { _types = ex.Types.Where(t => t != null).ToArray(); }

            Bound = true;
            MelonLogger.Msg($"[GameReflection] Bound to Hotfix ({_types.Length} types).");
            return true;
        }

        // ---- lookups -------------------------------------------------------

        public static Type FindType(params string[] names)
        {
            foreach (var n in names)
            {
                var t = _types.FirstOrDefault(x => x.FullName == n)
                     ?? _types.FirstOrDefault(x => x.Name == n);
                if (t != null) return t;
            }
            return null;
        }

        /// <summary>First method with the given name anywhere in the assembly (optionally by arg count).</summary>
        public static MethodInfo FindMethod(string name, int? argCount = null)
        {
            foreach (var t in _types)
            {
                MethodInfo m;
                try
                {
                    m = t.GetMethods(Any).FirstOrDefault(x =>
                        x.Name == name && (argCount == null || x.GetParameters().Length == argCount.Value));
                }
                catch { continue; }
                if (m != null) return m;
            }
            return null;
        }

        /// <summary>All methods with the given name across the whole assembly (every overload/owner).</summary>
        public static List<MethodInfo> FindMethods(string name)
        {
            var list = new List<MethodInfo>();
            foreach (var t in _types)
            {
                MethodInfo[] ms;
                try { ms = t.GetMethods(Any); } catch { continue; }
                foreach (var m in ms) if (m.Name == name) list.Add(m);
            }
            return list;
        }

        public static FieldInfo FindField(string name)
        {
            foreach (var t in _types)
            {
                FieldInfo f;
                try { f = t.GetField(name, Any); } catch { continue; }
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>All fields with the given name across the assembly (handles duplicate names).</summary>
        public static List<FieldInfo> FindFields(string name)
        {
            var list = new List<FieldInfo>();
            foreach (var t in _types)
            {
                FieldInfo f;
                try { f = t.GetField(name, Any); } catch { continue; }
                if (f != null && f.DeclaringType == t) list.Add(f);
            }
            return list;
        }

        public static PropertyInfo FindProperty(string name)
        {
            foreach (var t in _types)
            {
                PropertyInfo p;
                try { p = t.GetProperty(name, Any); } catch { continue; }
                if (p != null) return p;
            }
            return null;
        }

        // ---- instance resolution ------------------------------------------

        /// <summary>
        /// Best-effort resolve a live instance of a (non-static) type via common singleton
        /// patterns, then Unity scene lookup, with caching.
        /// </summary>
        public static object ResolveInstance(Type t)
        {
            if (t == null) return null;
            if (_instanceCache.TryGetValue(t, out var cached) && cached != null) return cached;

            // 1) Static singleton accessors: Instance/instance (Singleton<T>), Inst, etc.
            // FlattenHierarchy so inherited statics from a generic Singleton<T> base are found.
            const BindingFlags stat = BindingFlags.Public | BindingFlags.NonPublic |
                                      BindingFlags.Static | BindingFlags.FlattenHierarchy;
            foreach (var name in new[] { "Instance", "instance", "Inst", "I", "Default", "Current" })
            {
                var p = t.GetProperty(name, stat);
                if (p != null) { try { var v = p.GetValue(null, null); if (v != null) { _instanceCache[t] = v; return v; } } catch { } }
                var f = t.GetField(name, stat);
                if (f != null) { try { var v = f.GetValue(null); if (v != null) { _instanceCache[t] = v; return v; } } catch { } }
            }

            // 2) Entitas entity registry: LGame.Game.allEntities holds every live entity. Resolve
            //    fresh each time (entities come and go) — do NOT cache.
            var fromEntities = AllEntitiesOfType(t).FirstOrDefault();
            if (fromEntities != null) return fromEntities;

            // 3) A static field anywhere whose type is assignable to t (registry-style singleton).
            foreach (var owner in _types)
            {
                FieldInfo[] fields;
                try { fields = owner.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static); }
                catch { continue; }
                foreach (var f in fields)
                {
                    if (!t.IsAssignableFrom(f.FieldType)) continue;
                    try { var v = f.GetValue(null); if (v != null) { _instanceCache[t] = v; return v; } } catch { }
                }
            }

            // 4) Unity scene object.
            if (IsUnityObject(t))
            {
                try { return UnityEngine.Object.FindObjectOfType(t); } catch { }
            }

            return null;
        }

        private static FieldInfo _allEntitiesField;
        private static bool _allEntitiesSearched;

        /// <summary>Every live Entitas entity assignable to <paramref name="t"/> (via LGame.Game.allEntities).</summary>
        public static List<object> AllEntitiesOfType(Type t)
        {
            var result = new List<object>();
            if (!_allEntitiesSearched)
            {
                _allEntitiesSearched = true;
                var gameType = FindType("LGame.Game", "Game");
                _allEntitiesField = gameType?.GetField("allEntities",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            }
            if (_allEntitiesField == null) return result;

            try
            {
                var dict = _allEntitiesField.GetValue(null) as System.Collections.IDictionary;
                if (dict == null) return result;
                foreach (var v in dict.Values)
                    if (v != null && t.IsAssignableFrom(v.GetType())) result.Add(v);
            }
            catch { }
            return result;
        }

        /// <summary>
        /// Get a live FairyGUI view instance (e.g. "FUISceneBoatCom") via FUIViewManager.
        /// Tries generic GetView&lt;T&gt;()/FindView&lt;T&gt;() then non-generic GetView(viewName).
        /// </summary>
        public static object GetFuiView(string viewTypeName)
        {
            var vmType = FindType("FUIViewManager", "LGame.FUIViewManager");
            var viewType = FindType(viewTypeName, "LGame." + viewTypeName);
            if (vmType == null || viewType == null) return null;
            var vm = ResolveInstance(vmType);
            if (vm == null) return null;

            foreach (var gname in new[] { "GetView", "FindView" })
            {
                var g = vmType.GetMethods(Any).FirstOrDefault(m =>
                    m.Name == gname && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
                if (g == null) continue;
                try { var v = g.MakeGenericMethod(viewType).Invoke(vm, null); if (v != null) return v; } catch { }
            }

            // Fallback: GetView(string viewName) using the type's short name.
            var byName = vmType.GetMethods(Any).FirstOrDefault(m =>
                m.Name == "GetView" && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType == typeof(string));
            if (byName != null)
            {
                try { var v = byName.Invoke(vm, new object[] { viewType.Name }); if (v != null) return v; } catch { }
            }
            return null;
        }

        /// <summary>Invoke a no/!-arg method by name on a specific instance (best-effort).</summary>
        public static bool CallOn(object instance, string methodName, params object[] args)
        {
            if (instance == null) return false;
            var m = instance.GetType().GetMethods(Any).FirstOrDefault(x =>
                x.Name == methodName && x.GetParameters().Length == (args?.Length ?? 0));
            if (m == null) return false;
            try { m.Invoke(instance, args); return true; } catch { return false; }
        }

        /// <summary>Invoke a method on every live entity of the named type. Returns how many succeeded.</summary>
        public static int InvokeOnEntities(string typeName, string methodName, params object[] args)
        {
            var t = FindType(typeName, "LGame." + typeName);
            if (t == null) return 0;
            var m = t.GetMethods(Any).FirstOrDefault(x =>
                x.Name == methodName && x.GetParameters().Length == (args?.Length ?? 0));
            if (m == null) return 0;
            int n = 0;
            foreach (var e in AllEntitiesOfType(t))
            {
                try { m.Invoke(e, args); n++; } catch { }
            }
            return n;
        }

        private static bool IsUnityObject(Type t)
        {
            for (var b = t; b != null; b = b.BaseType)
                if (b.FullName == "UnityEngine.Object") return true;
            return false;
        }

        // ---- generic invoke / get / set -----------------------------------

        /// <summary>Find a method by name, resolve its instance if needed, and invoke it.</summary>
        public static object Invoke(string methodName, params object[] args)
        {
            var m = FindMethod(methodName, args?.Length ?? 0) ?? FindMethod(methodName);
            if (m == null) throw new MissingMethodException("Hotfix", methodName);
            object target = m.IsStatic ? null : ResolveInstance(m.DeclaringType);
            if (!m.IsStatic && target == null)
                throw new InvalidOperationException("no instance for " + m.DeclaringType?.Name + "." + methodName);
            return m.Invoke(target, args);
        }

        public static bool TryInvoke(string methodName, out object result, params object[] args)
        {
            try { result = Invoke(methodName, args); return true; }
            catch { result = null; return false; }
        }

        public static bool TryGetField(string name, out object value)
        {
            value = null;
            var f = FindField(name);
            if (f == null) return false;
            object target = f.IsStatic ? null : ResolveInstance(f.DeclaringType);
            if (!f.IsStatic && target == null) return false;
            try { value = f.GetValue(target); return true; } catch { return false; }
        }

        /// <summary>
        /// Set every settable field with this name (skipping const/readonly). Setting all duplicates
        /// guarantees the live copy is hit even when a same-named config constant also exists.
        /// </summary>
        public static bool TrySetField(string name, object value)
        {
            bool any = false;
            foreach (var f in FindFields(name))
            {
                if (f.IsLiteral || f.IsInitOnly) continue;            // const / readonly -> can't set
                object target = f.IsStatic ? null : ResolveInstance(f.DeclaringType);
                if (!f.IsStatic && target == null) continue;
                object converted = value;
                try { converted = System.Convert.ChangeType(value, f.FieldType); } catch { }
                try { f.SetValue(target, converted); any = true; }
                catch { try { f.SetValue(target, value); any = true; } catch { } }
            }
            return any;
        }

        public static bool TryGetProperty(string name, out object value)
        {
            value = null;
            var p = FindProperty(name);
            if (p == null || !p.CanRead) return false;
            var getter = p.GetGetMethod(true);
            object target = (getter != null && getter.IsStatic) ? null : ResolveInstance(p.DeclaringType);
            if ((getter == null || !getter.IsStatic) && target == null) return false;
            try { value = p.GetValue(target, null); return true; } catch { return false; }
        }

        public static bool TrySetProperty(string name, object value)
        {
            var p = FindProperty(name);
            if (p == null || !p.CanWrite) return false;
            var setter = p.GetSetMethod(true);
            object target = (setter != null && setter.IsStatic) ? null : ResolveInstance(p.DeclaringType);
            if ((setter == null || !setter.IsStatic) && target == null) return false;
            try { p.SetValue(target, System.Convert.ChangeType(value, p.PropertyType), null); return true; }
            catch
            {
                try { p.SetValue(target, value, null); return true; } catch { return false; }
            }
        }

        /// <summary>Find the single-parameter type of a method (for numeric conversion), or null.</summary>
        public static Type FirstParamType(string methodName)
        {
            var m = FindMethod(methodName, 1);
            return m?.GetParameters()[0].ParameterType;
        }

        public static bool HasMember(string name) =>
            FindMethod(name) != null || FindField(name) != null || FindProperty(name) != null;
    }
}
