using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Watches every giantess for a jump: her body rises, falls and stops. On landing both feet hit with the
    /// energy of her real fall (m·g·drop) – two hot prints. Works for any jump (angry jump, jump across the map).
    /// </summary>
    internal class JumpWatch : MonoBehaviour
    {
        private class State { public float lastY, peakY, groundY, upAt; public bool airborne; }
        private readonly Dictionary<Giantess, State> states = new Dictionary<Giantess, State>();
        private int scene = -1;

        private void Update()
        {
            try
            {
                int s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (s != scene) { scene = s; states.Clear(); }
                if (Time.deltaTime <= 0) return;
                foreach (var g in PausePanel.Giantesses())
                {
                    if (g == null || g.animator == null) continue;
                    var head = g.animator.GetBoneTransform(HumanBodyBones.Head);
                    var lf = g.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var rf = g.animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    if (head == null || lf == null || rf == null) continue;
                    float h = Mathf.Max(0.01f, head.position.y - Mathf.Min(lf.position.y, rf.position.y));   // her height, units
                    float feet = Mathf.Min(lf.position.y, rf.position.y);
                    if (!states.TryGetValue(g, out var st)) { states[g] = new State { lastY = feet, peakY = feet, groundY = feet }; continue; }
                    // In the air: both feet well above where she last stood (more than 10% of her height) – a walking stride never lifts both.
                    bool up = feet > st.groundY + 0.10f * h;
                    if (up)
                    {
                        if (!st.airborne) { st.airborne = true; st.peakY = feet; st.upAt = Time.time; }
                        st.peakY = Mathf.Max(st.peakY, feet);
                    }
                    else if (st.airborne)
                    {
                        st.airborne = false;
                        float drop = st.peakY - feet;
                        if (drop > 0.15f * h && Time.time - st.upAt > 0.4f)
                        {
                            LevelReport.Jump(g, drop * FeelPanel.lastMpu);
                            FeelPanel.AddJumpLanding(g, lf.position, drop);
                            FeelPanel.AddJumpLanding(g, rf.position, drop);
                        }
                    }
                    if (!st.airborne) st.groundY = Mathf.Lerp(st.groundY, feet, Mathf.Min(1, Time.deltaTime * 2));   // follows slopes and steps
                    st.lastY = feet;
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Jump] " + e.Message); enabled = false; }
        }
    }
}
