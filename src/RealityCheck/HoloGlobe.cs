using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// A small see-through Earth with the path of her (fantasy) throw over it, everything to one scale.
    /// The globe has radius 1 here: x to the right, y up, z towards the viewer.
    /// </summary>
    internal static class HoloGlobe
    {
        // coast lines, a point every few hundred km (longitude, latitude): just enough to be recognised
        private static readonly float[][] Coasts =
        {
            new float[] { -17,15, -10,29, -6,35.5f, 10,37, 20,31, 32,31, 43,12, 51,12, 40,-4, 40,-15, 33,-26, 27,-34, 18,-34, 12,-17, 9,0, 4,6, -8,4 },
            new float[] { -9,37, -9,43, -1,44, -4,48.5f, 8,54, 11,58, 6,59, 6,62, 15,69, 26,71, 41,67, 60,69, 75,73, 100,77, 115,74, 140,73, 170,70, 189,66, 178,62, 163,58, 157,51, 156,60, 142,59,
                135,54, 140,50, 130,43, 127,35, 122,40, 118,38, 122,31, 116,23, 108,21, 109,12, 104,10, 100,13, 103,2, 98,8, 94,17, 88,22, 80,14, 77,8, 73,18, 67,25, 57,26, 50,30, 57,24, 59,22, 52,16,
                43,13, 35,28, 35,33, 36,36, 27,37, 26,41, 23,37, 19,42, 13,45.5f, 18,40, 16,38, 9,44, 3,43, 0,39, -5,36 },
            new float[] { -168,66, -156,71, -130,70, -110,68, -95,72, -82,68, -94,59, -82,55, -79,52, -78,62, -65,59, -56,52, -66,45, -70,42, -76,35, -81,31, -80,25, -84,30, -97,27, -95,18, -87,21, -83,10,
                -79,9, -90,14, -105,20, -117,33, -124,40, -124,48, -135,59, -152,60, -165,55, -158,59 },
            new float[] { -79,9, -72,12, -60,8, -50,0, -35,-6, -39,-15, -48,-26, -58,-35, -65,-42, -69,-52, -74,-50, -73,-37, -70,-18, -81,-5 },
            new float[] { 114,-22, 122,-18, 131,-12, 136,-15, 142,-11, 146,-19, 153,-26, 150,-37, 141,-38, 132,-32, 116,-35 },
            new float[] { -73,78, -55,70, -50,61, -43,60, -22,70, -18,80, -35,83 },
            new float[] { -60,-64, -58,-75, -20,-73, 0,-70, 50,-67, 100,-66, 140,-67, 165,-72, 190,-78, 220,-75, 260,-72, 290,-70 },
            new float[] { -5,50, 1,51, -2,56, -4,58.5f, -6,56, -3,54 },
            new float[] { 131,32, 140,36, 142,45, 139,39 },
            new float[] { 109,1, 117,7, 118,1, 115,-4 },
            new float[] { 95,5, 106,-6, 101,0 },
            new float[] { 131,-1, 146,-6, 150,-10, 138,-8 },
            new float[] { 44,-20, 50,-13, 48,-25 },
            new float[] { 173,-35, 178,-38, 167,-46 },
        };
        private const float MidLon = 15, TiltDeg = 18;   // what faces you
        private static readonly Color Quake = new Color(1f, 0.6f, 0.2f, 1f);
        private static readonly Color Sea = new Color(0.45f, 0.95f, 1f, 1f), Land = new Color(0.55f, 1f, 0.6f, 1f);

        private static Vector3 On(float lon, float lat)
        {
            float a = (lon - MidLon) * Mathf.Deg2Rad, b = lat * Mathf.Deg2Rad, t = TiltDeg * Mathf.Deg2Rad;
            Vector3 p = new Vector3(Mathf.Cos(b) * Mathf.Sin(a), Mathf.Sin(b), Mathf.Cos(b) * Mathf.Cos(a));
            return new Vector3(p.x, p.y * Mathf.Cos(t) - p.z * Mathf.Sin(t), p.y * Mathf.Sin(t) + p.z * Mathf.Cos(t));
        }

        /// <summary>The see-through disc and its rim: the outline of a ball, as long as it is turned to the viewer.</summary>
        internal static void Disc(Action<Vector3, Vector3, Color, bool> line, Action<Vector3, Vector3, Vector3, Color> tri)
        {
            Color fill = Sea; fill.a = 0.1f;
            const int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2 * Mathf.PI / n, b = (i + 1) * 2 * Mathf.PI / n;
                Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0), q = new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0);
                tri(Vector3.zero, p, q, fill); line(p, q, Sea, true);
            }
        }

        /// <summary>A thin net every 30 degrees and the coasts.</summary>
        internal static void Build(Action<Vector3, Vector3, Color, bool> line)
        {
            Color net = Sea; net.a = 0.22f;
            for (int lon = 0; lon < 360; lon += 30) for (int lat = -90; lat < 90; lat += 10) line(On(lon, lat), On(lon, lat + 10), net, false);
            for (int lat = -60; lat <= 60; lat += 30) for (int lon = 0; lon < 360; lon += 10) line(On(lon, lat), On(lon + 10, lat), net, false);
            foreach (var c in Coasts)
                for (int i = 0; i < c.Length; i += 2) { int j = (i + 2) % c.Length; line(On(c[i], c[i + 1]), On(c[j], c[j + 1]), Land, true); }
        }

        /// <summary>A thread around the Earth, one lap at most.</summary>
        internal static void Thread(double laps, Color col, Action<Vector3, Vector3, Color, bool> line)
        {
            Quaternion lean = Quaternion.Euler(20f, 0f, -15f);   // it crosses the front below the throw
            float all = (float)(Math.Min(laps, 1) * 2 * Math.PI);
            Vector3 At(float t) => lean * new Vector3(Mathf.Sin(all * t - 1.4f), 0f, Mathf.Cos(all * t - 1.4f)) * 1.025f;
            int n = Math.Max(2, (int)Math.Ceiling(Math.Min(laps, 1) * 72));
            for (int i = 0; i < n; i++) line(At((float)i / n), At((i + 1f) / n), col, true);
        }

        /// <summary>Her footprints over the Earth, left and right in turn: a short stroke every so many laps.</summary>
        internal static void Walk(double laps, double each, Color col, Action<Vector3, Vector3, Color, bool> line)
        {
            Quaternion lean = Quaternion.Euler(10f, 0f, 50f);   // across the thread, not along it
            Vector3 At(double lap, float out_)
            {
                float a = (float)(lap * 2 * Math.PI) - 0.2f;   // in the middle of the side built to face you
                return lean * new Vector3(Mathf.Sin(a), 0.09f * (float)lap + out_, Mathf.Cos(a)).normalized * 1.012f;
            }
            int n = (int)Math.Min(600, laps / each);
            for (int i = 0; i < n; i++)
            {
                float o = i % 2 == 0 ? 0.007f : -0.007f;
                line(At(i * each, o), At(i * each + Math.Min(0.55 * each, 0.004), o), col, true);
            }
        }

        /// <summary>A throw, from the left to the right over the side that faces you.</summary>
        /// <param name="path">the flight: angle turned around the Earth (rad) and distance from its middle (Earth radii)</param>
        /// <param name="sight">how far she sees from where she throws (Earth radii): the ring at the start</param>
        /// <param name="quake">how far her step is felt from there (Earth radii), 0 = too small to draw</param>
        internal static void Path(List<(double angle, double r)> path, bool lands, double sight, double quake, Color Ball, Action<Vector3, Vector3, Color, bool> line)
        {
            if (path.Count < 2) return;
            float tilt = 25 * Mathf.Deg2Rad;
            Vector3 At(double angle, double r)
            {
                float a = (float)angle - 0.9f;
                return new Vector3(Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(tilt), Mathf.Cos(a) * Mathf.Cos(tilt)) * (float)r;
            }
            void Ring(Vector3 at, float size, Color col)
            {
                Vector3 up = at.normalized, u = Vector3.Cross(up, Vector3.up).normalized, w = Vector3.Cross(up, u);
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI / 12, b = (i + 1) * Mathf.PI / 12;
                    line(at + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * size, at + (u * Mathf.Cos(b) + w * Mathf.Sin(b)) * size, col, true);
                }
            }
            for (int i = 1; i < path.Count; i++)
            {
                if (path[i].r > 3 || path[i - 1].r > 3) continue;   // a long orbit would reach across the whole map
                Vector3 a = At(path[i - 1].angle, path[i - 1].r), b = At(path[i].angle, path[i].r);
                line(a, b, Ball, true);
            }
            Ring(At(0, 1) * Mathf.Cos((float)sight), Mathf.Sin((float)sight), Ball);
            if (quake > 0) Ring(At(0, 1) * Mathf.Cos((float)quake), Mathf.Sin((float)quake), Quake);
            Vector3 end = At(path[path.Count - 1].angle, path[path.Count - 1].r);
            if (lands) Ring(end, 0.045f, Ball);
            else
            {
                // an arrow: gone
                Vector3 d = (end - At(path[path.Count - 2].angle, path[path.Count - 2].r)).normalized, s = Vector3.Cross(d, Vector3.forward).normalized;
                line(end, end - d * 0.12f + s * 0.06f, Ball, true); line(end, end - d * 0.12f - s * 0.06f, Ball, true);
            }
        }
    }
}
