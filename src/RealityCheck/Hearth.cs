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

        /// <summary>For the public API: each warm place and its felt heat at 1 m (W/m²).</summary>
        internal static IEnumerable<(Vector3, float)> Spots()
        {
            foreach (var (t, wm2) in spots) if (t != null) yield return (t.position, (float)wm2);
        }

        public static double Radiant(Vector3 you)
        {
            int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (sc != scene || Time.time > nextScan)
            {
                scene = sc; nextScan = Time.time + 10;
                spots.Clear();
                foreach (var a in UnityEngine.Object.FindObjectsOfType<ArtifactCrafter>()) spots.Add((a.transform, 600));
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
