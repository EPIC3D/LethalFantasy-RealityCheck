using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// The building closest to her height, standing beside her at its real size as a hologram.
    /// Part of the big tape (HoloScale), shown while "you at her size" (HoloTable) is on too.
    /// </summary>
    internal class HoloBuilding
    {
        private const double Smallest = 4, Reach = 2.5;   // from a house up, and only while the two are comparable
        private const float Beam = 0.0012f;               // half width of a main line, of the building's height

        private GameObject go;
        private Mesh mesh;
        private Material mat;
        private string shown;
        private float grownAt;
        private Vector3 away;
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Color> c = new List<Color>();
        private readonly List<int> faces = new List<int>(), lines = new List<int>();

        internal string Name => shown;
        internal double Metres { get; private set; }
        internal Vector3 Top { get; private set; }

        internal void Hide() { if (go != null && go.activeSelf) go.SetActive(false); shown = null; }

        /// <summary>Puts it beside her; false when nothing is near her height.</summary>
        internal bool Draw(Transform parent, Material like, Camera cam, Vector3 feet, float hu, double hm, double mpu, Color col)
        {
            string pick = Pick(hm, out double m);
            if (pick == null) { Hide(); return false; }
            if (go == null) Make(parent, like);
            if (pick != shown) { shown = pick; Metres = m; Fill(HoloModels.For(pick)); grownAt = Time.unscaledTime; }
            if (!go.activeSelf) go.SetActive(true);

            float h = (float)(m / mpu);
            // to her left as you see her (the tape is on the right), square to the line between you two, so it
            // stays put while you look around; right below her that line is lost, so the last one is kept
            Vector3 to = Vector3.ProjectOnPlane(feet - cam.transform.position, Vector3.up);
            if (away == Vector3.zero || to.magnitude > 0.1f * hu) away = to.sqrMagnitude > 1e-6f ? to.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, away);
            Vector3 at = feet - side * (0.3f * hu + HoloModels.For(pick).width * 0.5f * h);

            float g = Mathf.Clamp01((Time.unscaledTime - grownAt) / 0.8f);
            g = 1f - (1f - g) * (1f - g) * (1f - g);
            var t = go.transform;
            t.position = at;
            t.rotation = Quaternion.LookRotation(away, Vector3.up);
            t.localScale = new Vector3(h, h * Mathf.Max(0.001f, g), h);
            mat.color = col;
            Top = at + Vector3.up * h;
            return true;
        }

        /// <summary>The nearest by ratio; the one already up stays until another is clearly nearer.</summary>
        private string Pick(double hm, out double metres)
        {
            string best = null; double bd = System.Math.Log(Reach); metres = 0;
            foreach (var (m, en) in Fmt.HeightMarks)
            {
                if (m < Smallest || !HoloModels.IsBuilding(en)) continue;
                double d = System.Math.Abs(System.Math.Log(hm / m)) - (en == shown ? 0.05 : 0);
                if (d < bd) { bd = d; best = en; metres = m; }
            }
            return best;
        }

        private void Make(Transform parent, Material like)
        {
            go = new GameObject("Building");
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "HoloBuilding" };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            mat = new Material(like) { name = "RealityCheck_HoloBuilding", renderQueue = 3999 };   // behind the tape and its labels
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { mat, mat };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // built once per building, one unit tall; the colour comes from the material
        private void Fill(HoloModel m)
        {
            v.Clear(); c.Clear(); faces.Clear(); lines.Clear();
            void Add(Vector3 p, float a, List<int> to) { to.Add(v.Count); v.Add(p); c.Add(new Color(1f, 1f, 1f, a)); }
            foreach (var p in m.tris) Add(p, 0.09f, faces);
            foreach (var e in m.edges)
            {
                float a = e.level == HoloModel.Main ? 1f : e.level == HoloModel.Detail ? 0.6f : 0.3f;
                Add(e.a, a, lines); Add(e.b, a, lines);   // always at least a pixel wide
                if (e.level != HoloModel.Main) continue;
                // two crossed strips, so a main line is a solid beam from close by
                Vector3 d = (e.b - e.a).normalized;
                Vector3 s = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized * Beam, u = Vector3.Cross(d, s);
                for (int k = 0; k < 2; k++)
                {
                    Vector3 o = k == 0 ? s : u;
                    Add(e.a - o, 0.5f, faces); Add(e.a + o, 0.5f, faces); Add(e.b + o, 0.5f, faces);
                    Add(e.a - o, 0.5f, faces); Add(e.b + o, 0.5f, faces); Add(e.b - o, 0.5f, faces);
                }
            }
            mesh.Clear();
            mesh.SetVertices(v); mesh.SetColors(c);
            mesh.subMeshCount = 2;
            mesh.SetIndices(faces, MeshTopology.Triangles, 0);
            mesh.SetIndices(lines, MeshTopology.Lines, 1);
            mesh.RecalculateBounds();
        }
    }
}
