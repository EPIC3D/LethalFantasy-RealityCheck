using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    internal enum SizeShown { Game, GameAndReal, Real }

    /// <summary>
    /// The game's size number (scale × meterPerScale, 30) runs about 1.6× larger than its own world, which is
    /// built in true metres (house doors 2.08 units, your eyes 1.58 units up). Her real height is her model's
    /// standing (rest pose) height in units, measured once per character from the mesh, crown to soles.
    /// </summary>
    internal static class TrueScale
    {
        // per character: the model is the same in every level, so it is measured once a session
        private static readonly Dictionary<CharacterType, float> unitsPerScale = new Dictionary<CharacterType, float>();
        private static readonly Dictionary<CharacterType, float> retryAt = new Dictionary<CharacterType, float>();
        private static readonly Dictionary<CharacterType, float> firstTry = new Dictionary<CharacterType, float>();
        private static readonly List<Vector3> verts = new List<Vector3>();

        internal static bool Skip(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("shoe") || n.Contains("heel") || n.Contains("sock") || n.Contains("boot") || n.Contains("sandal")
                || n.Contains("slipper") || n.Contains("geta") || n.Contains("pokkuri") || n.Contains("hat") || n.Contains("cap")
                || n.Contains("helmet") || n.Contains("hood") || n.Contains("crown");
        }

        /// <summary>Her standing height in units for scale 1 (0 if it cannot be measured yet: tried again 2 s later).</summary>
        internal static float UnitsPerScale(Giantess g)
        {
            var who = Plugin.CharacterOf(g);
            if (unitsPerScale.TryGetValue(who, out var u)) return u;
            if (retryAt.TryGetValue(who, out var t) && Time.unscaledTime < t) return 0;
            u = 0;
            float sc = g.scale;
            if (sc > 1e-4f)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || r.sharedMesh == null) continue;
                    if (Skip(r.name) || Skip(r.transform.parent != null ? r.transform.parent.name : "")) continue;
                    var m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale);
                    r.sharedMesh.GetVertices(verts);   // into a reused list: no new array per mesh
                    for (int i = 0; i < verts.Count; i++)
                    {
                        float y = m.MultiplyPoint3x4(verts[i]).y;
                        if (y < lo) lo = y; if (y > hi) hi = y;
                    }
                }
                verts.Clear();
                if (hi > lo) u = (hi - lo) / sc;
            }
            // While she grows her model lags behind the game's scale number, so one reading can be far off
            // (11 instead of 18.7 was seen). Keep it only when plausible and when a second reading 1 s later agrees.
            bool sane = u > 14f && u < 24f;
            bool agrees = sane && firstTry.TryGetValue(who, out var f0) && Mathf.Abs(u - f0) < 0.02f * u;
            if (!agrees)
            {
                if (sane) firstTry[who] = u; else firstTry.Remove(who);
                retryAt[who] = Time.unscaledTime + 1f;
                if (Plugin.Debug && u > 0) Plugin.Log.LogInfo($"[TrueScale] {Plugin.BodyOf(who).name}: reading {u:0.##} not kept yet");
                return 0;
            }
            firstTry.Remove(who);
            unitsPerScale[who] = u;
            if (Plugin.Debug) Plugin.Log.LogInfo($"[TrueScale] {Plugin.BodyOf(who).name}: {u:0.##} m per scale unit (the game counts {GameMetresPerScale():0.#})");
            return u;
        }

        internal static float GameMetresPerScale() => LootZoneManager.Instance != null ? LootZoneManager.Instance.meterPerScale : 30f;

        /// <summary>Real metres per game metre for her (about 0.62).</summary>
        internal static double Ratio(Giantess g)
        {
            float u = UnitsPerScale(g), mps = GameMetresPerScale();
            if (mps <= 0) return 1;
            return (u > 0 ? u : 18.6f) / mps;   // not measured yet (spawning): the usual ~18.6 m per scale unit
        }
    }
}
