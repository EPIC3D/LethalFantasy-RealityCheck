using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RealityCheck
{
    /// <summary>
    /// Pause menu: a measuring tape beside the game's full art of her, like the hologram – her height on
    /// top, round ticks and the well-known heights she has reached. The art is always drawn the same size,
    /// so the tape is what tells how big she is right now.
    /// </summary>
    [HarmonyPatch(typeof(PauseMenu), nameof(PauseMenu.UpdateGtsArt))]
    internal static class PauseRuler
    {
        private static readonly Color Holo = new Color(0.35f, 0.85f, 1f, 0.9f);
        private static readonly Color Dim = new Color(0.35f, 0.85f, 1f, 0.45f);
        private static RectTransform root;
        private static readonly List<Image> bars = new List<Image>();
        private static readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();

        [HarmonyPostfix]
        private static void Postfix(PauseMenu __instance)
        {
            // the menu is still laying itself out now: draw a frame later, when the art and the reference have their places
            if (__instance == null) return;
            if (__instance.isActiveAndEnabled) __instance.StartCoroutine(Later(__instance));
            else { try { Draw(__instance); } catch (Exception e) { Plugin.Log.LogWarning("[PauseRuler] " + e.Message); } }
        }

        private static System.Collections.IEnumerator Later(PauseMenu p)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            try { Draw(p); }
            catch (Exception e) { Plugin.Log.LogWarning("[PauseRuler] " + e.Message); }
        }

        /// <summary>Units or heights changed while the menu is open.</summary>
        internal static void SettingsChanged()
        {
            var p = PauseMenu.Instance;
            if (p != null && p.isActiveAndEnabled && p.parentGameObject != null && p.parentGameObject.activeInHierarchy) p.StartCoroutine(Later(p));
        }

        private static GameObject ActiveArt(PauseMenu p)
        {
            foreach (var go in new[] { p.gtsAkipoFullArt, p.gtsRedTwinFullArt, p.gtsBlueTwinFullArt, p.gtsTwinsFullArt })
                if (go != null && go.activeSelf) return go;
            return null;
        }

        private static void Draw(PauseMenu p)
        {
            var art = ActiveArt(p);
            var img = art != null ? art.GetComponentInChildren<Image>() : null;
            // the giantess whose art is shown (the twins' art: the taller twin)
            CharacterType? who = art == p.gtsAkipoFullArt ? CharacterType.Akipo : art == p.gtsRedTwinFullArt ? CharacterType.RedTwin
                : art == p.gtsBlueTwinFullArt ? CharacterType.BlueTwin : (CharacterType?)null;
            double hm = 0; int n = 0;
            foreach (var g in PausePanel.Giantesses())
            {
                var c = Plugin.CharacterOf(g);
                if (who != null ? c != who : c == CharacterType.Akipo) continue;
                hm = Math.Max(hm, Plugin.HeightOf(g)); n++;
            }
            if (n == 0) foreach (var g in PausePanel.Giantesses()) { hm = Math.Max(hm, Plugin.HeightOf(g)); n++; }
            if (!Plugin.PauseRulerOn.Value || img == null || n == 0) { if (root != null) root.gameObject.SetActive(false); return; }

            // the art's drawn height (the game keeps its aspect), standing on the bottom of its box
            var irt = img.rectTransform;
            Rect r = irt.rect;
            float h = r.height;
            if (img.sprite != null)
            {
                float aspect = img.sprite.rect.width / img.sprite.rect.height;
                if (r.width / r.height <= aspect) h = r.width / aspect;
            }
            float bottom = r.center.y - h / 2f;
            // her feet: where the game stands its own size reference (the little person, house, castle or mountain)
            foreach (var refs in new[] { p.playerReferenceScaling, p.buildingReferenceScaling, p.castleReferenceScaling, p.mountainReferenceScaling })
            {
                if (refs == null || !refs.gameObject.activeSelf || refs.rectTransform == null) continue;
                var c = new Vector3[4];
                refs.rectTransform.GetWorldCorners(c);
                bottom = irt.InverseTransformPoint(c[0]).y;
                break;
            }

            if (root == null || root.parent != irt)
            {
                if (root != null) UnityEngine.Object.Destroy(root.gameObject);
                bars.Clear(); labels.Clear();
                root = new GameObject("RealityCheck_PauseRuler", typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(irt, false);
            }
            root.gameObject.SetActive(true);
            root.anchorMin = root.anchorMax = irt.pivot;   // rect coordinates are measured from the art's pivot
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;
            root.anchoredPosition = Vector2.zero;
            root.SetAsLastSibling();

            // the tape: left of the art (the art sits at the right edge of the screen), labels further left
            float drawnW = img.sprite != null ? h * img.sprite.rect.width / img.sprite.rect.height : r.width;
            float x = r.center.x - Mathf.Min(r.width, drawnW) / 2f - 10f;
            float W = Mathf.Max(2f, h * 0.004f);
            int bi = 0, li = 0;
            void Bar(float x0, float y0, float w, float hh, Color c)
            {
                if (bi >= bars.Count)
                {
                    var go = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(root, false);
                    var im = go.GetComponent<Image>(); im.raycastTarget = false;
                    bars.Add(im);
                }
                var b = bars[bi++];
                b.gameObject.SetActive(true);
                b.color = c;
                var rt = b.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0f);
                rt.anchoredPosition = new Vector2(x0, y0);
                rt.sizeDelta = new Vector2(w, hh);
            }
            void Label(float x0, float y0, string text, float size, Color c)
            {
                if (li >= labels.Count)
                {
                    var go = new GameObject("Label", typeof(RectTransform));
                    go.transform.SetParent(root, false);
                    var t = go.AddComponent<TextMeshProUGUI>();
                    if (p.debugTextMesh != null) { t.font = p.debugTextMesh.font; t.fontSharedMaterial = p.debugTextMesh.fontSharedMaterial; }
                    t.raycastTarget = false;
                    t.enableWordWrapping = false;
                    t.alignment = TextAlignmentOptions.MidlineLeft;
                    t.outlineWidth = 0.25f; t.outlineColor = new Color32(0, 9, 18, 255);   // readable over her picture
                    labels.Add(t);
                }
                var l = labels[li++];
                l.gameObject.SetActive(true);
                l.text = text; l.fontSize = size; l.color = c;
                var rt = l.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(600f, size * 1.4f);
                rt.anchoredPosition = new Vector2(x0, y0);
            }

            var u = Plugin.Units.Value;
            float fs = Mathf.Clamp(h * 0.03f, 14f, 30f);
            Bar(x, bottom, W, h, Holo);   // the spine
            // round ticks (in the units you chose), a long one every 5
            double step = u == WeightUnits.Imperial ? HoloScale.NiceStep(hm / 0.3048 / 10) * 0.3048 : HoloScale.NiceStep(hm / 10);
            int ticks = Mathf.Min(60, (int)(hm / step));
            for (int i = 0; i <= ticks; i++)
            {
                float y = bottom + (float)(i * step / hm) * h;
                float len = (i % 5 == 0 ? 0.05f : 0.025f) * h;
                Bar(x + W, y - W * 0.3f, len, W * 0.6f, Dim);   // ticks point at her
            }
            // her height on top
            Label(x + W, bottom + h + fs * 0.6f, $"<b>{Fmt.Length(hm, u)}</b>", fs * 1.2f, Color.white);
            // the well-known heights she has reached, never crowded
            var used = new List<float> { 1f };
            int shown = 0;
            var hs = Fmt.HeightMarks;
            for (int i = hs.Length - 1; i >= 0 && shown < 6; i--)
            {
                double m = hs[i].m;
                if (m > hm * 0.95 || m < hm * 0.03) continue;
                float f = (float)(m / hm);
                bool crowded = false;
                foreach (var q in used) if (Mathf.Abs(q - f) < 0.09f) { crowded = true; break; }
                if (crowded) continue;
                used.Add(f); shown++;
                float y = bottom + f * h;
                Bar(x + W, y - W * 0.4f, 0.04f * h, W * 0.8f, Holo);
                string name = hs[i].en; name = char.ToUpperInvariant(name[0]) + name.Substring(1);
                Label(x + W + 0.04f * h + 6f, y, $"{name} <alpha=#99>{Fmt.Length(m, u)}", fs, Holo);
            }
            for (int i = bi; i < bars.Count; i++) bars[i].gameObject.SetActive(false);
            for (int i = li; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
        }
    }
}
