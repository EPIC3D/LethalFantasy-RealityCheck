using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>Warm places on the map: the anvil forge (artifact crafter) and the cauldron fire.
    /// Each radiates like a small fire: ~1 kW of felt heat at 1 m, falling off with the square of the distance.</summary>
    internal static class Hearth
    {
        private static readonly List<(Transform t, double wm2)> spots = new List<(Transform, double)>();
        private static float nextScan;
        private static int scene = -1;
        private static int sceneScans;

        /// <summary>For the public API: each warm place and its felt heat at 1 m (W/m²).</summary>
        internal static IEnumerable<(Vector3, float)> Spots()
        {
            foreach (var (t, wm2) in spots) if (t != null) yield return (t.position, (float)wm2);
        }

        private static readonly List<Transform> forges = new List<Transform>();
        private static int lastForgeScene = -1, forgeCrafters = -1;
        private static readonly string[] ForgeNames = { "blacksmith_02", "blacksmith_03", "blacksmith_04", "forge", "furnace", "oven", "kiln", "fireplace", "hearth", "fire", "coal", "ember" };

        private static void FindForges(ArtifactCrafter[] crafters)
        {
            forges.Clear();
            if (crafters.Length == 0) return;
            void Consider(Transform t, string name)
            {
                foreach (var a in crafters)
                {
                    if (a == null || Vector3.Distance(t.position, a.transform.position) > 12f) continue;
                    if (forges.Exists(f => f != null && Vector3.Distance(f.position, t.position) < 1.5f)) return;   // one spot per fire
                    forges.Add(t);
                    Plugin.Log.LogInfo($"[Hearth] forge heat at '{name}'");
                    return;
                }
            }
            // warm lights (the forge glow) and parts named like a fire place, near an anvil
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
                if (l.type == LightType.Point && l.color.r > l.color.b + 0.2f) Consider(l.transform, "light " + l.name);
            foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                string n = r.name.ToLowerInvariant();
                if (!n.EndsWith("lod0")) continue;   // one of each part (the LOD copies sit in the same place)
                foreach (var k in ForgeNames) if (n.Contains(k)) { Consider(r.transform, r.name); break; }
            }
        }

        public static double Radiant(Vector3 you)
        {
            int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            // Whole-scene searches: on a scene change, then a few times while the level settles (crafters spawn
            // late), then only when a kept spot is gone. A fixed 10 s timer caused a periodic hitch.
            bool lost = false;
            foreach (var (t, _) in spots) if (t == null) { lost = true; break; }
            if (sc != scene) { scene = sc; sceneScans = 4; nextScan = 0; }
            if (lost || (sceneScans > 0 && Time.time > nextScan))
            {
                if (sceneScans > 0) sceneScans--;
                nextScan = Time.time + 5;
                bool newScene = sc != lastForgeScene;
                spots.Clear();
                var crafters = UnityEngine.Object.FindObjectsOfType<ArtifactCrafter>();
                // the forge itself (its fire, furnace, oven) next to the anvil: looked for once per level (a whole-scene
                // search), then kept; the anvil only counts when no forge part was found
                if (newScene || forgeCrafters != crafters.Length) { lastForgeScene = sc; forgeCrafters = crafters.Length; FindForges(crafters); }
                forges.RemoveAll(f => f == null);   // parts of an earlier level
                foreach (var f in forges) spots.Add((f, 500));
                if (forges.Count == 0) foreach (var a in crafters) spots.Add((a.transform, 600));
                foreach (var c in UnityEngine.Object.FindObjectsOfType<CauldronCrafter>()) spots.Add((c.transform, 350));
            }
            double sum = 0;
            foreach (var (t, wm2) in spots)
            {
                if (t == null) continue;
                double d = Math.Max(1, Vector3.Distance(you, t.position));
                sum += wm2 / (d * d);
            }
            return Math.Min(800, sum);
        }
    }
}
