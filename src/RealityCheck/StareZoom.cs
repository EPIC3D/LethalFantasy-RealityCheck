using UnityEngine;

namespace RealityCheck
{
    /// <summary>Right click toggles staring: a small zoom, and your stare counts (see Stare).</summary>
    [DefaultExecutionOrder(10001)]
    internal class StareZoom : MonoBehaviour
    {
        /// <summary>Q or the mouse wheel button toggles it to stare (and staring is on).</summary>
        internal static bool Held;
        private static bool on;
        private static bool wasHeld;
        private float wheel;          // degrees zoomed out from the strongest earned zoom
        private const float WheelStep = 3f;
        private float baseFov = -1, current = -1, lastSet = -1;
        private Camera cam;

        private void LateUpdate()
        {
            try
            {
                bool calm = !PauseMenu.IsPaused && PlayerDriver.LocalPlayer != null && !Ui.CraftingOpen() && !Ui.Typing();
                // A toggle: one press of Q or the wheel button starts staring (zoom in), the next one stops it.
                if (!Plugin.StareOn.Value || PlayerDriver.LocalPlayer == null) on = false;
                else if (calm && (Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(2))) on = !on;
                Held = on && calm;
                var c = Camera.main;
                if (c != cam)
                {
                    Restore();   // the old camera gets its own view back
                    cam = c; baseFov = current = lastSet = -1;
                }
                if (cam == null) return;
                float fov = cam.fieldOfView;
                if (Mathf.Abs(fov - lastSet) > 0.01f) baseFov = fov;   // the game set it (or we never touched it)
                if (current < 0) current = baseFov;
                // A slight zoom at first, stronger as your rank with her grows.
                // Earned, not set: 55° at first, 10° at the top rank; the setting can only make it weaker.
                float want = Mathf.Min(baseFov, Mathf.Lerp(55f, 10f, Stare.RankShare(Stare.Current)));
                want = Mathf.Lerp(baseFov, want, Mathf.Clamp01(Plugin.StareZoomStrength.Value / 100f));
                // The mouse wheel moves the zoom within the unlocked range (from the game's view down to
                // the strongest zoom earned); it starts at the strongest each time you switch staring on.
                if (Held && !wasHeld) wheel = 0;
                wasHeld = Held;
                if (Held)
                {
                    float range = Mathf.Max(0, baseFov - want);
                    wheel = Mathf.Clamp(wheel - Input.mouseScrollDelta.y * WheelStep, 0, range);
                    want += wheel;
                }
                float target = Held ? want : baseFov;
                if (!Held && Mathf.Abs(current - baseFov) < 0.05f)
                {
                    // Zoom is over: leave the camera alone (if we were the last to set it, give the base back).
                    if (lastSet >= 0) cam.fieldOfView = baseFov;
                    current = baseFov; lastSet = -1;
                    return;
                }
                current = Mathf.Lerp(current, target, Mathf.Min(1, Time.unscaledDeltaTime * 10));
                cam.fieldOfView = current;
                lastSet = current;
            }
            catch { Held = false; try { Restore(); } catch { } }
        }

        private void OnApplicationQuit() { try { Stare.SaveNow(); } catch { } }

        private void Restore()
        {
            if (cam != null && lastSet >= 0 && baseFov > 0) cam.fieldOfView = baseFov;
            lastSet = -1;
        }
    }
}
