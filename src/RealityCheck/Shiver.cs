using UnityEngine;

namespace RealityCheck
{
    /// <summary>Chilled body: the view trembles in short shivering bouts. Applied after the game has placed the
    /// camera and taken back before the next frame, so the game's own camera control is never changed.</summary>
    [DefaultExecutionOrder(10000)]
    internal class Shiver : MonoBehaviour
    {
        internal static double Amount;   // 0 … 1, set by the feel panel
        private Transform cam;
        private Quaternion applied = Quaternion.identity;

        private void Update() => Undo();

        private void LateUpdate()
        {
            Undo();
            if (Amount <= 0.01 || !Plugin.ColdShiver.Value || !Plugin.FeelEnabled.Value) return;
            var c = Camera.main;
            if (c == null) return;
            // Bouts of shivering: on for a few seconds, then calm.
            float bout = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 0.25f, 7.1f) * 2.2f - 0.7f);
            float deg = (float)Amount * bout * 0.6f;
            if (deg <= 0.005f) return;
            float t = Time.time * 28f;
            applied = Quaternion.Euler((Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 2 * deg, (Mathf.PerlinNoise(2.7f, t) - 0.5f) * 2 * deg, 0);
            cam = c.transform;
            cam.localRotation = cam.localRotation * applied;
        }

        private void Undo()
        {
            if (cam != null) cam.localRotation = cam.localRotation * Quaternion.Inverse(applied);
            cam = null;
            applied = Quaternion.identity;
        }
    }
}
