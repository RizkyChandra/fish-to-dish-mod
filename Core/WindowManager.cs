using System;
using System.Collections.Generic;
using UnityEngine;

namespace FishToDishMods.Core
{
    /// <summary>
    /// Holds the category windows and draws each as its own window. Dragging is handled manually
    /// (raw mouse events) instead of GUI.DragWindow, because this game's UniWindowController + global
    /// mouse hooks interfere with IMGUI's built-in window dragging.
    /// </summary>
    public class WindowManager
    {
        private readonly List<IModWindow> _windows = new List<IModWindow>();
        private readonly Dictionary<int, Rect> _rects = new Dictionary<int, Rect>();
        private const int BaseId = 0x5F15;
        private const float TitleH = 22f;

        private int _dragId = int.MinValue;
        private Vector2 _dragOffset;

        public bool MenuOpen = true;

        public IReadOnlyList<IModWindow> Windows => _windows;

        public void Register(IModWindow w)
        {
            _windows.Add(w);
        }

        public void Update()
        {
            for (int i = 0; i < _windows.Count; i++)
            {
                try { _windows[i].OnUpdate(); } catch { }
            }
        }

        public void Draw()
        {
            if (!MenuOpen) return;
            Gui.EnsureSkin();

            // Spawn centred on the game screen, with a small cascade so they don't fully overlap.
            EnsureRect(BaseId, Centered(210f, 40f + _windows.Count * 22f, 0));
            for (int i = 0; i < _windows.Count; i++)
            {
                var d = _windows[i].DefaultRect;
                EnsureRect(BaseId + 1 + i, Centered(d.width, d.height, i + 1));
            }

            HandleDrag();

            _rects[BaseId] = GUILayout.Window(BaseId, _rects[BaseId], DrawLauncher, "Fish to Dish — Mods");

            for (int i = 0; i < _windows.Count; i++)
            {
                if (!_windows[i].Visible) continue;
                int id = BaseId + 1 + i;
                int captured = i;
                _rects[id] = GUILayout.Window(id, _rects[id], _ => DrawWindow(captured), _windows[captured].Title);
            }

            // Keep every window's title bar on-screen (the game window can be small).
            var keys = new List<int>(_rects.Keys);
            foreach (var k in keys) _rects[k] = ClampToScreen(_rects[k]);
        }

        private static Rect ClampToScreen(Rect r)
        {
            float w = Screen.width, h = Screen.height;
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, w - 80f));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, h - TitleH));
            return r;
        }

        private void EnsureRect(int id, Rect def)
        {
            if (!_rects.ContainsKey(id)) _rects[id] = def;
        }

        /// <summary>A rect of the given size centred on the screen, offset by a cascade step.</summary>
        private static Rect Centered(float w, float h, int idx)
        {
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            float off = idx * 28f;
            return new Rect(cx - w * 0.5f + off, cy - h * 0.5f + off, w, h);
        }

        // ---- manual dragging (runs before the windows consume the event) ----

        private void HandleDrag()
        {
            var e = Event.current;
            if (e == null) return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                // topmost first: category windows are drawn after (on top of) the launcher.
                for (int i = _windows.Count - 1; i >= 0; i--)
                {
                    if (!_windows[i].Visible) continue;
                    int id = BaseId + 1 + i;
                    if (BeginDragIfInTitle(id, e)) return;
                }
                BeginDragIfInTitle(BaseId, e);
            }
            else if (e.type == EventType.MouseDrag && _dragId != int.MinValue && _rects.ContainsKey(_dragId))
            {
                var r = _rects[_dragId];
                r.x = e.mousePosition.x - _dragOffset.x;
                r.y = e.mousePosition.y - _dragOffset.y;
                _rects[_dragId] = r;
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                _dragId = int.MinValue;
            }
        }

        private bool BeginDragIfInTitle(int id, Event e)
        {
            var r = _rects[id];
            var title = new Rect(r.x, r.y, r.width, TitleH);
            if (!title.Contains(e.mousePosition)) return false;
            _dragId = id;
            _dragOffset = e.mousePosition - new Vector2(r.x, r.y);
            e.Use();
            return true;
        }

        // ---- window bodies (no GUI.DragWindow; dragging is manual) ----

        private void DrawLauncher(int id)
        {
            GUILayout.Space(2f);
            for (int i = 0; i < _windows.Count; i++)
                _windows[i].Visible = Gui.Toggle(_windows[i].Title, _windows[i].Visible);
            GUILayout.Space(2f);
            GUILayout.Label("Drag by title bar • F1 hides menu");
        }

        private void DrawWindow(int index)
        {
            var w = _windows[index];
            GUILayout.Space(2f);
            GUILayout.BeginVertical();
            try { w.DrawContents(); }
            catch (Exception ex) { Gui.Status("error: " + ex.Message); }
            GUILayout.EndVertical();
            if (GUILayout.Button("Close")) w.Visible = false;
        }
    }
}
