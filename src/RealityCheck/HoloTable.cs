using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// "You at her size": the well-known things she has outgrown, projected as small wire holograms in a
    /// row in front of you, shrunk by her size factor. A house as she sees it, Big Ben as she sees it …
    /// with you standing in for her. Rebuilt when her size, yours, her shoes or a setting changes.
    /// </summary>
    internal class HoloTable : MonoBehaviour
    {
        private const int MaxItems = 7;
        private static readonly Color WireBase = new Color(0.45f, 0.95f, 1f, 1f);
        private static readonly Color NextCol = new Color(1f, 0.8f, 0.35f, 1f);   // the next thing she will outgrow: gold
        private static Color Wire = WireBase;
        private static readonly Color SoleCol = new Color(1f, 0.45f, 0.75f, 1f);   // her foot: pink, apart from the cyan examples
        private const double LowFrom = 1000, LowTo = 2000, HighFrom = 8000, HighTo = 12000;   // cloud layers, metres
        private static readonly Color CloudCol = new Color(0.9f, 0.96f, 1f, 0.6f);
        private static readonly Color TapeCol = new Color(1f, 0.85f, 0.3f, 1f);
        private readonly List<(double angle, double r)> flight = new List<(double, double)>();
        // the small Earth stands still; only the see-through disc in it, and the text under it, turn to you
        private GameObject disc, earth;
        private Mesh discMesh, earthMesh;
        private Vector3 discFace;             // the way the disc was built to face
        private float earthRad;
        private readonly List<Vector3> earthV = new List<Vector3>();
        private readonly List<Color> earthC = new List<Color>(), earthNow = new List<Color>();
        private Vector3 earthSeen;            // the side its colours were made for
        private TextMeshPro turnLabel;
        private Vector3 turnAt;               // on the ground under the middle, from the anchor
        private float turnOut;
        private bool jeb;                     // now and then somebody is stranded up there
        private static readonly Color JebCol = new Color(0.55f, 1f, 0.6f, 1f);
        private GameObject pod;
        private Mesh podMesh;
        private TextMeshPro podLabel, timesLabel;   // timesLabel: how many times her hair goes around, at the rim of the Earth
        private float thick;   // extra parallel strokes make the 1-pixel lines bolder
        private static readonly Color Floor = new Color(0.35f, 0.85f, 1f, 0.3f);

        private GameObject root;
        private Mesh mesh;
        private TMP_FontAsset font;
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private Vector3 anchor, fwd, side;
        private static bool on;
        /// <summary>Switched on right now (the big tape then adds its real-size building).</summary>
        internal static bool Active => on;
        private int scene = -1;
        private float nextBuild, growStart = -10f, followUntil;
        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Color> c = new List<Color>();
        private readonly List<int> idx = new List<int>();
        private readonly List<int> faces = new List<int>();
        private float scale = 1f;   // your own size: shrunk (shrink house, enchantments) the whole table shrinks with you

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
                        Face(cam);
                        followUntil = 0;
                        nextBuild = 0;
                        scale = (float)Plugin.PlayerScale();
                        growStart = Time.unscaledTime;
                        jeb = new System.Random().Next(20) == 0;
                        // fonts belong to scenes: a font found in the lobby is gone in a mission, so start the labels afresh
                        foreach (var l in labels) if (l != null) { Destroy(l.fontMaterial); Destroy(l.gameObject); }
                        labels.Clear();
                        font = null;
                    }
                }
                int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (sc != scene) { scene = sc; on = false; }   // laid out in another scene: its spot and fonts are gone
                if (!on || PlayerDriver.LocalPlayer == null) { Show(false); return; }
                Show(true);   // first: a TextMeshPro added under an inactive parent never wakes up and fails on its font
                float ps = (float)Plugin.PlayerScale();
                if (Mathf.Abs(ps - scale) > 0.002f * scale)
                {
                    // you are changing size: the table keeps its size to you
                    scale = ps;
                    followUntil = Time.unscaledTime + 1.5f;
                }
                if (followUntil > 0)
                {
                    // and comes along, also a little after: the shrink house pushes you in through its door once you are small
                    anchor = PlayerDriver.LocalPlayer.transform.position;
                    if (Time.unscaledTime >= followUntil)
                    {
                        followUntil = 0;
                        if (Camera.main != null) Face(Camera.main);
                        nextBuild = 0;   // laid out afresh where you ended up, the way you look now
                    }
                }
                if (Time.unscaledTime >= nextBuild)
                {
                    // laid out again only when asked to (nextBuild = 0) or when something it shows has changed
                    bool asked = nextBuild <= 0;
                    nextBuild = Time.unscaledTime + 1f;
                    var g0 = Nearest();
                    var now = Shown(g0);
                    if (asked || !now.Equals(shown)) { shown = now; Build(g0); }
                }
                // on switching on, everything grows up out of the ground
                float g = Mathf.Clamp01((Time.unscaledTime - growStart) / 0.7f);
                g = 1f - (1f - g) * (1f - g) * (1f - g);
                root.transform.position = anchor;
                root.transform.localScale = new Vector3(scale, scale * Mathf.Max(0.001f, g), scale);
                Turn(Camera.main);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[HoloTable] " + e); on = false; Show(false); }
        }

        private void Face(Camera cam)
        {
            fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            side = Vector3.Cross(Vector3.up, fwd);
        }

        private void Turn(Camera cam)
        {
            if (cam == null) return;
            Vector3 eye = cam.transform.position;
            if (disc != null && disc.activeSelf)
            {
                Vector3 to = eye - disc.transform.position;
                if (to.sqrMagnitude > 1e-8f)
                {
                    disc.transform.rotation = Quaternion.LookRotation(to, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(discFace, Vector3.up));
                    // from close by a ball looks bigger than a disc through its middle
                    float near = Mathf.Min(0.95f, earthRad * scale / to.magnitude);
                    disc.transform.localScale = Vector3.one / Mathf.Sqrt(1f - near * near);
                    Shade(to.normalized, near);
                    if (timesLabel != null)
                    {
                        Vector3 right = Vector3.Cross(Vector3.up, -to).normalized;
                        timesLabel.transform.localPosition = disc.transform.localPosition + (right * 1.3f + Vector3.up * 0.06f) * earthRad;
                        timesLabel.transform.rotation = Quaternion.LookRotation(-to, Vector3.up);
                    }
                }
            }
            if (pod != null && pod.activeSelf && podLabel != null)
            {
                // round the Earth in 24 seconds, tumbling slowly
                float t = Time.unscaledTime, a = t * 2f * Mathf.PI / 24f;
                Vector3 at = Quaternion.Euler(28f, 0f, 12f) * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.3f * earthRad);
                pod.transform.localPosition = earth.transform.localPosition + at;
                pod.transform.localRotation = Quaternion.Euler(t * 25f, t * 14f, 0f);
                podLabel.transform.localPosition = pod.transform.localPosition - Vector3.up * (0.09f * earthRad);
                Vector3 look = podLabel.transform.position - eye;
                if (look.sqrMagnitude > 1e-8f) podLabel.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                Vector3 to = (eye - earth.transform.position).normalized;
                float z = Vector3.Dot(at, to);
                podLabel.alpha = z < 0 && (at - to * z).magnitude < earthRad ? 0.2f : 1f;   // behind the Earth
            }
            if (turnLabel != null)
            {
                Vector3 to = Vector3.ProjectOnPlane(eye - root.transform.TransformPoint(turnAt), Vector3.up).normalized;
                if (to.sqrMagnitude < 0.5f) return;   // you stand right on it
                turnLabel.transform.localPosition = turnAt + to * turnOut;
                turnLabel.transform.rotation = Quaternion.LookRotation(Vector3.down, -to);
            }
        }

        /// <summary>What is behind the Earth, seen from here, shines through faintly.</summary>
        private void Shade(Vector3 to, float near)
        {
            Vector3 seen = to * (1f + near);
            if ((seen - earthSeen).sqrMagnitude < 0.001f) return;   // under ~2 degrees
            earthSeen = seen;
            earthNow.Clear();
            for (int i = 0; i < earthV.Count; i++)
            {
                Color col = earthC[i];
                float z = Vector3.Dot(earthV[i], to);
                if (z < earthRad * near && (earthV[i] - to * z).magnitude < earthRad * 1.01f) col.a *= 0.22f;
                earthNow.Add(col);
            }
            earthMesh.SetColors(earthNow);
        }

        /// <summary>Takes what was drawn since these marks out of the table, into a part of its own around its middle.</summary>
        private void Part(ref GameObject go, ref Mesh m, int v0, int i0, int f0, Vector3 middle)
        {
            if (go == null)
            {
                go = new GameObject("Part");
                go.transform.SetParent(root.transform, false);
                m = new Mesh { name = "HoloPart", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = root.GetComponent<MeshRenderer>().sharedMaterials;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            var gv = v.GetRange(v0, v.Count - v0); var gc = c.GetRange(v0, c.Count - v0);
            var gi = idx.GetRange(i0, idx.Count - i0); var gf = faces.GetRange(f0, faces.Count - f0);
            v.RemoveRange(v0, gv.Count); c.RemoveRange(v0, gc.Count); idx.RemoveRange(i0, gi.Count); faces.RemoveRange(f0, gf.Count);
            for (int i = 0; i < gv.Count; i++) gv[i] -= middle;
            for (int i = 0; i < gi.Count; i++) gi[i] -= v0;
            for (int i = 0; i < gf.Count; i++) gf[i] -= v0;
            m.Clear();
            m.SetVertices(gv);
            m.SetColors(gc);
            m.subMeshCount = 2;
            m.SetIndices(gf, MeshTopology.Triangles, 0);
            m.SetIndices(gi, MeshTopology.Lines, 1);
            m.RecalculateBounds();
            go.transform.localPosition = middle - anchor;
            go.SetActive(true);
            if (go == earth) { earthV.Clear(); earthV.AddRange(gv); earthC.Clear(); earthC.AddRange(gc); earthSeen = Vector3.zero; }
        }

        private void Show(bool s) { if (root != null && root.activeSelf != s) root.SetActive(s); }

        private void Make()
        {
            root = new GameObject("RealityCheck_HoloTable");
            DontDestroyOnLoad(root);
            mesh = new Mesh { name = "HoloTable", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = root.AddComponent<MeshRenderer>();
            var sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { name = "RealityCheck_HoloTable", renderQueue = 4000 };
            mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);   // drawn over grass and ground
            mr.sharedMaterials = new[] { mat, mat };   // see-through faces, then the lines
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        internal static TMP_FontAsset FindFont()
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
            l.alpha = 1f;
            return l;
        }

        // the things that are not objects you could stand next to, and the Great Pyramid: far wider than tall, it would bury the row
        private static bool Skip(string n) => n != HoloModels.Airliner && (n.Contains("Pyramid") || n.Contains("height") || n.Contains("layer") || n.Contains("balloon") || n.Contains("skydive") || n.Contains("stratosphere") || n.Contains("space"));
        private static string Caption(string n, bool next) => (next ? "Next: " : "") + char.ToUpperInvariant(n[0]) + n.Substring(1);

        private (Giantess, double, double, float, string, WeightUnits, bool) shown;

        /// <summary>All that the table depends on: who, her height and body, your size, her shoes, the settings.</summary>
        private static (Giantess, double, double, float, string, WeightUnits, bool) Shown(Giantess g)
        {
            if (g == null) return default;
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            return (g, System.Math.Round(System.Math.Log(Plugin.RealHeightOf(g)) * 500), body.height * 1000 + body.mass, (float)Plugin.PlayerScale(),   // her height in steps of 0.2%
                Footwear.LiftNote(g) + Footwear.LiftM(g), Plugin.Units.Value, Plugin.HoloThrowOn.Value);
        }

        private Giantess Nearest()
        {
            Giantess g = null; float best = float.MaxValue;
            foreach (var x in PausePanel.Giantesses())
            {
                float d = (x.transform.position - anchor).sqrMagnitude;
                if (d < best) { best = d; g = x; }
            }
            return g;
        }

        private void Build(Giantess g)
        {
            if (root == null) Make();
            root.transform.position = anchor;   // laid out at full size around the anchor; Update then scales it to you
            root.transform.localScale = Vector3.one;
            v.Clear(); c.Clear(); idx.Clear(); faces.Clear();
            if (disc != null) disc.SetActive(false);
            if (earth != null) earth.SetActive(false);
            if (pod != null) pod.SetActive(false);
            podLabel = null; timesLabel = null;
            turnLabel = null;
            int li = 0;
            if (g != null)
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                // This world is built in true metres: its doors are 2.08 × 0.98 units. The game's size number runs
                // about 1.6× larger, so her true height comes from TrueScale.
                double mpu = 1;
                double hm = Plugin.RealHeightOf(g);   // standing height from her mesh, whatever she is doing
                double k = System.Math.Max(1e-4, hm / body.height);   // below 1 when she is tiny (shrunk along with you): things tower over her
                var u = Plugin.Units.Value;

                // the biggest things she has outgrown, each at most about half the size of the one before
                var pick = new List<(double m, string en)>();
                var hs = Fmt.HeightMarks;
                for (int i = hs.Length - 1; i >= 0 && pick.Count < MaxItems; i--)
                {
                    var (m, en) = hs[i];
                    if (Skip(en) || m > hm * 1.02 || m / k < 0.05) continue;   // under ~5 cm at her size: a dot, not worth a label
                    // the plane hangs in the air: it does not push out the mountain next to it
                    if (pick.Count > 0 && pick[pick.Count - 1].en != HoloModels.Airliner && pick[pick.Count - 1].m / m < 1.8) continue;
                    pick.Add((m, en));
                }
                pick.Reverse();   // small on the left, big on the right
                // and the next thing she has not reached yet, at the far right
                string nextEn = null;
                foreach (var (m, en) in hs)
                    if (!Skip(en) && m > hm * 1.02) { pick.Add((m, en)); nextEn = en; break; }
                // you first, at the size you are now: to her you are that small, or just as tall as ever when you shrank together
                pick.RemoveAll(p => p.en.Contains("adult"));
                pick.Insert(0, (YouHeight * Plugin.PlayerScale(), "you"));
                // when she is tiny and you are not, you would stand 17 m tall: then the whole row is a smaller model of it
                double biggest = 0; foreach (var p in pick) biggest = System.Math.Max(biggest, p.m / k);
                double fit = System.Math.Max(1, biggest / 5.5), kd = k * fit;
                // in a row in front of you, two metres away, each standing on its own spot
                float Unit(double metres) => (float)(metres / mpu);
                float x0 = 0;
                float gap = Unit(0.4);
                var spots = new List<(float x, float w, float h, string en, double m)>();
                foreach (var (m, en) in pick)
                {
                    float h = Unit(m / kd), w = h * Width(en);
                    float fs0 = Mathf.Clamp(h * 0.12f, Unit(0.09), Unit(0.6));
                    float slot = Mathf.Max(w, (en.Length + (en == nextEn ? 6 : 0)) * 0.6f * fs0, Unit(0.15));   // the name lies flat under it: keep names apart
                    spots.Add((x0 + slot / 2, w, h, en, m));
                    x0 += slot + gap;
                }
                thick = Unit(0.004);
                float tall = 0, top = 0; foreach (var s in spots) { tall = Mathf.Max(tall, s.h); top = Mathf.Max(top, s.h + 2.6f * Mathf.Clamp(s.h * 0.12f, Unit(0.09), Unit(0.6))); }
                double realFoot = body.footL * hm;
                float fl = Unit(realFoot / kd);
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
                    var md = HoloModels.For(s.en);
                    float front = Mathf.Max(md != null ? md.depth * s.h / 2 : s.w / 2, fl * 0.55f) + fs * 0.3f;
                    l.transform.position = basePos - fwd * front + Vector3.up * lift;
                    l.transform.rotation = flat;
                    maxFront = Mathf.Max(maxFront, front + fs * 2.2f);
                    l.text = Caption(s.en, isNext);
                    l.color = s.en == "you" ? Color.white : isNext ? NextCol : Wire;
                }
                // her own sole under every example: to her it is just her foot
                if (spots.Count > 0)
                {
                    float ffs = Mathf.Clamp(fl * 0.12f, Unit(0.09), Unit(0.3));
                    foreach (var sp in spots)
                        Sole1(start + side * sp.x + Vector3.up * 0.02f, fl, false);
                    var fl2 = Label(li++);
                    fl2.transform.localScale = Vector3.one * ffs;
                    fl2.transform.position = start + side * spots[0].x - side * (fl * 0.6f + ffs * 4f) + fwd * (ffs * 0.9f) + Vector3.up * lift;
                    fl2.transform.rotation = flat;
                    fl2.text = "Her foot";
                    fl2.color = SoleCol;
                }
                // a measuring tape at the left end, in metres at your size: 0–2 m, a tick every 10 cm; it would lie beside a model
                if (fit <= 1)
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
                float left = gap * 1.5f + 0.6f;   // how far the things left of the tape reach
                if (YouHeight * Plugin.PlayerScale() / k <= 0.002) Hair();
                if (Plugin.HoloThrowOn.Value) Throw();
                // you are a speck to her: one of her hairs left of the tape, as thick as it really is to you
                void Hair()
                {
                    double you = YouHeight * Plugin.PlayerScale();
                    float wide = (float)(HairWidth * k / Plugin.PlayerScale());   // the table is scaled with you: there you are always 1.7 m
                    float r = wide / 2, length = Mathf.Max(2.3f, 2 * wide);
                    Vector3 o = start - side * (left + 2 * r);
                    left += 2 * r + 0.9f;
                    const int rings = 16, around = 12;
                    Vector3 P(int ring, int i, float swell)
                    {
                        float a = i * 2 * Mathf.PI / around, y = length * ring / rings, bend = 0.06f * Mathf.Sin(y * 1.8f), s = r * swell;
                        return o + (side * (r + bend + Mathf.Cos(a) * s) + Vector3.up * y + fwd * (Mathf.Sin(a) * s));
                    }
                    Color face = SoleCol, thin = SoleCol; face.a = 0.1f; thin.a = 0.5f;
                    float keep = thick; thick = 0.003f;
                    // a hair is covered in scales, like a stack of cups: each ring swells a little to its rim
                    for (int j = 0; j < rings; j++)
                        for (int i = 0; i < around; i++)
                        {
                            Vector3 a = P(j, i, 1), b = P(j, i + 1, 1), d = P(j + 1, i + 1, 1.08f), e = P(j + 1, i, 1.08f);
                            foreach (var p in new[] { a, b, d, a, d, e }) { faces.Add(v.Count); v.Add(p); c.Add(face); }
                            if (j == 0) Line(a, b, SoleCol);
                            if (j == rings - 1) Line(e, d, SoleCol); else Line1(e, d, thin);
                            if (i % (around / 2) == 0) Line(a, e, SoleCol);
                        }
                    thick = keep;
                    var hl = Label(li++);
                    hl.transform.localScale = Vector3.one * 0.08f;
                    hl.transform.rotation = flat;
                    hl.transform.position = o + side * r - fwd * (r + 0.12f) + Vector3.up * lift;
                    hl.text = $"One hair of hers: {Fmt.Length(HairWidth * k, u)} thick\n<size=70%><alpha=#CC>to her it is {Fmt.Length(HairWidth, u)}, and you are {Fmt.Length(you / k, u)} tall";
                    hl.color = SoleCol;
                }
                // a small Earth with her fantasy throw over it: her strength grows with her, the air still brakes the ball
                void Throw()
                {
                    var st = SizeStats.Compute(body.height, body.mass, hm, body.footL, body.footW);
                    flight.Clear();
                    var (range, exit) = SizeStats.ThrowWithDrag(st.ThrowSpeedFantasy, st.BallSize, st.BallKg, st.ReleaseHeight, flight);
                    if (range < 100_000) return;   // a dot on the globe
                    bool gone = double.IsInfinity(range);
                    float big = Mathf.Clamp(Vector3.Distance(start - side * left, anchor) / 3.5f, 1f, 2.5f), rad = 0.6f * big;
                    Vector3 o = start - side * (left + rad * 1.5f) + Vector3.up * (rad * 1.35f);
                    double real = SizeStats.ThrowWithDrag(st.ThrowSpeedReal, st.BallSize, st.BallKg, st.ReleaseHeight).range;
                    string Far(double r) => double.IsInfinity(r) ? "leaves the Earth" : r > 6.28 * SizeStats.EarthRadius ? "all around the Earth" : Fmt.Length(r, u);
                    double laps = st.AllHair / SizeStats.EarthRound;
                    string Laps(double x) => (x < 1 ? Fmt.Num(x * 100) + "% of the way" : Fmt.Num(x) + " times") + " around the Earth";
                    string more = $"\n<size=70%><alpha=#CC>a baseball to her size: {Fmt.Length(st.BallSize, u)}, {Fmt.Mass(st.BallKg, u)} (like {Fmt.WithArticle(Fmt.LikeMass(st.BallKg))})\nfor real only {Fmt.Length(real, u)}\nyou instead of the ball: {Far(st.ThrowPlayer(st.ThrowSpeedFantasy).range)}\n<color=#FFD94D>all her hair end to end: {Fmt.Length(st.AllHair, u)}, {Laps(laps)}</color>";
                    string way = Far(range);
                    if (gone)
                    {
                        var (far, years) = HoloSolar.Fly(exit);
                        way = HoloSolar.Reach(far) + (years > 0 ? $", past Neptune in {(years < 2 ? Fmt.Num(years * 12) + " months" : Fmt.Num(years) + " years")}" : "");
                    }
                    int v0 = v.Count, i0 = idx.Count, f0 = faces.Count;
                    var (line, tri, toYou, _) = Stand(o, rad);
                    float keep = thick; thick = 0.003f * big;
                    HoloGlobe.Disc(line, tri);
                    Part(ref disc, ref discMesh, v0, i0, f0, o);
                    discFace = toYou;
                    HoloGlobe.Build(line);
                    double felt = st.StepFeltDistance > 30_000 ? st.StepFeltDistance : 0;   // below that a dot on the globe
                    HoloGlobe.Path(flight, !gone, st.HorizonKm * 1000 / SizeStats.EarthRadius, felt / SizeStats.EarthRadius, SoleCol, line);
                    HoloGlobe.Thread(laps, TapeCol, line);
                    double hour = st.WalkSpeedFantasy * 3600;
                    thick = 0.001f * big;   // small prints, fine strokes
                    // the prints about equally far apart at any size: 1, 2, 5, 10 … steps each
                    double most = 0.0055 * st.StepsRoundEarth, each = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(most)));
                    each *= most / each >= 5 ? 5 : most / each >= 2 ? 2 : 1;
                    HoloGlobe.Walk(System.Math.Min(1, hour / SizeStats.EarthRound), each / st.StepsRoundEarth, Color.white, line);
                    thick = keep;
                    Part(ref earth, ref earthMesh, v0, i0, f0, o);
                    earthRad = rad;
                    if (laps > 1)
                    {
                        timesLabel = Label(li++);
                        timesLabel.transform.localScale = Vector3.one * (0.09f * big);
                        timesLabel.text = $"×{Fmt.Num(laps)}"; timesLabel.color = TapeCol;
                    }
                    if (jeb)
                    {
                        // a small capsule: a blunt cone with a window
                        thick = 0.001f * big;
                        Color skin = Color.white; skin.a = 0.35f;
                        Vector3 P(int i, float w, float y) => new Vector3(Mathf.Cos(i * Mathf.PI / 4) * w, y, Mathf.Sin(i * Mathf.PI / 4) * w);
                        for (int i = 0; i < 8; i++)
                        {
                            Vector3 a = P(i, 0.05f, -0.035f), b = P(i + 1, 0.05f, -0.035f), d = P(i, 0.02f, 0.035f), e = P(i + 1, 0.02f, 0.035f);
                            line(a, b, Color.white, true); line(d, e, Color.white, true); line(a, d, Color.white, false);
                            Color f = i == 1 ? JebCol : skin;
                            tri(a, b, d, f); tri(b, e, d, f);
                        }
                        thick = keep;
                        Part(ref pod, ref podMesh, v0, i0, f0, o);
                        podLabel = Label(li++);
                        podLabel.transform.localScale = Vector3.one * (0.035f * big);
                        podLabel.text = "Jeb"; podLabel.color = JebCol;
                    }
                    Under(o, rad, big, toYou, $"Her throw (fantasy): {way}{more}\nthe ring where it starts: as far as she sees, {Fmt.Length(st.HorizonKm * 1000, u)}{(felt > 0 ? $"\n<color=#FF9933>people feel her step as far as {Fmt.Length(felt, u)}</color>" : "")}\n<color=#FFFFFF>an hour of walking (fantasy): {Fmt.Length(hour, u)}, one footprint = {Fmt.Round(each)} steps</color>");
                }
                // something round that stands facing you
                (System.Action<Vector3, Vector3, Color, bool> line, System.Action<Vector3, Vector3, Vector3, Color> tri, Vector3 toYou, Vector3 rt) Stand(Vector3 o, float rad)
                {
                    Vector3 toYou = Vector3.ProjectOnPlane(anchor - o, Vector3.up).normalized, rt = Vector3.Cross(toYou, Vector3.up);
                    if (Vector3.Dot(rt, side) < 0) rt = -rt;
                    Vector3 At(Vector3 p) => o + (rt * p.x + Vector3.up * p.y + toYou * p.z) * rad;
                    return ((a, b, col, strong) => { if (strong) Line(At(a), At(b), col); else Line1(At(a), At(b), col); },
                        (a, b, e, col) => { foreach (var p in new[] { a, b, e }) { faces.Add(v.Count); v.Add(At(p)); c.Add(col); } }, toYou, rt);
                }
                void Under(Vector3 o, float rad, float big, Vector3 toYou, string text)
                {
                    var l = Label(li++);
                    l.transform.localScale = Vector3.one * (0.055f * big);
                    l.transform.rotation = Quaternion.LookRotation(Vector3.down, -toYou);
                    l.transform.position = new Vector3(o.x, anchor.y, o.z) + toYou * (0.35f * rad) + Vector3.up * lift;
                    l.text = text; l.color = SoleCol;
                    turnLabel = l; turnAt = new Vector3(o.x - anchor.x, lift, o.z - anchor.z); turnOut = 0.35f * rad;
                }
                // the clouds she has her head in or above; at this size your eyes are at the height of hers
                if (hm >= LowFrom) Clouds(HoloModels.Cumulus, "Low clouds", LowFrom, LowTo);
                if (hm >= HighFrom) Clouds(HoloModels.Cirrus, "Cirrus clouds", HighFrom, HighTo);
                void Clouds(string kind, string name, double from, double to)
                {
                    float y = Unit(from / kd), h = Unit((to - from) / kd), w = h * HoloModels.For(kind).width;
                    int many = Mathf.Clamp(Mathf.RoundToInt(x0 / (w * 1.5f)), 1, 10);
                    Wire = CloudCol;
                    Vector3 lastAt = start;
                    for (int i = 0; i < many; i++)
                    {
                        // spread along the row, a little uneven in place and size, the same on every rebuild
                        float wob = Mathf.Sin(i * 2.4f + (float)from), s = 0.8f + 0.2f * Mathf.Cos(i * 1.7f);
                        lastAt = start + side * ((i + 0.5f + 0.2f * wob) * x0 / many) + fwd * (0.3f * wob * Mathf.Min(w, 1f)) + Vector3.up * y;
                        Model(HoloModels.For(kind), lastAt, h * s);
                    }
                    Wire = WireBase;
                    var cl = Label(li++);
                    float cs = Mathf.Clamp(h * 0.12f, Unit(0.09), Unit(0.2));
                    cl.text = $"{name} <alpha=#AA>{Fmt.Length(from, u)} – {Fmt.Length(to, u)}";
                    cl.color = CloudCol;
                    cl.transform.localScale = Vector3.one * cs;
                    cl.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                    // written in the last cloud; a thin layer has no room for it, so there it stands at the end of the row
                    cl.transform.position = h > Unit(0.4) ? lastAt + Vector3.up * (h * 0.12f + cs) : start + side * (x0 + gap + 9f * cs) + Vector3.up * (y + h / 2 + cs / 2);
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
            // the mesh is kept around the anchor so it can grow from the ground
            for (int i = 0; i < v.Count; i++) v[i] -= anchor;
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.subMeshCount = 2;
            mesh.SetIndices(faces, MeshTopology.Triangles, 0);
            mesh.SetIndices(idx, MeshTopology.Lines, 1);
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

        private const double HairWidth = 0.00007;   // m, as on the pause page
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
            var model = HoloModels.For(n);
            if (model != null) return model.width;
            if (n.Contains("adult") || n == "you") return 0.3f;
            if (n.Contains("curb")) return 2f;
            return 0.35f;
        }

        internal static bool IsMountain(string n) => n.StartsWith("Mount") || n.Contains("Mountain") || n.Contains("Matterhorn") || n.Contains("Mont ") || n.Contains("Kilimanjaro") || n.Contains("Denali");

        /// <summary>A building from HoloModels, or a simple wire shape: a person, a box.</summary>
        private void Shape(string n, Vector3 b, float w, float h)
        {
            Vector3 r = side * (w / 2), f = fwd * (w / 2), up = Vector3.up * h;
            var model = HoloModels.For(n);
            if (model != null) { Model(model, b, h); return; }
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
            // a box
            Vector3[] q = { b - r - f, b + r - f, b + r + f, b - r + f };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = q[i], z = q[(i + 1) % 4];
                Line(a, z, Wire); Line(a + up, z + up, Wire); Line(a, a + up, Wire);
            }
        }

        private void Model(HoloModel m, Vector3 b, float h)
        {
            Vector3 At(Vector3 p) => b + (side * p.x + Vector3.up * p.y + fwd * p.z) * h;
            Color face = Wire, thin = Wire, fine = Wire; face.a = 0.07f; thin.a = 0.5f * Wire.a; fine.a = 0.25f * Wire.a;
            // level of detail, by its size to you: a hand-sized one is only its outline, a waist-high one gets everything
            int lod = h > 0.6f ? HoloModel.Fine : h > 0.15f ? HoloModel.Detail : HoloModel.Main;
            foreach (var p in m.tris) { faces.Add(v.Count); v.Add(At(p)); c.Add(face); }
            float keep = thick; thick = Mathf.Min(thick, h * 0.008f);   // small ones would clot with full strokes
            foreach (var e in m.edges)
            {
                if (e.level > lod) continue;
                if (e.level == HoloModel.Main) Line(At(e.a), At(e.b), Wire);
                else Line1(At(e.a), At(e.b), e.level == HoloModel.Detail ? thin : fine);
            }
            thick = keep;
        }
    }
}
