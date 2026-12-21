using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// "You at her size": the well-known things she has outgrown, projected as small wire holograms in a
    /// row in front of you, shrunk by her size factor. A house as she sees it, Big Ben as she sees it …
    /// with you standing in for her. Rebuilt every few seconds while it is on (her size changes).
    /// </summary>
    internal class HoloTable : MonoBehaviour
    {
        private const int MaxItems = 7;
        private static readonly Color WireBase = new Color(0.45f, 0.95f, 1f, 1f);
        private static readonly Color NextCol = new Color(1f, 0.8f, 0.35f, 1f);   // the next thing she will outgrow: gold
        private static Color Wire = WireBase;
        private static readonly Color SoleCol = new Color(1f, 0.45f, 0.75f, 1f);   // her foot: pink, apart from the cyan examples
        private static readonly Color TapeCol = new Color(1f, 0.85f, 0.3f, 1f);
        private float thick;   // extra parallel strokes make the 1-pixel lines bolder
        private static readonly Color Floor = new Color(0.35f, 0.85f, 1f, 0.3f);

        private GameObject root;
        private Mesh mesh;
        private TMP_FontAsset font;
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private Vector3 anchor, fwd, side;
        private bool on;
        private int scene = -1;
        private float nextBuild, growStart = -10f;
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Color> c = new List<Color>();
        private readonly List<int> idx = new List<int>();

        private void Update()
        {
            try
            {
                if (Plugin.HoloTableKey.Value != KeyCode.None && Input.GetKeyDown(Plugin.HoloTableKey.Value) && !Ui.CraftingOpen() && !Ui.Typing())
                {
                    on = !on;
                    var pl = PlayerDriver.LocalPlayer; var cam = Camera.main;
                    if (on && pl != null && cam != null)
                    {
                        // laid out where you stand, facing the way you look
                        anchor = pl.transform.position;
                        fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                        if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
                        side = Vector3.Cross(Vector3.up, fwd);
                        nextBuild = 0;
                        growStart = Time.unscaledTime;
                        // fonts belong to scenes: a font found in the lobby is gone in a mission, so start the labels afresh
                        foreach (var l in labels) if (l != null) Destroy(l.gameObject);
                        labels.Clear();
                        font = null;
                    }
                }
                int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (sc != scene) { scene = sc; on = false; }   // laid out in another scene: its spot and fonts are gone
                if (!on || PlayerDriver.LocalPlayer == null) { Show(false); return; }
                Show(true);   // first: a TextMeshPro added under an inactive parent never wakes up and fails on its font
                if (Time.unscaledTime >= nextBuild) { nextBuild = Time.unscaledTime + 3f; Build(); }
                // on switching on, everything grows up out of the ground
                float g = Mathf.Clamp01((Time.unscaledTime - growStart) / 0.7f);
                g = 1f - (1f - g) * (1f - g) * (1f - g);
                root.transform.localScale = new Vector3(1f, Mathf.Max(0.001f, g), 1f);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[HoloTable] " + e); on = false; Show(false); }
        }

        private void Show(bool s) { if (root != null && root.activeSelf != s) root.SetActive(s); }

        private void Make()
        {
            root = new GameObject("RealityCheck_HoloTable");
            DontDestroyOnLoad(root);
            mesh = new Mesh { name = "HoloTable" };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            var sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "RealityCheck_HoloTable", renderQueue = 4000 };
            mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);   // drawn over grass and ground
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static TMP_FontAsset FindFont()
        {
            // a font the game is showing right now: its atlas and material are loaded
            foreach (var t in Object.FindObjectsOfType<TextMeshProUGUI>())
                if (t != null && t.font != null && t.font.material != null && t.font.atlasTexture != null) return t.font;
            return TMP_Settings.defaultFontAsset;
        }

        private TextMeshPro Label(int i)
        {
            while (labels.Count <= i)
            {
                var go = new GameObject("Label");
                go.transform.SetParent(root.transform, false);
                var t = go.AddComponent<TextMeshPro>();
                if (font == null || font.material == null) font = FindFont();
                if (font != null) t.font = font;
                t.alignment = TextAlignmentOptions.Top;
                t.enableWordWrapping = false;
                t.fontSize = 10f;
                t.rectTransform.pivot = new Vector2(0.5f, 1f);   // the text lies on the ground and runs towards you from this edge
                t.fontMaterial.EnableKeyword("OUTLINE_ON");
                t.outlineWidth = 0.15f;
                t.fontMaterial.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
                t.fontMaterial.renderQueue = 4001;
                t.outlineColor = new Color32(0, 25, 45, 255);   // a dark rim keeps it readable on bright ground
                labels.Add(t);
            }
            var l = labels[i];
            l.gameObject.SetActive(true);
            return l;
        }

        // the things that are not objects you could stand next to
        private static bool Skip(string n) => n.Contains("height") || n.Contains("layer") || n.Contains("balloon") || n.Contains("skydive") || n.Contains("stratosphere") || n.Contains("space");

        private void Build()
        {
            if (root == null) Make();
            Giantess g = null; float best = float.MaxValue;
            foreach (var x in PausePanel.Giantesses())
            {
                float d = (x.transform.position - anchor).sqrMagnitude;
                if (d < best) { best = d; g = x; }
            }
            v.Clear(); c.Clear(); idx.Clear();
            int li = 0;
            if (g != null)
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                // This world is built in true metres: its doors are 2.08 × 0.98 units. The game's size number runs
                // about 1.6× larger, so her true height comes from TrueScale.
                double mpu = 1;
                double hm = Plugin.RealHeightOf(g);   // standing height from her mesh, whatever she is doing
                double k = System.Math.Max(1, hm / body.height);
                var u = Plugin.Units.Value;

                // the biggest things she has outgrown, each at most about half the size of the one before
                var pick = new List<(double m, string en)>();
                var hs = Fmt.HeightMarks;
                for (int i = hs.Length - 1; i >= 0 && pick.Count < MaxItems; i--)
                {
                    var (m, en) = hs[i];
                    if (Skip(en) || m > hm * 1.02 || m / k < 0.05) continue;   // under ~5 cm at her size: a dot, not worth a label
                    if (pick.Count > 0 && pick[pick.Count - 1].m / m < 1.8) continue;
                    pick.Add((m, en));
                }
                pick.Reverse();   // small on the left, big on the right
                // and the next thing she has not reached yet, at the far right
                string nextEn = null;
                foreach (var (m, en) in hs)
                    if (!Skip(en) && m > hm * 1.02) { pick.Add((m, en)); nextEn = en; break; }
                // you first, at your own size: to her you are that small
                pick.RemoveAll(p => p.en.Contains("adult"));
                pick.Insert(0, (YouHeight, "you"));
                // in a row in front of you, two metres away, each standing on its own spot
                float Unit(double metres) => (float)(metres / mpu);
                float x0 = 0;
                float gap = Unit(0.4);
                var spots = new List<(float x, float w, float h, string en, double m)>();
                foreach (var (m, en) in pick)
                {
                    float h = Unit(m / k), w = h * Width(en);
                    float fs0 = Mathf.Clamp(h * 0.12f, Unit(0.09), Unit(0.6));
                    float slot = Mathf.Max(w, (en.Length + (en == nextEn ? 6 : 0)) * 0.6f * fs0, Unit(0.15));   // the name lies flat under it: keep names apart
                    spots.Add((x0 + slot / 2, w, h, en, m));
                    x0 += slot + gap;
                }
                thick = Unit(0.004);
                float tall = 0, top = 0; foreach (var s in spots) { tall = Mathf.Max(tall, s.h); top = Mathf.Max(top, s.h + 2.6f * Mathf.Clamp(s.h * 0.12f, Unit(0.09), Unit(0.6))); }
                double realFoot = body.footL * hm;
                float fl = Unit(realFoot / k);
                Quaternion flat = Quaternion.LookRotation(Vector3.down, fwd);   // lying on the ground, read from where you stood
                float lift = Unit(0.003);
                float maxFront = 0;
                Vector3 start = anchor + fwd * Mathf.Max(Unit(2), tall * 1.3f, x0 * 0.6f) - side * (x0 / 2);
                foreach (var s in spots)
                {
                    Vector3 basePos = start + side * s.x;
                    bool isNext = s.en == nextEn;
                    Wire = isNext ? NextCol : WireBase;
                    Shape(s.en, basePos, s.w, s.h);
                    Wire = WireBase;
                    var l = Label(li++);
                    float fs = Mathf.Clamp(s.h * 0.12f, Unit(0.09), Unit(0.6));
                    l.transform.localScale = Vector3.one * fs;   // fontSize 10 is about one unit tall
                    float front = Mathf.Max(s.w / 2, fl * 0.55f) + fs * 0.3f;
                    l.transform.position = basePos - fwd * front + Vector3.up * lift;
                    l.transform.rotation = flat;
                    maxFront = Mathf.Max(maxFront, front + fs * 2.2f);
                    l.text = (isNext ? "Next: " : "") + char.ToUpperInvariant(s.en[0]) + s.en.Substring(1);
                    l.color = s.en == "you" ? Color.white : isNext ? NextCol : Wire;
                }
                // her own sole under every example: to her it is just her foot
                if (spots.Count > 0)
                {
                    float ffs = Mathf.Clamp(fl * 0.12f, Unit(0.09), Unit(0.3));
                    foreach (var sp in spots)
                        if (!IsMountain(sp.en)) Sole1(start + side * sp.x + Vector3.up * 0.02f, fl, false);   // a mountain is drawn far too narrow: her sole would mislead there
                    var fl2 = Label(li++);
                    fl2.transform.localScale = Vector3.one * ffs;
                    fl2.transform.position = start + side * spots[0].x - side * (fl * 0.6f + ffs * 4f) + fwd * (ffs * 0.9f) + Vector3.up * lift;
                    fl2.transform.rotation = flat;
                    fl2.text = "Her foot";
                    fl2.color = SoleCol;


                }
                // a measuring tape at the left end, in true metres of this world: 0–2 m, a tick every 10 cm
                {
                    Vector3 t0 = start - side * (gap * 1.5f) + Vector3.up * 0.0f;
                    Line(t0, t0 + Vector3.up * Unit(2), TapeCol);
                    for (int cm = 10; cm <= 200; cm += 10)
                    {
                        float y = Unit(cm / 100.0), len = Unit(cm % 50 == 0 ? 0.08 : 0.04);
                        Line(t0 + Vector3.up * y, t0 + Vector3.up * y + side * len, TapeCol);
                        if (cm % 50 != 0) continue;
                        var tl = Label(li++);
                        tl.transform.localScale = Vector3.one * Unit(0.05);
                        tl.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                        tl.transform.position = t0 + Vector3.up * (y + Unit(0.025)) - side * Unit(0.12);
                        tl.text = Fmt.Length(cm / 100.0, u);
                        tl.color = TapeCol;
                    }
                }
                // the title on the ground, in front of the labels
                var t = Label(li++);
                float ts = Mathf.Max(Unit(0.08), x0 * 0.03f);
                t.transform.localScale = Vector3.one * ts;
                t.transform.position = start + side * (x0 / 2) - fwd * (maxFront + ts * 1.6f) + Vector3.up * lift;   // a clear row in front of the names
                t.transform.rotation = flat;
                t.text = $"<b>{HudPanel.Colored(body.name)}'s view</b>  <size=70%><alpha=#AA>you at her size, ×{Fmt.Num(k)}  ·  she stands {Fmt.Length(hm * (1 + Footwear.LiftM(g) / body.height), u)}{(Footwear.LiftNote(g) is string sn ? " " + sn : "")}";
                t.color = Color.white;
                Line(start - side * gap + Vector3.up * 0.01f, start + side * x0 + Vector3.up * 0.01f, Floor);
            }
            for (int i = li; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            root.transform.position = anchor;   // the mesh is kept around the anchor so it can grow from the ground
            for (int i = 0; i < v.Count; i++) v[i] -= anchor;
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetIndices(idx, MeshTopology.Lines, 0);
            mesh.RecalculateBounds();
        }

        // a right sole outline, length 1: heel at y = -0.5, big toe at +0.5, arch on the inner (left) side
        private static readonly Vector2[] Sole =
        {
            new Vector2(0.00f, -0.50f), new Vector2(0.10f, -0.47f), new Vector2(0.14f, -0.38f), new Vector2(0.15f, -0.20f),
            new Vector2(0.17f, 0.00f), new Vector2(0.20f, 0.16f), new Vector2(0.20f, 0.26f), new Vector2(0.17f, 0.31f),
            new Vector2(0.13f, 0.33f), new Vector2(0.10f, 0.37f), new Vector2(0.06f, 0.40f), new Vector2(0.02f, 0.43f),
            new Vector2(-0.03f, 0.46f), new Vector2(-0.09f, 0.50f), new Vector2(-0.15f, 0.49f), new Vector2(-0.18f, 0.42f),
            new Vector2(-0.18f, 0.28f), new Vector2(-0.14f, 0.15f), new Vector2(-0.07f, 0.00f), new Vector2(-0.06f, -0.15f),
            new Vector2(-0.11f, -0.32f), new Vector2(-0.11f, -0.43f), new Vector2(-0.07f, -0.49f),
        };

        private const double YouHeight = 1.70;   // the player's body: the camera sits 1.58 m above the ground, eyes are ~0.93 of a person's height

        private void Sole1(Vector3 c0, float fl, bool left)
        {
            float m = left ? -1f : 1f;
            for (int i = 0; i < Sole.Length; i++)
            {
                var p0 = Sole[i]; var p1 = Sole[(i + 1) % Sole.Length];
                Line(c0 + side * (m * p0.x * fl) + fwd * (p0.y * fl), c0 + side * (m * p1.x * fl) + fwd * (p1.y * fl), SoleCol);
            }
        }

        private void Line(Vector3 a, Vector3 b, Color col)
        {
            Line1(a, b, col);
            if (thick <= 0) return;
            Vector3 d1 = Vector3.up * thick, d2 = side * thick, d3 = fwd * thick;
            Line1(a + d1, b + d1, col); Line1(a + d2, b + d2, col); Line1(a + d3, b + d3, col);
        }
        private void Line1(Vector3 a, Vector3 b, Color col) { idx.Add(v.Count); v.Add(a); c.Add(col); idx.Add(v.Count); v.Add(b); c.Add(col); }

        // how wide each kind of thing is for its height
        private static float Width(string n)
        {
            if (IsMountain(n)) return 1.6f;
            if (n.Contains("Pyramid")) return 1.6f;
            if (n.Contains("adult") || n == "you") return 0.3f;
            if (n.Contains("Eiffel")) return 0.38f;
            if (n.Contains("curb")) return 2f;
            if (n.Contains("chair") || n.Contains("table")) return 1f;
            if (n.Contains("townhouse")) return 0.6f;   // narrow and tall: three storeys on a small plot
            if (n.Contains("house")) return 1.3f;
            if (n.Contains("Statue") || n.Contains("Mon.") || n.Contains("Skytree") || n.Contains("Burj") || n.Contains("Big Ben")) return 0.15f;
            return 0.35f;   // tower blocks, high-rises
        }

        private static bool IsMountain(string n) => n.StartsWith("Mount") || n.Contains("Mountain") || n.Contains("Matterhorn") || n.Contains("Mont ") || n.Contains("Kilimanjaro") || n.Contains("Denali");

        /// <summary>A simple wire shape of the right kind: a peak, a pyramid, a tapering tower, a person, a house or a box.</summary>
        private void Shape(string n, Vector3 b, float w, float h)
        {
            Vector3 r = side * (w / 2), f = fwd * (w / 2), up = Vector3.up * h;
            if (IsMountain(n) || n.Contains("Pyramid"))
            {
                Vector3 top = b + up;
                Vector3[] p = { b - r - f, b + r - f, b + r + f, b - r + f };
                for (int i = 0; i < 4; i++) { Line(p[i], p[(i + 1) % 4], Wire); Line(p[i], top, Wire); }
                return;
            }
            if (n.Contains("adult") || n == "you")
            {
                float hd = h * 0.12f;
                Vector3 hip = b + Vector3.up * h * 0.5f, neck = b + Vector3.up * (h - hd * 2);
                Line(b - r * 0.6f, hip, Wire); Line(b + r * 0.6f, hip, Wire); Line(hip, neck, Wire);
                Line(neck, neck - r - Vector3.up * h * 0.3f, Wire); Line(neck, neck + r - Vector3.up * h * 0.3f, Wire);
                for (int i = 0; i < 12; i++)
                {
                    float a0 = i * Mathf.PI / 6, a1 = (i + 1) * Mathf.PI / 6;
                    Vector3 cc = neck + Vector3.up * hd;
                    Line(cc + (side * Mathf.Cos(a0) + Vector3.up * Mathf.Sin(a0)) * hd, cc + (side * Mathf.Cos(a1) + Vector3.up * Mathf.Sin(a1)) * hd, Wire);
                }
                return;
            }
            if (n.Contains("Eiffel"))
            {
                Vector3 top = b + up; float t = 0.15f;
                Vector3[] p = { b - r - f, b + r - f, b + r + f, b - r + f };
                Vector3 mid = b + up * 0.35f;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 m = mid + (p[i] - b) * t * 2;
                    Line(p[i], m, Wire); Line(m, top, Wire); Line(p[i], p[(i + 1) % 4], Wire);
                    Line(m, mid + (p[(i + 1) % 4] - b) * t * 2, Wire);
                }
                return;
            }
            // slim landmarks: a tapering shaft and a point (Skytree, Burj: a spire; Big Ben, the Monument: a short cap)
            bool spire = n.Contains("Skytree") || n.Contains("Burj");
            if (spire || n.Contains("Big Ben") || n.Contains("Mon."))
            {
                float bodyH = spire ? 0.78f : 0.9f, shrink = spire ? 0.35f : 0.75f;
                Vector3[] p = { -r - f, r - f, r + f, -r + f };
                Vector3 top = b + up, sh = b + up * bodyH;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = b + p[i], z = b + p[(i + 1) % 4], a2 = sh + p[i] * shrink, z2 = sh + p[(i + 1) % 4] * shrink;
                    Line(a, z, Wire); Line(a2, z2, Wire); Line(a, a2, Wire); Line(a2, top, Wire);
                }
                if (spire)   // the observation decks
                    for (int k = 1; k < 3; k++)
                    {
                        float y = bodyH * (0.45f + 0.25f * k) / 1f, sc = Mathf.Lerp(1f, shrink, y / bodyH);
                        Vector3 c0 = b + up * y;
                        for (int i = 0; i < 4; i++) Line(c0 + p[i] * sc * 1.25f, c0 + p[(i + 1) % 4] * sc * 1.25f, Wire);
                    }
                return;
            }
            // a box; a house gets a roof
            bool house = n.Contains("house");
            float wallH = house ? h * 0.65f : h;
            Vector3[] q = { b - r - f, b + r - f, b + r + f, b - r + f };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = q[i], z = q[(i + 1) % 4], uw = Vector3.up * wallH;
                Line(a, z, Wire); Line(a + uw, z + uw, Wire); Line(a, a + uw, Wire);
            }
            if (house)
            {
                Vector3 r1 = b - f + up, r2 = b + f + up;
                Line(r1, r2, Wire);
                Line(q[0] + Vector3.up * wallH, r1, Wire); Line(q[1] + Vector3.up * wallH, r1, Wire);
                Line(q[3] + Vector3.up * wallH, r2, Wire); Line(q[2] + Vector3.up * wallH, r2, Wire);
                if (n.Contains("townhouse"))   // its storeys, so it does not read as a big barn
                    for (int k = 1; k < 3; k++)
                    {
                        Vector3 fl = Vector3.up * (wallH * k / 3f);
                        for (int i = 0; i < 4; i++) Line(q[i] + fl, q[(i + 1) % 4] + fl, Wire);
                    }
            }
        }
    }
}
