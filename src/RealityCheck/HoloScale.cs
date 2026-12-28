using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// A virtual measuring tape: a holographic ruler standing beside the giantess you look at, from her feet to
    /// the top of her head, with metre ticks and the well-known heights she has reached (a house, Big Ben,
    /// the Eiffel Tower …) marked on it. Toggled with a key (default H) or in the settings.
    /// </summary>
    internal class HoloScale : MonoBehaviour
    {
        private static readonly Color Holo = new Color(0.45f, 0.85f, 1f);
        private const int MaxLabels = 9;

        private GameObject root;
        private LineRenderer spine, ticks, scan, ring, mark, bodyTicks;
        private readonly List<TextMeshPro> labels = new List<TextMeshPro>();
        private TMP_FontAsset font;
        private float fontAt;
        private int scene = -1;
        private Material mat;
        private Giantess target;
        private float pickAt;
        private readonly HoloBuilding building = new HoloBuilding();

        private void Update()
        {
            try
            {
                if (Plugin.HoloKey.Value != KeyCode.None && Input.GetKeyDown(Plugin.HoloKey.Value) && !Ui.CraftingOpen() && !Ui.Typing())
                    Plugin.HoloScaleOn.Value = !Plugin.HoloScaleOn.Value;
                var cam = Camera.main;
                bool paused = PauseMenu.Instance != null && PauseMenu.Instance.parentGameObject != null && PauseMenu.Instance.parentGameObject.activeSelf;
                if (!Plugin.HoloScaleOn.Value || cam == null || paused) { Show(false); return; }
                if (Time.unscaledTime > pickAt) { pickAt = Time.unscaledTime + 0.5f; target = Pick(cam); }
                if (target == null || target.headTransform == null) { Show(false); return; }
                // fonts belong to scenes: a font found in the lobby is gone in a mission, so start the labels afresh
                int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (sc != scene)
                {
                    scene = sc; font = null;
                    foreach (var l in labels) if (l != null) { Destroy(l.fontMaterial); Destroy(l.gameObject); }
                    labels.Clear();
                }
                if (font == null || font.material == null)
                {
                    if (Time.unscaledTime < fontAt) { Show(false); return; }
                    fontAt = Time.unscaledTime + 1f;
                    font = HoloTable.FindFont();
                    if (font == null) { Show(false); return; }   // the game's texts are not up yet
                }
                Draw(cam, target);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Holo] " + e.Message); Show(false); Plugin.HoloScaleOn.Value = false; }   // the key can switch it on again
        }

        /// <summary>The giantess nearest the middle of the screen.</summary>
        private static Giantess Pick(Camera cam)
        {
            Giantess best = null; float bestA = 60f;
            foreach (var g in PausePanel.Giantesses())
            {
                if (g == null || g.headTransform == null) continue;
                Vector3 mid = Vector3.Lerp(g.transform.position, g.headTransform.position, 0.5f);
                float a = Vector3.Angle(cam.transform.forward, mid - cam.transform.position);
                if (a < bestA) { bestA = a; best = g; }
            }
            return best;
        }

        private void Show(bool on) { if (root != null && root.activeSelf != on) root.SetActive(on); }

        private void Make()
        {
            root = new GameObject("RealityCheck_HoloScale");
            DontDestroyOnLoad(root);
            // drawn over everything (seen through houses and hills), like a hologram in your eyes
            var sh = Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default");
            mat = new Material(sh) { name = "RealityCheck_Holo", renderQueue = 4000 };
            mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            spine = Line("Spine"); ticks = Line("Ticks"); scan = Line("Scan"); ring = Line("FootRing"); ring.loop = true; mark = Line("PartMark"); mark.loop = true; bodyTicks = Line("BodyTicks"); leaders = Line("Leaders"); gline = Line("GroundLine");
        }

        private LineRenderer Line(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = mat;
            l.useWorldSpace = true;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            l.receiveShadows = false;
            l.numCapVertices = 0;
            return l;
        }

        private TextMeshPro Label(int i)
        {
            while (labels.Count <= i)
            {
                var go = new GameObject("Label");
                go.transform.SetParent(root.transform, false);
                var t = go.AddComponent<TextMeshPro>();
                if (font != null) t.font = font;
                t.alignment = TextAlignmentOptions.Left;
                t.enableWordWrapping = false;
                t.richText = true;
                t.rectTransform.pivot = new Vector2(0, 0.5f);
                t.overflowMode = TextOverflowModes.Overflow;
                // seen through walls too: its own material, depth test off, drawn last
                var fm = t.fontMaterial;
                fm.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                if (fm.HasProperty("_ZTestMode")) fm.SetFloat("_ZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
                fm.renderQueue = 4001;
                labels.Add(t);
            }
            return labels[i];
        }

        private readonly List<(double m, string name)> marks = new List<(double, string)>();

        private void Draw(Camera cam, Giantess g)
        {
            if (root == null) Make();
            float t = Time.unscaledTime;
            // her size in world units and in metres
            Vector3 feet = g.transform.position;
            double hm = Plugin.HeightOf(g);
            var bodyH = Plugin.BodyOf(Plugin.CharacterOf(g)).height;
            double hShoe = hm * (1 + Footwear.LiftM(g) / bodyH);   // standing in her shoes: the tape; body sizes stay bare (hm)
            string shoeNote = Footwear.LiftNote(g);
            double mpu = Plugin.MetresPerUnit(g);   // fixed: her head moves when she crouches
            float hu = (float)System.Math.Max(0.01, hShoe / mpu);   // her standing height in units
            Show(true);
            Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            Vector3 toCam = Vector3.ProjectOnPlane(cam.transform.position - feet, Vector3.up).normalized;
            Vector3 b;
            // too close to her (under her, or she is simply huge): the tape can't stand beside her in view,
            // so it runs straight up through her middle instead
            float flat = Vector3.ProjectOnPlane(cam.transform.position - feet, Vector3.up).magnitude;
            if (flat < 0.45f * hu) b = feet;
            else b = feet + right * (0.26f * hu) + toCam * (0.1f * hu);
            Vector3 top = b + Vector3.up * hu;
            float dist = Vector3.Distance(cam.transform.position, Vector3.Lerp(b, top, 0.5f));
            float w = Mathf.Clamp(dist * 0.0025f, 0.002f * hu, 0.012f * hu);

            // a soft holographic flicker
            float flick = 0.82f + 0.1f * Mathf.Sin(t * 13f) * Mathf.Sin(t * 3.1f) + 0.08f * Mathf.PerlinNoise(t * 4f, 0);
            Color cPart = new Color(Holo.r, Holo.g, Holo.b, 0.75f * flick);   // the zoom target keeps full strength
            // while you zoom onto a part of her, the rest of the hologram fades away (and back when you let go)
            fade = Mathf.MoveTowards(fade, StareZoom.Held ? 0f : 1f, Time.unscaledDeltaTime * 4f);
            flick *= fade;
            Color c = new Color(Holo.r, Holo.g, Holo.b, 0.75f * flick);
            Color cDim = new Color(Holo.r, Holo.g, Holo.b, 0.35f * flick);

            spine.positionCount = 2;
            spine.SetPosition(0, b); spine.SetPosition(1, top);
            spine.startWidth = spine.endWidth = w;
            spine.startColor = spine.endColor = c;

            // metre ticks: a round step with about 10 of them, a long tick every 5
            // round steps in the units you chose (Imperial: whole feet / miles; Metric and Both: metres)
            double step = Plugin.Units.Value == WeightUnits.Imperial ? NiceStep(hShoe / 0.3048 / 10) * 0.3048 : NiceStep(hShoe / 10);
            int n = Mathf.Min(60, (int)(hShoe / step));
            ticks.positionCount = (n + 1) * 3;
            ticks.startWidth = ticks.endWidth = w * 0.6f;
            ticks.startColor = ticks.endColor = cDim;
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = b + Vector3.up * (float)(i * step / mpu);
                float len = (i % 5 == 0 ? 0.06f : 0.03f) * hu;
                // each tick drawn out and back along the spine (one continuous line)
                ticks.SetPosition(i * 3, p);
                ticks.SetPosition(i * 3 + 1, p - right * len);
                ticks.SetPosition(i * 3 + 2, p);
            }

            // a bright scan line running up the tape
            float sy = Mathf.Repeat(t * 0.25f, 1f) * hu;
            scan.positionCount = 2;
            scan.SetPosition(0, b + Vector3.up * sy - right * 0.05f * hu);
            scan.SetPosition(1, b + Vector3.up * sy + right * 0.05f * hu);
            scan.startWidth = scan.endWidth = w * 1.2f;
            scan.startColor = scan.endColor = new Color(1f, 1f, 1f, 0.5f * flick);

            // labels: her height at the top, then the well-known heights she has reached (never crowded)
            marks.Clear();
            string who = Plugin.BodyOf(Plugin.CharacterOf(g)).name;
            var u = Plugin.Units.Value;
            float minGap = 0.075f;   // of her height
            var used = new List<float> { 1f };
            var hs = Fmt.HeightMarks;
            for (int i = hs.Length - 1; i >= 0 && marks.Count < MaxLabels - 1; i--)
            {
                double m = hs[i].m;
                if (m > hShoe * 0.97 || m < hShoe * 0.02) continue;
                float f = (float)(m / hShoe);
                bool crowded = false;
                foreach (var x in used) if (Mathf.Abs(x - f) < minGap) { crowded = true; break; }
                if (crowded) continue;
                used.Add(f);
                marks.Add((m, hs[i].en));
            }
            float size = Mathf.Max(dist * 0.022f, 0.02f * hu);
            int li = 0;
            Place(Label(li++), top, right, w, size * 1.25f, $"<b>{HudPanel.Colored(who)}</b>  {Fmt.Length(hShoe, u)}" + (shoeNote != null ? $" <size=70%><alpha=#AA>{shoeNote}" : ""), c, cam);
            float off = Mathf.Min(size * 9f, 0.16f * hu);
            leaders.startWidth = leaders.endWidth = w * 0.4f;
            leaders.startColor = leaders.endColor = new Color(c.r, c.g, c.b, c.a * 0.5f);
            leaders.positionCount = marks.Count * 3;
            int lk = 0;
            foreach (var mk in marks)
            {
                Vector3 p = b + Vector3.up * (float)(mk.m / mpu);
                leaders.SetPosition(lk++, p); leaders.SetPosition(lk++, p + right * off); leaders.SetPosition(lk++, p);
                Place(Label(li++), p + right * off, right, w, size, $"{Cap(mk.name)} <alpha=#AA>{Fmt.Length(mk.m, u)}", c, cam);
            }
            li = BodyMarks(g, b, right, hu, mpu, size, w, cam, u, li, flick);
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            var st = Footwear.Apply(SizeStats.Compute(body.height, body.mass, hm, body.footL, body.footW), g);
            li = FootRing(g, st, mpu, hu, size, w, c, cam, u, li);
            li = GroundLine(g, feet, mpu, hu, w, c, cam, u, li);
            li = PartReadout(g, st, who, mpu, hu, size, w, cPart, cam, u, li);
            if (!Plugin.HoloBuildingOn.Value || !HoloTable.Active) building.Hide();
            else if (building.Draw(root.transform, mat, cam, feet, hu, hm, mpu, c))
            {
                float bs = Mathf.Max(Vector3.Distance(cam.transform.position, building.Top) * 0.022f, 0.015f * hu);
                Place(Label(li++), building.Top + Vector3.up * bs, right, w, bs, $"{Cap(building.Name)} <alpha=#AA>{Fmt.Length(building.Metres, u)}", c, cam);
            }
            for (int i = li; i < labels.Count; i++) if (labels[i].gameObject.activeSelf) labels[i].gameObject.SetActive(false);
        }

        // --- her own body levels on the tape (left side, facing her): read from her bones, so they follow her pose ---
        private static readonly Color BodyCol = new Color(1f, 0.75f, 0.9f);
        private LineRenderer leaders, gline;
        private float fade = 1f;
        // her humanoid animator, looked up once per giantess instead of several times a frame
        private Giantess anFor; private Animator anCache;
        private Animator AnimOf(Giantess g)
        {
            if (g != anFor || anCache == null) { anFor = g; anCache = g.GetComponentInChildren<Animator>(); }
            return anCache;
        }
        private readonly string[] distText = { "", "", "" }; private readonly float[] distAt = { -1f, -1f, -1f };
        private string DistText(int slot, double m, string what, WeightUnits u)
        {
            // the number changes calmly: four times a second, not every frame
            if (Time.unscaledTime - distAt[slot] >= 0.25f)
            {
                distAt[slot] = Time.unscaledTime;
                if (m >= 90 && m < 1000) m = System.Math.Round(m);
                distText[slot] = $"{Fmt.Length(m, u)} <alpha=#AA>{what}";
            }
            return distText[slot];
        }

        // --- your distance to her: to her nearest foot; when she is big, to each of her feet on its own ---
        private const double BothFeetFromM = 200;   // from this height her feet are far enough apart to tell
        private int GroundLine(Giantess g, Vector3 feet, double mpu, float hu, float w, Color c, Camera cam, WeightUnits u, int li)
        {
            gline.positionCount = 0;   // only the distance, no line
            var pl = PlayerDriver.LocalPlayer;
            if (pl == null) return li;
            Vector3 a = pl.transform.position;
            var an = AnimOf(g);
            // each foot: the nearer of its foot and toe bones, less half a foot's width (the bone runs down its middle)
            (float d, Vector3 at) Foot(HumanBodyBones f, HumanBodyBones toe)
            {
                float best = float.MaxValue; Vector3 at = feet;
                for (int q = 0; q < 2; q++)
                {
                    var t = an != null && an.isHuman ? an.GetBoneTransform(q == 0 ? f : toe) : null;
                    if (t == null) continue;
                    float dd = Vector3.ProjectOnPlane(t.position - a, Vector3.up).magnitude;
                    if (dd < best) { best = dd; at = t.position; }
                }
                if (best == float.MaxValue) best = Vector3.ProjectOnPlane(feet - a, Vector3.up).magnitude;
                return (Mathf.Max(0f, best - 0.03f * hu), at);
            }
            var left = Foot(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            var right = Foot(HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
            Vector3 side = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            if (Plugin.HeightOf(g) >= BothFeetFromM)
            {
                // above each foot, its own distance
                for (int q = 0; q < 2; q++)
                {
                    var ft = q == 0 ? left : right; int slot = q + 1; string name = q == 0 ? "to her left foot" : "to her right foot";
                    Vector3 p = new Vector3(ft.at.x, feet.y, ft.at.z);
                    float sz = Mathf.Max(Vector3.Distance(cam.transform.position, p) * 0.022f, 0.01f * hu);
                    Place(Label(li++), p + Vector3.up * (0.06f * hu + sz), side, w, sz, DistText(slot, ft.d * mpu, name, u), c, cam);
                }
                return li;
            }
            var near = left.d <= right.d ? left : right;
            Vector3 z = new Vector3(near.at.x, feet.y, near.at.z);
            Vector3 mid = Vector3.Lerp(a, z, 0.5f);
            float s1 = Mathf.Max(Vector3.Distance(cam.transform.position, mid) * 0.022f, 0.01f * hu);
            Place(Label(li++), mid + Vector3.up * s1, side, w, s1, DistText(0, near.d * mpu, "to her", u), c, cam);
            return li;
        }
        private int BodyMarks(Giantess g, Vector3 b, Vector3 right, float hu, double mpu, float size, float w, Camera cam, WeightUnits u, int li, float flick)
        {
            bodyTicks.positionCount = 0;
            var an = AnimOf(g);
            if (an == null || !an.isHuman) return li;
            float ground = g.transform.position.y;
            float Y(HumanBodyBones bb) { var t = an.GetBoneTransform(bb); return t != null ? t.position.y - ground : float.NaN; }
            float Avg(HumanBodyBones a, HumanBodyBones c) { float x = Y(a), y = Y(c); return float.IsNaN(x) ? y : float.IsNaN(y) ? x : 0.5f * (x + y); }
            float hip = Avg(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg);
            float chest = Y(HumanBodyBones.UpperChest); if (float.IsNaN(chest)) chest = Y(HumanBodyBones.Chest);
            levels.Clear();
            levels.Add(("Shoulders", Avg(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm)));
            levels.Add(("Bust", chest - 0.02f * hu));
            levels.Add(("Waist", Y(HumanBodyBones.Spine) + 0.03f * hu));
            levels.Add(("Hips", hip - 0.03f * hu));
            levels.Add(("Knee", Avg(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg)));
            levels.Add(("Ankle", Avg(HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot)));
            Color c = new Color(BodyCol.r, BodyCol.g, BodyCol.b, 0.8f * flick);
            bodyTicks.startWidth = bodyTicks.endWidth = w * 0.7f;
            bodyTicks.startColor = bodyTicks.endColor = c;
            int n = 0;
            foreach (var (_, y) in levels) if (!float.IsNaN(y) && y > 0) n++;
            bodyTicks.positionCount = n * 3;
            int k = 0;
            foreach (var (name, y) in levels)
            {
                if (float.IsNaN(y) || y <= 0) continue;
                Vector3 p = b + Vector3.up * y;
                bodyTicks.SetPosition(k++, p); bodyTicks.SetPosition(k++, p + right * 0.03f * hu); bodyTicks.SetPosition(k++, p);
                Place(Label(li++), p + right * 0.035f * hu, right, w, size * 0.8f, $"{name} <alpha=#AA>{Fmt.Length(y * mpu, u)}", c, cam);
            }
            return li;
        }
        private readonly List<(string name, float y)> levels = new List<(string, float)>();

        // --- a flat ring around the foot she stands on: its sole area, the pressure under it and her weight ---
        private int FootRing(Giantess g, SizeStats st, double mpu, float hu, float size, float w, Color c, Camera cam, WeightUnits u, int li)
        {
            var an = AnimOf(g);
            Transform lf = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
            Transform rf = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightFoot) : null;
            if (lf == null || rf == null) { ring.positionCount = 0; return li; }
            var foot = lf.position.y <= rf.position.y ? lf : rf;   // the lower one carries her
            Vector3 centre = new Vector3(foot.position.x, g.transform.position.y + 0.005f * hu, foot.position.z);
            float r = (float)(0.75 * st.FootLength / mpu);
            const int N = 48;
            ring.positionCount = N;
            ring.startWidth = ring.endWidth = w * 0.8f;
            ring.startColor = ring.endColor = c;
            float spin = Time.unscaledTime * 0.4f;
            for (int i = 0; i < N; i++)
            {
                float a = spin + i * Mathf.PI * 2 / N;
                ring.SetPosition(i, centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r);
            }
            Vector3 side = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
            var fl = Label(li++);
            Place(fl, centre - side * r * 1.15f + Vector3.up * 0.02f * hu, side, w, size * 0.9f,
                $"Sole {Fmt.Area(st.SoleArea, u)} <alpha=#AA>({st.ShoeName})\n<alpha=#FF>Pressure {Fmt.Pressure(st.GroundPressurePa, u)}\nWeight {Fmt.Mass(st.Mass, u)}", c, cam);
            fl.alignment = TextAlignmentOptions.Right;
            fl.rectTransform.pivot = new Vector2(1, 0.5f);
            return li;
        }

        // --- staring (zoomed in) at a part of her: that part's numbers next to it ---
        private static readonly (HumanBodyBones bone, string part)[] Parts =
        {
            (HumanBodyBones.Head, "Head"), (HumanBodyBones.UpperChest, "Chest"), (HumanBodyBones.Chest, "Chest"),
            (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.LeftHand, "Hand"), (HumanBodyBones.RightHand, "Hand"),
            (HumanBodyBones.LeftLowerArm, "Arm"), (HumanBodyBones.RightLowerArm, "Arm"),
            (HumanBodyBones.LeftUpperLeg, "Leg"), (HumanBodyBones.RightUpperLeg, "Leg"),
            (HumanBodyBones.LeftLowerLeg, "Leg"), (HumanBodyBones.RightLowerLeg, "Leg"),
            (HumanBodyBones.LeftFoot, "Foot"), (HumanBodyBones.RightFoot, "Foot"),
            (HumanBodyBones.LeftToes, "Toes"), (HumanBodyBones.RightToes, "Toes"),
        };

        private int PartReadout(Giantess g, SizeStats st, string who, double mpu, float hu, float size, float w, Color c, Camera cam, WeightUnits u, int li)
        {
            mark.positionCount = 0;
            if (!StareZoom.Held) return li;
            var an = AnimOf(g);
            if (an == null || !an.isHuman) return li;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            Transform best = null; string part = null; float bd = 0.12f * hu;
            foreach (var (bone, name) in Parts)
            {
                var t = an.GetBoneTransform(bone);
                if (t == null) continue;
                float d = Vector3.Cross(ray.direction, t.position - ray.origin).magnitude;   // distance from your line of sight
                if (Vector3.Dot(ray.direction, t.position - ray.origin) > 0 && d < bd) { bd = d; best = t; part = name; }
            }
            if (best == null) return li;
            // a small ring around the part, facing you
            float r = (part == "Toes" ? 0.02f : 0.05f) * hu;
            Vector3 up = cam.transform.up, rt = cam.transform.right;
            const int N = 32;
            mark.positionCount = N;
            mark.startWidth = mark.endWidth = w * 0.7f;
            mark.startColor = mark.endColor = c;
            for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2 / N; mark.SetPosition(i, best.position + (rt * Mathf.Cos(a) + up * Mathf.Sin(a)) * r); }
            Place(Label(li++), best.position + rt * r * 1.3f, rt, w, size * 0.9f, PartText(part, who, st, u), c, cam);
            return li;
        }

        private static string PartText(string part, string who, SizeStats s, WeightUnits u)
        {
            double k = s.K, k3 = k * k * k;
            switch (part)
            {
                case "Toes":
                    {
                        // a natural big toe: about 2.5 cm wide, 5 cm long, its nail about 1.5 x 1.5 cm
                        double nail = 0.015 * 0.015 * k * k;
                        return $"<b>Big toe</b> {Fmt.Length(0.025 * k, u)} wide, {Fmt.Length(0.05 * k, u)} long\nToenail {Fmt.Area(nail, u)} <alpha=#AA>~{Fmt.LikeArea(nail)}";
                    }
                case "Head":
                    return $"<b>Head</b> {Fmt.Length(s.PartLength(0), u)} tall\nWeight {Fmt.Mass(s.PartMass(0), u)} <alpha=#AA>~{Fmt.LikeMass(s.PartMass(0))}\n<alpha=#FF>Eyes at {Fmt.Length(s.EyeHeight, u)}";
                case "Chest":
                    double bust = Plugin.BustOf(who) * k3;
                    return $"<b>Chest</b> {Fmt.Length(0.19 * s.Height, u)} wide\nBust {Fmt.Mass(bust, u)} each <alpha=#AA>~{Fmt.LikeMass(bust)}";
                case "Hips":
                    return $"<b>Hips</b> {Fmt.Length(0.565 * s.Height, u)} above the ground\n<alpha=#AA>half her height is legs";
                case "Hand":
                    return $"<b>Hand</b> {Fmt.Length(s.PartLength(1), u)} long\nPalm {Fmt.Area(s.PalmArea, u)} <alpha=#AA>~{Fmt.LikeArea(s.PalmArea)}\n<alpha=#FF>Finger {Fmt.Length(s.FingerWidth, u)} wide";
                case "Arm":
                    return $"<b>Arm</b> {Fmt.Length(s.PartLength(2), u)} long\nWeight {Fmt.Mass(s.PartMass(2), u)} <alpha=#AA>~{Fmt.LikeMass(s.PartMass(2))}";
                case "Leg":
                    return $"<b>Leg</b> {Fmt.Length(s.PartLength(3), u)} long\nWeight {Fmt.Mass(s.PartMass(3), u)} <alpha=#AA>~{Fmt.LikeMass(s.PartMass(3))}";
                default:
                    return $"<b>Foot</b> {Fmt.Length(s.FootLength, u)} × {Fmt.Length(s.FootWidth, u)}\nSole {Fmt.Area(s.SoleArea, u)} <alpha=#AA>~{Fmt.LikeArea(s.SoleArea)}\n<alpha=#FF>Pressure {Fmt.Pressure(s.GroundPressurePa, u)}";
            }
        }

        private static void Place(TextMeshPro l, Vector3 at, Vector3 right, float w, float size, string text, Color c, Camera cam)
        {
            if (c.a < 0.02f) { if (l.gameObject.activeSelf) l.gameObject.SetActive(false); return; }   // faded out
            if (!l.gameObject.activeSelf) l.gameObject.SetActive(true);
            // <alpha> tags in the text ignore the colour's alpha, so the fade goes through the face colour too
            float f = Mathf.Clamp01(c.a / 0.6f);
            var fm = l.fontMaterial;
            if (fm.HasProperty("_FaceColor")) { var fc = fm.GetColor("_FaceColor"); if (Mathf.Abs(fc.a - f) > 0.01f) { fc.a = f; fm.SetColor("_FaceColor", fc); } }
            l.alignment = TextAlignmentOptions.Left;
            l.rectTransform.pivot = new Vector2(0, 0.5f);
            l.text = text;
            l.fontSize = 10f;
            l.color = c;
            l.transform.localScale = Vector3.one * size;   // fontSize 10 is about one unit tall
            l.transform.position = at + right * (w * 3f);
            l.transform.rotation = Quaternion.LookRotation(l.transform.position - cam.transform.position, Vector3.up);   // always faces you
        }

        private static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>1, 2 or 5 × a power of ten.</summary>
        internal static double NiceStep(double raw)
        {
            if (raw <= 0) return 1;
            double p = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(raw)));
            double f = raw / p;
            return (f < 1.5 ? 1 : f < 3.5 ? 2 : 5) * p;
        }
    }
}
