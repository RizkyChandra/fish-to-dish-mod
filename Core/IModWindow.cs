using UnityEngine;

namespace FishToDishMods.Core
{
    /// <summary>One mod category = one draggable IMGUI window.</summary>
    public interface IModWindow
    {
        string Title { get; }

        /// <summary>Shown/hidden independently from the master menu toggle.</summary>
        bool Visible { get; set; }

        /// <summary>Initial window rect (position persists once dragged).</summary>
        Rect DefaultRect { get; }

        /// <summary>Draw the window body (called inside GUILayout.Window).</summary>
        void DrawContents();

        /// <summary>Per-frame logic (auto-clickers, multipliers re-apply, etc.).</summary>
        void OnUpdate();
    }
}
