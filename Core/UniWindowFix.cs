using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using MelonLoader;

namespace FishToDishMods.Core
{
    /// <summary>
    /// This game runs as a transparent, borderless UniWindowController window with per-pixel
    /// click-through (driven by the global mouse hooks). On transparent areas the OS passes input
    /// straight through, so our IMGUI windows can't be clicked or dragged. While the menu is open we
    /// disable UniWindowController's hit-testing + click-through so the whole window accepts input,
    /// and restore the original behaviour when the menu closes.
    /// </summary>
    public static class UniWindowFix
    {
        private static object _ctrl;
        private static Type _type;
        private static MethodInfo _setClickThrough;
        private static FieldInfo _hitTestField;
        private static PropertyInfo _clickThroughProp;
        private static bool _origHitTest, _haveOrig, _resolved, _warned;

        private static bool Resolve()
        {
            if (_ctrl != null) return true;

            if (_type == null)
            {
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    try { _type = a.GetType("Kirurobo.UniWindowController"); } catch { _type = null; }
                    if (_type != null) break;
                }
            }
            if (_type == null) return false;

            try { _ctrl = UnityEngine.Object.FindObjectOfType(_type); } catch { _ctrl = null; }
            if (_ctrl == null) return false;

            const BindingFlags inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            _setClickThrough = _type.GetMethods(inst).FirstOrDefault(m =>
                m.Name == "SetClickThrough" && m.GetParameters().Length == 1 &&
                m.GetParameters()[0].ParameterType == typeof(bool));
            _hitTestField = _type.GetField("_isHitTestEnabled", inst) ?? _type.GetField("isHitTestEnabled", inst);
            _clickThroughProp = _type.GetProperty("isClickThrough", inst);

            if (!_resolved)
            {
                _resolved = true;
                MelonLogger.Msg("[UniWindowFix] UniWindowController bound (clickThrough=" +
                    (_setClickThrough != null || _clickThroughProp != null) + ", hitTest=" + (_hitTestField != null) + ").");
            }
            return true;
        }

        public static void SetInteractive(bool on)
        {
            try
            {
                if (!Resolve()) return;

                if (on)
                {
                    if (!_haveOrig && _hitTestField != null)
                    {
                        try { _origHitTest = (bool)_hitTestField.GetValue(_ctrl); _haveOrig = true; } catch { }
                    }
                    if (_hitTestField != null) _hitTestField.SetValue(_ctrl, false); // stop auto re-enabling click-through
                    ApplyClickThrough(false);                                        // make whole window solid to input
                }
                else
                {
                    ApplyClickThrough(false); // leave non-through; game re-evaluates once hit-test is back on
                    if (_hitTestField != null && _haveOrig) _hitTestField.SetValue(_ctrl, _origHitTest);
                }
            }
            catch (Exception e)
            {
                if (!_warned) { _warned = true; MelonLogger.Warning("[UniWindowFix] " + e.Message); }
            }
        }

        private static void ApplyClickThrough(bool through)
        {
            if (_setClickThrough != null) { _setClickThrough.Invoke(_ctrl, new object[] { through }); return; }
            if (_clickThroughProp != null && _clickThroughProp.CanWrite) _clickThroughProp.SetValue(_ctrl, through, null);
        }
    }
}
