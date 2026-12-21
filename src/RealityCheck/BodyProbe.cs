using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Debug: F8 measures every giantess model in the level and writes the proportions to the log
    /// ([Body] lines): bone heights and lengths, and bust / waist / hip girths from slices of the posed mesh,
    /// all as a share of her height and in metres at her natural size.
    /// </summary>
    internal class BodyProbe : MonoBehaviour
    {
        private void Update()
        {
            if (!Plugin.BodyProbeOn.Value || !Input.GetKeyDown(KeyCode.F8)) return;
            try { foreach (var g in FindObjectsOfType<Giantess>()) { Measure(g); Shoe(g); } }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Body] " + e); }
        }

        private static readonly List<Vector3> pts = new List<Vector3>();

        // Shoe lift: foot bones and the lowest shoe / skin vertex above her root, in natural cm.
        private static void Shoe(Giantess g)
        {
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            float y0 = g.transform.position.y, s = Mathf.Max(g.scale, 1e-4f);
            float cm = body.height * 100f / (TrueScale.UnitsPerScale(g) * s);
            string type = "?";
            try { type = g.variation.currentShoeVariation.shoeType.ToString(); } catch { }
            var an = g.GetComponentInChildren<Animator>();
            float Bone(HumanBodyBones b) { var t = an != null && an.isHuman ? an.GetBoneTransform(b) : null; return t == null ? float.NaN : (t.position.y - y0) * cm; }
            float shoeMin = float.MaxValue, skinMin = float.MaxValue;
            var mesh = new Mesh(); var v = new List<Vector3>();
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.sharedMesh == null) continue;
                string n = r.name.ToLowerInvariant();
                bool shoe = n.Contains("shoe") || n.Contains("heel") || n.Contains("geta") || n.Contains("boot") || n.Contains("sandal") || n.Contains("slipper") || n.Contains("sock") || n.Contains("tabi");
                r.BakeMesh(mesh, true); mesh.GetVertices(v);
                var m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                float lo = float.MaxValue;
                foreach (var p in v) lo = Mathf.Min(lo, m.MultiplyPoint3x4(p).y);
                lo = (lo - y0) * cm;
                Plugin.Log.LogInfo($"[Shoe]   mesh '{r.name}' lowest {lo:F1} cm");
                if (shoe) shoeMin = Mathf.Min(shoeMin, lo); else skinMin = Mathf.Min(skinMin, lo);
            }
            Destroy(mesh);
            // every footwear's own avatar: hip height in its rest skeleton vs barefoot → lift without changing clothes
            float bare = float.NaN;
            var hips = new List<(string, float, float)>();
            foreach (var sv in g.variation.shoeVariations)
            {
                float hy = float.NaN;
                if (sv.avatar != null)
                {
                    var hd = sv.avatar.humanDescription; string hb = null;
                    foreach (var h in hd.human) if (h.humanName == "Hips") { hb = h.boneName; break; }
                    if (hb != null) foreach (var sb in hd.skeleton) if (sb.name == hb) { hy = sb.position.y; break; }
                    if (float.IsNaN(hy)) Plugin.Log.LogInfo($"[Shoe]   {sv.shoeType} avatar '{sv.avatar.name}' human {hd.human?.Length} skel {hd.skeleton?.Length} hips '{hb}'");
                }
                else Plugin.Log.LogInfo($"[Shoe]   {sv.shoeType} has no avatar");
                hips.Add((sv.shoeType.ToString(), hy, sv.yOffset));
                if (sv.shoeType == ShoeType.Bare) bare = hy;
            }
            foreach (var (n, hy, yo) in hips)
                Plugin.Log.LogInfo($"[Shoe] {body.name} avail {n}: hipsY {hy:F4} (bare {bare:F4}) lift ≈ {(hy / bare - 1f) * 0.565f * body.height * 100f:F1} cm natural, yOffset {yo:F3}");
            Plugin.Log.LogInfo($"[Shoe] {body.name} {type}: foot bone {Bone(HumanBodyBones.LeftFoot):F1} cm, toes {Bone(HumanBodyBones.LeftToes):F1} cm, lowest shoe {shoeMin:F1}, lowest other {skinMin:F1} (natural cm above root)");
        }

        private static void Measure(Giantess g)
        {
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            var sb = new StringBuilder();
            sb.AppendLine($"[Body] ===== {body.name} (natural {body.height} m assumed) =====");
            pts.Clear();
            var mesh = new Mesh();
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.sharedMesh == null) continue;
                sb.AppendLine($"[Body] mesh '{r.name}' {r.sharedMesh.vertexCount} verts");
                string n = r.name.ToLowerInvariant();
                bool skip = n.Contains("hair") || n.Contains("hat") || n.Contains("skirt") || n.Contains("cloth") || n.Contains("shoe")
                    || n.Contains("heel") || n.Contains("sock") || n.Contains("stocking") || n.Contains("eye") || n.Contains("brow") || n.Contains("lash");
                if (skip) continue;
                // skinned by hand (bones × bind poses × weights): exactly where the vertices are drawn now
                var sm = r.sharedMesh; var bones = r.bones; var bind = sm.bindposes; var bw = sm.boneWeights; var vv = sm.vertices;
                if (bones == null || bones.Length == 0 || bw.Length != vv.Length)
                {
                    var mr = r.transform.localToWorldMatrix;
                    foreach (var v in vv) pts.Add(mr.MultiplyPoint3x4(v));
                    sb.AppendLine("[Body]   used for girths (not skinned)");
                    continue;
                }
                // blend shapes first (body shape sliders), as the renderer applies them
                if (sm.blendShapeCount > 0)
                {
                    vv = (Vector3[])vv.Clone();
                    var dv = new Vector3[vv.Length];
                    for (int k = 0; k < sm.blendShapeCount; k++)
                    {
                        float wgt = r.GetBlendShapeWeight(k);
                        if (Mathf.Abs(wgt) < 0.01f) continue;
                        int fr = sm.GetBlendShapeFrameCount(k) - 1;
                        float fw = sm.GetBlendShapeFrameWeight(k, fr);
                        sm.GetBlendShapeFrameVertices(k, fr, dv, null, null);
                        float f = fw != 0 ? wgt / fw : 0;
                        for (int i = 0; i < vv.Length; i++) vv[i] += dv[i] * f;
                        sb.AppendLine($"[Body]   shape '{sm.GetBlendShapeName(k)}' {wgt:0.#}");
                    }
                }
                var mats = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) mats[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : Matrix4x4.zero;
                for (int i = 0; i < vv.Length; i++)
                {
                    var w = bw[i]; var v = vv[i];
                    Vector3 p = mats[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + mats[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                              + mats[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + mats[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                    pts.Add(p);
                }
                sb.AppendLine($"[Body]   used for girths; renderer bounds y {r.bounds.min.y:0.###}..{r.bounds.max.y:0.###}");
            }
            Object.Destroy(mesh);
            if (pts.Count == 0) { Plugin.Log.LogInfo(sb + "[Body] no body mesh"); return; }

            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pts) { if (p.y < minY) minY = p.y; if (p.y > maxY) maxY = p.y; }
            float H = maxY - minY;
            double nat = body.height;
            string R(double units) => $"{units / H:0.000} ({units / H * nat:0.00} m)";
            sb.AppendLine($"[Body] mesh height {H:0.###} units (feet to top, as posed)");

            var an = g.GetComponentInChildren<Animator>();
            if (an != null && an.isHuman)
            {
                float Y(HumanBodyBones b) { var t = an.GetBoneTransform(b); return t != null ? t.position.y - minY : float.NaN; }
                float D(HumanBodyBones a, HumanBodyBones b)
                {
                    var x = an.GetBoneTransform(a); var y = an.GetBoneTransform(b);
                    return x != null && y != null ? Vector3.Distance(x.position, y.position) : float.NaN;
                }
                sb.AppendLine($"[Body] head bone height {R(Y(HumanBodyBones.Head))}, neck {R(Y(HumanBodyBones.Neck))}");
                sb.AppendLine($"[Body] hips (crotch) height {R(Y(HumanBodyBones.Hips))}, knee {R(Y(HumanBodyBones.LeftLowerLeg))}, ankle {R(Y(HumanBodyBones.LeftFoot))}");
                sb.AppendLine($"[Body] thigh {R(D(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg))}, shin {R(D(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot))}, hip joint to floor {R(Y(HumanBodyBones.LeftUpperLeg))}");
                sb.AppendLine($"[Body] ankle to toes {R(D(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes))}");
                sb.AppendLine($"[Body] shoulders (bone to bone) {R(D(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm))}");
                sb.AppendLine($"[Body] upper arm {R(D(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm))}, forearm {R(D(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand))}");
            }
            else sb.AppendLine("[Body] no humanoid animator: bones skipped");

            // girths: the convex outline of thin horizontal slices near her middle (arms left out: only points
            // within 0.12 H of her vertical axis)
            Vector3 c = an != null && an.isHuman && an.GetBoneTransform(HumanBodyBones.Hips) != null ? an.GetBoneTransform(HumanBodyBones.Hips).position : g.transform.position;
            float Girth(float frac, out float w, out float d)
            {
                var s = new List<Vector2>();
                float y0 = minY + frac * H, band = 0.006f * H, lim = 0.12f * H;
                foreach (var p in pts)
                    if (Mathf.Abs(p.y - y0) < band && new Vector2(p.x - c.x, p.z - c.z).magnitude < lim) s.Add(new Vector2(p.x, p.z));
                w = d = 0;
                if (s.Count < 8) return 0;
                var hull = Hull(s);
                float per = 0;
                for (int i = 0; i < hull.Count; i++) per += Vector2.Distance(hull[i], hull[(i + 1) % hull.Count]);
                // width across her (her right axis) and depth front to back
                Vector3 right = g.transform.right; Vector2 rx = new Vector2(right.x, right.z).normalized, fz = new Vector2(-rx.y, rx.x);
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (var q in hull) { float a = Vector2.Dot(q, rx), b = Vector2.Dot(q, fz); a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b); }
                w = a1 - a0; d = b1 - b0;
                return per;
            }
            void Best(string what, float from, float to, bool max)
            {
                float bestG = max ? 0 : float.MaxValue, bestF = 0, bw = 0, bd = 0;
                for (float f = from; f <= to; f += 0.005f)
                {
                    float gi = Girth(f, out float w, out float d);
                    if (gi <= 0) continue;
                    if (max ? gi > bestG : gi < bestG) { bestG = gi; bestF = f; bw = w; bd = d; }
                }
                if (bestG <= 0 || bestG == float.MaxValue) { sb.AppendLine($"[Body] {what}: no slice"); return; }
                sb.AppendLine($"[Body] {what} girth {R(bestG)} at {bestF:0.000} H; width {R(bw)}, depth {R(bd)}");
            }
            Best("bust", 0.66f, 0.80f, true);
            Best("underbust/waist", 0.58f, 0.70f, false);
            Best("hip", 0.44f, 0.58f, true);
            Plugin.Log.LogInfo(sb.ToString());
        }

        /// <summary>How far the transformed points' box is from the renderer's bounds (relative to its size).</summary>
        private static float Err(Vector3[] v, Matrix4x4 m, Bounds b)
        {
            if (v.Length == 0) return float.MaxValue;
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            foreach (var x in v) { var p = m.MultiplyPoint3x4(x); lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
            return ((lo - b.min).magnitude + (hi - b.max).magnitude) / Mathf.Max(1e-4f, b.size.magnitude);
        }

        // Andrew's monotone chain
        private static List<Vector2> Hull(List<Vector2> p)
        {
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int i = 0; i < p.Count; i++) { while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0) h.RemoveAt(h.Count - 1); h.Add(p[i]); }
            int lo = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { while (h.Count >= lo && Cross(h[h.Count - 2], h[h.Count - 1], p[i]) <= 0) h.RemoveAt(h.Count - 1); h.Add(p[i]); }
            h.RemoveAt(h.Count - 1);
            return h;
        }
    }
}
