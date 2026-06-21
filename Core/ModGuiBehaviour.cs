using UnityEngine;

namespace FishToDishMods.Core
{
    /// <summary>Owns Unity's OnGUI/Update for the IMGUI overlay (decoupled from MelonMod.OnGUI).</summary>
    public class ModGuiBehaviour : MonoBehaviour
    {
        private bool _wasOpen;

        private void Update()
        {
            var mod = Mod.Instance;
            if (mod == null || !mod.Ready) return;

            if (Input.GetKeyDown(mod.ToggleKey))
                Mod.Windows.MenuOpen = !Mod.Windows.MenuOpen;

            bool open = Mod.Windows.MenuOpen;
            if (open)
            {
                // Keep a usable cursor and make the transparent window solid to input.
                if (!Cursor.visible) Cursor.visible = true;
                if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
                UniWindowFix.SetInteractive(true);
            }
            else if (_wasOpen)
            {
                UniWindowFix.SetInteractive(false); // restore desktop-mascot click-through
            }
            _wasOpen = open;

            Mod.Windows.Update();
        }

        private void OnGUI()
        {
            var mod = Mod.Instance;
            if (mod == null || !mod.Ready) return;
            Mod.Windows.Draw();
        }
    }
}
