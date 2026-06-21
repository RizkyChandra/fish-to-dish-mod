using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishToDishMods.Core
{
    /// <summary>Small shared IMGUI helpers + a dark skin so the menu reads clearly over the game.</summary>
    public static class Gui
    {
        private static GUIStyle _header;
        private static GUIStyle _status;
        private static Texture2D _bg;
        private static bool _init;

        public static void EnsureSkin()
        {
            if (_init) return;
            _init = true;

            _bg = new Texture2D(1, 1);
            _bg.SetPixel(0, 0, new Color(0.07f, 0.08f, 0.10f, 0.95f));
            _bg.Apply();

            _header = new GUIStyle { fontStyle = FontStyle.Bold, fontSize = 13 };
            _header.normal.textColor = new Color(0.55f, 0.85f, 1f);

            _status = new GUIStyle { fontSize = 11, wordWrap = true };
            _status.normal.textColor = new Color(0.7f, 0.75f, 0.8f);
        }

        public static Texture2D WindowBg => _bg;

        public static void Header(string text)
        {
            EnsureSkin();
            GUILayout.Space(4f);
            GUILayout.Label(text, _header);
        }

        public static void Status(string text)
        {
            EnsureSkin();
            if (!string.IsNullOrEmpty(text)) GUILayout.Label(text, _status);
        }

        /// <summary>A labelled toggle row that returns the (possibly changed) value.</summary>
        public static bool Toggle(string label, bool value)
        {
            return GUILayout.Toggle(value, " " + label);
        }

        /// <summary>Button that runs an action and swallows/returns errors as a status string.</summary>
        public static bool Button(string label, Action action, ref string status)
        {
            if (GUILayout.Button(label))
            {
                try { action(); status = label + ": ok"; return true; }
                catch (Exception e) { status = label + " failed: " + e.Message; }
            }
            return false;
        }

        /// <summary>Labelled text field on one row.</summary>
        public static string LabeledField(string label, string value, float labelWidth = 90f)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(labelWidth));
            string r = GUILayout.TextField(value ?? string.Empty);
            GUILayout.EndHorizontal();
            return r;
        }

        /// <summary>
        /// Row that reads a game field's current value (via reflection) and lets the user set it.
        /// Only renders if the field exists; <paramref name="buffers"/> holds per-field edit text.
        /// </summary>
        public static void FieldRow(string fieldName, Dictionary<string, string> buffers, ref string status)
        {
            if (!GameReflection.TryGetField(fieldName, out var cur)) return;
            if (!buffers.ContainsKey(fieldName)) buffers[fieldName] = cur != null ? cur.ToString() : "";

            GUILayout.BeginHorizontal();
            GUILayout.Label(fieldName, GUILayout.Width(150f));
            buffers[fieldName] = GUILayout.TextField(buffers[fieldName], GUILayout.Width(80f));
            if (GUILayout.Button("Set", GUILayout.Width(44f)))
            {
                if (GameReflection.TrySetField(fieldName, ParseLike(buffers[fieldName], cur)))
                    status = fieldName + " set";
                else status = fieldName + " set failed";
            }
            GUILayout.Label(cur != null ? cur.ToString() : "null", GUILayout.Width(70f));
            GUILayout.EndHorizontal();
        }

        private static object ParseLike(string text, object current)
        {
            if (current is float || current == null) { if (float.TryParse(text, out var f)) return f; }
            if (current is double) { if (double.TryParse(text, out var d)) return d; }
            if (current is int) { if (int.TryParse(text, out var i)) return i; }
            if (current is long) { if (long.TryParse(text, out var l)) return l; }
            if (current is bool) { if (bool.TryParse(text, out var b)) return b; }
            return text;
        }

        /// <summary>Labelled float slider on one row.</summary>
        public static float Slider(string label, float value, float min, float max, float labelWidth = 110f)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label + " " + value.ToString("0.##"), GUILayout.Width(labelWidth + 40f));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return value;
        }
    }
}
