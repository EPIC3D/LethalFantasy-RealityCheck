using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Line-up: copies of the giantesses in the level, frozen in their current pose, scaled to their natural
    /// height (the configured body heights, in this world's true metres: 1 unit = 1 m, its doors are 2.08 m)
    /// and stood in a row beside you, barefoot and without hats, with a measuring tape. Press the key again
    /// to remove them.
    /// </summary>
    internal class Lineup : MonoBehaviour
    {
        private GameObject root;
        private Mesh tapeMesh; private Material tapeMat;
        private static readonly Color TapeCol = new Color(1f, 0.85f, 0.3f, 1f);

        private void Update()
        {
            try
            {
                var key = Plugin.LineupKey.Value;
                if (key == KeyCode.None || !Input.GetKeyDown(key) || Ui.CraftingOpen() || Ui.Typing()) return;
                if (root != null) { Clear(); return; }
                Build();
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Lineup] " + e); Clear(); }
        }

        private static Color NameCol(string n) => n == "Solana" ? new Color(1f, 0.29f, 0.29f) : n == "Selena" ? new Color(0.29f, 0.61f, 1f) : new Color(1f, 0.43f, 0.78f);

        private static bool Skip(string n) => TrueScale.Skip(n);

        /// <summary>The parts of her current footwear and the skin that goes with it, and her barefoot ones (switched off in the game).</summary>
        private static void Barefoot(Giantess g, out HashSet<SkinnedMeshRenderer> off, out HashSet<SkinnedMeshRenderer> bare)
        {
            off = new HashSet<SkinnedMeshRenderer>(); bare = new HashSet<SkinnedMeshRenderer>();
            void Add(HashSet<SkinnedMeshRenderer> to, GameObject[] from)
            {
                if (from == null) return;
                foreach (var o in from) if (o != null) foreach (var r in o.GetComponentsInChildren<SkinnedMeshRenderer>(true)) to.Add(r);
            }
            try
            {
                var v = g.variation;
                if (v.currentShoeVariation == null || v.currentShoeVariation.shoeType == ShoeType.Bare) return;
                ShoeVariation shoe = null; SkinVariation skin = null;
                foreach (var x in v.shoeVariations) if (x.shoeType == ShoeType.Bare) { shoe = x; break; }
                if (v.currentSkinVariation != null && v.currentSkinVariation.VerifyItem(ShoeType.Bare)) skin = v.currentSkinVariation;
                else foreach (var x in v.skinVariations) if (x.VerifyItem(ShoeType.Bare) && (skin == null || x.skinType == SkinType.Bare)) skin = x;
                if (shoe == null || skin == null) return;
                Add(bare, shoe.renderers); Add(bare, skin.GetItem(ShoeType.Bare).renderers);
                Add(off, v.currentShoeVariation.renderers); Add(off, v.currentSkinVariationItem?.renderers);
                off.ExceptWith(bare);   // worn either way
            }
            catch (System.Exception e) { off.Clear(); bare.Clear(); Plugin.Log.LogWarning("[Lineup] barefoot: " + e.Message); }
        }

        private void Clear()
        {
            if (root != null) Destroy(root);
            if (tapeMesh != null) Destroy(tapeMesh);
            if (tapeMat != null) Destroy(tapeMat);
            root = null; tapeMesh = null; tapeMat = null;
        }

        private void Build()
        {
            var me = PlayerDriver.LocalPlayer; var cam = Camera.main;
            if (me == null || cam == null) return;
            var gs = new List<Giantess>(PausePanel.Giantesses());
            if (gs.Count == 0) { Plugin.Log.LogInfo("[Lineup] no giantess in the level"); return; }

            Clear();   // also after a scene change took the last one away
            root = new GameObject("RealityCheck_Lineup");
            heads.Clear();
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, fwd);
            Vector3 basePos = Ground(me.transform.position + fwd * 2.2f);
            Quaternion face = Quaternion.LookRotation(-fwd, Vector3.up);   // they face you

            float x = 0.9f;   // the tape stands at 0, the models to its right
            foreach (var g in gs)
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                var copy = new GameObject("Lineup_" + body.name);
                copy.transform.SetPositionAndRotation(g.transform.position, g.transform.rotation);
                int parts = 0;
                // barefoot: her shoes and the legs that go with them (tiptoe, or no feet at all) off, her bare ones on
                Barefoot(g, out var off, out var bare);
                foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.sharedMesh == null || off.Contains(r)) continue;
                    if (!bare.Contains(r) && (!r.enabled || !r.gameObject.activeInHierarchy)) continue;
                    if (!bare.Contains(r) && (Skip(r.name) || Skip(r.transform.parent != null ? r.transform.parent.name : ""))) { if (Plugin.Debug) Plugin.Log.LogInfo($"[Lineup] {body.name}: left off '{r.name}'"); continue; }
                    // the model's rest pose (standing), not whatever she is doing now (the twins sit in the lobby)
                    var part = new GameObject(r.name);
                    part.transform.SetParent(copy.transform, false);
                    part.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    part.transform.localScale = r.transform.lossyScale;
                    part.AddComponent<MeshFilter>().sharedMesh = r.sharedMesh;
                    var mr = part.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = r.sharedMaterials;
                    parts++;
                }
                // her height in units from the standing copy itself: crown to soles
                if (parts == 0) { Destroy(copy); continue; }
                // from the vertices themselves: a renderer's box can reach past the soles
                var bb = new Bounds(); bool any = false;
                foreach (var mf in copy.GetComponentsInChildren<MeshFilter>())
                {
                    var mtx = mf.transform.localToWorldMatrix;
                    foreach (var vtx in mf.sharedMesh.vertices)
                    {
                        var w3 = mtx.MultiplyPoint3x4(vtx);
                        if (!any) { bb = new Bounds(w3, Vector3.zero); any = true; } else bb.Encapsulate(w3);
                    }
                }
                float hU = TrueScale.UnitsPerScale(g) * g.scale;   // not from the copy: a part may be missing
                if (hU < 0.01f || bb.size.y < 0.01f) { Destroy(copy); continue; }
                bool whole = Mathf.Abs(bb.size.y / hU - 1f) < 0.05f;
                float floor = whole ? bb.min.y : bb.max.y - hU;    // her soles; if they are missing, from the crown down
                if (Plugin.Debug) Plugin.Log.LogInfo($"[Lineup] {body.name}: copy {bb.size.y / g.scale:0.00} m per scale unit, fixed {TrueScale.UnitsPerScale(g):0.00}, {bare.Count} bare parts");
                float f = (float)body.height / hU;
                // her bare feet, measured: the vertices up to the ankles (4.5% of her height), each foot on its side
                Vector3 hf = Vector3.ProjectOnPlane(g.transform.forward, Vector3.up).normalized, hr = Vector3.Cross(Vector3.up, hf);
                float[] lo = { float.MaxValue, float.MaxValue }, hi = { float.MinValue, float.MinValue }, wl = { float.MaxValue, float.MaxValue }, wh = { float.MinValue, float.MinValue };
                float ankle = floor + 0.045f * hU;
                foreach (var mf in copy.GetComponentsInChildren<MeshFilter>())
                {
                    var mtx = mf.transform.localToWorldMatrix;
                    foreach (var vtx in mf.sharedMesh.vertices)
                    {
                        var w3 = mtx.MultiplyPoint3x4(vtx);
                        if (w3.y > ankle) continue;
                        Vector3 d = w3 - bb.center;
                        int sideI = Vector3.Dot(d, hr) < 0 ? 0 : 1;
                        float along = Vector3.Dot(d, hf), across = Vector3.Dot(d, hr);
                        lo[sideI] = Mathf.Min(lo[sideI], along); hi[sideI] = Mathf.Max(hi[sideI], along);
                        wl[sideI] = Mathf.Min(wl[sideI], across); wh[sideI] = Mathf.Max(wh[sideI], across);
                    }
                }
                float footL = 0, footW = 0;
                if (whole) for (int q = 0; q < 2; q++) if (hi[q] > lo[q]) { footL = Mathf.Max(footL, (hi[q] - lo[q]) * f); footW = Mathf.Max(footW, (wh[q] - wl[q]) * f); }
                if (footL > 0)
                    if (Plugin.Debug) Plugin.Log.LogInfo($"[Lineup] {body.name}: foot {footL * 100:0.0} cm long, {footW * 100:0.0} cm wide = {footL / body.height:0.000} of her height (the mod uses {body.footL:0.000}), width/length {footW / footL:0.00}");
                copy.transform.SetParent(root.transform, true);
                // feet onto the ground beside you: move so her lowest point is the origin, then scale and place
                var pivot = new GameObject("Lineup_" + body.name + "_pivot");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.SetPositionAndRotation(new Vector3(bb.center.x, floor, bb.center.z), g.transform.rotation);
                copy.transform.SetParent(pivot.transform, true);
                float w = 0.6f;
                pivot.transform.localScale = Vector3.one * f;
                var gp = Ground(basePos + side * (x + w / 2));
                if (Plugin.Debug) Plugin.Log.LogInfo($"[Lineup] {body.name}: ground {gp.y - basePos.y:+0.000;-0.000} m from the tape's, lowest vertex {bb.min.y - g.transform.position.y:+0.000;-0.000} units from her origin");
                pivot.transform.SetPositionAndRotation(gp, face);
                Label(root.transform, pivot.transform.position + Vector3.up * ((float)body.height + 0.12f), -fwd,
                    $"{HudPanel.Colored(body.name)}\n<size=70%>{Fmt.Length(body.height, Plugin.Units.Value)}" + (footL > 0 ? $"\n<size=55%>foot {Fmt.Length(footL, Plugin.Units.Value)} × {Fmt.Length(footW, Plugin.Units.Value)}" : ""), 0.1f);
                if (Plugin.Debug) Plugin.Log.LogInfo($"[Lineup] {body.name}: {parts} parts, copy {hU:0.##} units → {body.height} m (×{f:0.###}), game says {Plugin.HeightOf(g):0.##} m");
                heads.Add((x + w / 2, (float)body.height, pivot.transform.position.y - basePos.y, NameCol(body.name)));
                x += w + 0.5f;
            }
            // you, for scale: a thin outline of your own height
            eyeY = cam.transform.position.y - basePos.y;   // the line runs at your camera's own height (level with the screen centre)
            eyeH = cam.transform.position.y - Ground(me.transform.position).y;   // and the label says how high that is above the ground you stand on
            Tape(basePos, side, fwd, 2.2f, x);
        }

        // the ground under a point (the first collider below), so the tape and the models stand on it
        private static Vector3 Ground(Vector3 p)
        {
            var me = PlayerDriver.LocalPlayer;
            float best = float.NegativeInfinity;   // the highest surface hit: RaycastAll is unordered
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore))
                if ((me == null || !h.collider.transform.IsChildOf(me.transform)) && h.point.y > best) best = h.point.y;
            if (!float.IsNegativeInfinity(best)) p.y = best;
            return p;
        }

        private float eyeH, eyeY;
        private readonly List<(float x, float h, float dy, Color c)> heads = new List<(float, float, float, Color)>();

        private void Tape(Vector3 at, Vector3 side, Vector3 fwd, float top, float width)
        {
            var go = new GameObject("Lineup_Tape");
            var cols = new List<Color>();
            go.transform.SetParent(root.transform, false);
            var v = new List<Vector3>(); var idx = new List<int>();
            void L(Vector3 a, Vector3 b2, Color? cc = null) { var k = cc ?? TapeCol; idx.Add(v.Count); v.Add(a); cols.Add(k); idx.Add(v.Count); v.Add(b2); cols.Add(k); }
            for (int t = 0; t < 3; t++)
            {
                Vector3 o = at + side * (t * 0.004f);
                L(o, o + Vector3.up * top);
            }
            L(at - Vector3.up * 0.5f, at, TapeCol);   // below the ground too, so you can see where 0 is
            for (int cm = -50; cm <= top * 100 + 0.5f; cm += 10)
            {
                if (cm == 0) { L(at - side * 0.3f, at + side * 0.3f); continue; }   // the zero line, on the ground
                float y = cm / 100f, len = cm % 50 == 0 ? 0.12f : 0.06f;
                L(at + Vector3.up * y, at + Vector3.up * y + side * len);
                L(at + Vector3.up * (y + 0.003f), at + Vector3.up * (y + 0.003f) + side * len);
                if (cm % 50 == 0) Label(root.transform, at + Vector3.up * (y + 0.04f) - side * 0.14f, -fwd, Fmt.Length(cm / 100.0, Plugin.Units.Value), 0.05f);
            }
            // the village's own house door beside the tape: 0.98 × 2.08 units, measured in the level
            Vector3 d0 = at - side * 1.25f;
            Vector3 dw = side * 0.98f, dh = Vector3.up * 2.08f;
            for (int t = 0; t < 3; t++)
            {
                Vector3 o = fwd * (t * 0.004f);
                L(d0 + o, d0 + dh + o); L(d0 + dh + o, d0 + dw + dh + o); L(d0 + dw + dh + o, d0 + dw + o);
            }
            Label(root.transform, d0 + dw * 0.5f + dh + Vector3.up * 0.05f, -fwd, "House door\n<size=70%>" + Fmt.Length(2.08, Plugin.Units.Value), 0.06f);
            // a level line from the tape across to the top of each head, and lines at 1.5 m and 2 m all the way
            foreach (var hd in heads)
                for (int t = 0; t < 3; t++)
                {
                    Vector3 o = Vector3.up * (hd.dy + hd.h + t * 0.003f), o2 = Vector3.up * (hd.dy + t * 0.003f);
                    L(at + o, at + o + side * (hd.x + 0.35f), hd.c);     // crown
                    L(at + o2, at + o2 + side * (hd.x + 0.35f), hd.c);   // soles
                }
            if (eyeH > 0.1f && eyeH < 5f)
            {
                var white = Color.white;
                for (int t = 0; t < 3; t++) { Vector3 o = Vector3.up * (eyeY + t * 0.003f); L(at - side * 0.3f + o, at + o + side * width, white); }
                Label(root.transform, at + Vector3.up * (eyeY + 0.03f) - side * 0.55f, -fwd, $"Your eyes\n<size=70%>{Fmt.Length(eyeH, Plugin.Units.Value)}", 0.05f);
            }
            foreach (float y in new[] { 1.5f, 2f })
                L(at + Vector3.up * y, at + Vector3.up * y + side * width, new Color(1f, 0.85f, 0.3f, 0.45f));
            var mesh = tapeMesh = new Mesh();
            mesh.SetVertices(v); mesh.SetIndices(idx, MeshTopology.Lines, 0);
            mesh.SetColors(cols);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = tapeMat = new Material(Shader.Find("UI/Default") ?? Shader.Find("Sprites/Default"));
        }

        private static TMP_FontAsset font;

        private static void Label(Transform parent, Vector3 pos, Vector3 faceDir, string text, float size)
        {
            var go = new GameObject("Lineup_Label");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshPro>();
            if (font == null || font.material == null)
                foreach (var u in Object.FindObjectsOfType<TextMeshProUGUI>())
                    if (u != null && u.font != null && u.font.material != null) { font = u.font; break; }
            if (font != null) t.font = font;
            t.alignment = TextAlignmentOptions.Bottom;
            t.enableWordWrapping = false;
            t.fontSize = 10f;
            t.rectTransform.pivot = new Vector2(0.5f, 0f);
            t.text = text;
            t.color = TapeCol;
            go.transform.localScale = Vector3.one * size;
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-faceDir, Vector3.up));
        }
    }
}
