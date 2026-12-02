using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// What the cold does to you (survival mode): it slows you a little and your stamina refills more slowly,
    /// the colder the more (at most 15 % slower walking, half the stamina refill); frostbite that lasts too
    /// long, or a deeply chilled core, kills you - and you come back as after being stepped on.
    /// </summary>
    internal static class ColdEffects
    {
        private class Mul : IStatValueModifyMultiply
        {
            public float value = 1f;
            public float GetStatValueMultiply() => value;
        }

        private static readonly Mul speed = new Mul(), stamina = new Mul();
        private static PlayerDriver on;

        /// <summary>coldness 0..1 (0 = fine, 1 = as cold as it gets before you die).</summary>
        internal static void Apply(double coldness, double feelC, double frostbite = 0)
        {
            var p = PlayerDriver.LocalPlayer;
            if (!Plugin.ColdGameplay.Value) coldness = 0;
            if (on != p)
            {
                if (on != null) try { on.controller.m_SpeedMultiplier.RemoveMultiplicativeStackingModifier(speed); on.sprint.chargeSpeed.RemoveMultiplicativeStackingModifier(stamina); } catch { }
                on = p;
                if (p != null) try { p.controller.m_SpeedMultiplier.AddMultiplicativeStackingModifier(speed); p.sprint.chargeSpeed.AddMultiplicativeStackingModifier(stamina); } catch { on = null; }
            }
            severity = Plugin.FrostScreen.Value ? Mathf.Clamp01((float)frostbite) : 0f;   // the screen shows the cold you are in now, not a slow core
            Frost(Plugin.FrostScreen.Value ? Mathf.Max((float)frostbite, Mathf.Clamp01((float)(-feelC / 40))) : 0f);   // from 0 °C felt, full at -40 °C
            if (on == null) return;
            float c = Mathf.Clamp01((float)coldness);
            float s = 1f - 0.15f * c, st = 1f - 0.5f * c;
            if (Mathf.Abs(speed.value - s) > 0.005f) { speed.value = s; on.controller.m_SpeedMultiplier.SetDirty(); }
            if (Mathf.Abs(stamina.value - st) > 0.005f) { stamina.value = st; on.sprint.chargeSpeed.SetDirty(); }
        }

        private static GameObject frostRoot;
        private static UnityEngine.UI.RawImage frostImg;
        private static float frostShown, frostAt = -1f;

        /// <summary>Frost creeping in from the screen edges, the colder you are the further (0..1).</summary>
        private static UnityEngine.UI.RawImage darkImg;
        private static float darkShown, severity;

        private static void Frost(float k)
        {
            float step = frostAt < 0 ? 0f : Mathf.Min(1f, (Time.unscaledTime - frostAt) / 10f);   // called once a second: real elapsed time; a slow ~10 s creep in and out
            frostAt = Time.unscaledTime;
            frostShown += (Mathf.Clamp01(k) - frostShown) * step;   // grows and fades over a few seconds
            if (frostShown < 0.02f && darkShown < 0.02f && severity < 0.02f) { if (frostRoot != null && frostRoot.activeSelf) frostRoot.SetActive(false); return; }
            if (frostRoot == null)
            {
                frostRoot = new GameObject("RealityCheck_Frost");
                Object.DontDestroyOnLoad(frostRoot);
                var canvas = frostRoot.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -5;   // under the game's HUD
                var go = new GameObject("Frost", typeof(RectTransform));
                go.transform.SetParent(frostRoot.transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                frostImg = go.AddComponent<UnityEngine.UI.RawImage>();
                frostImg.raycastTarget = false;
                frostImg.texture = FrostTexture();
                frostImg.material = new Material(Shader.Find("UI/Default"));
            }
            if (!frostRoot.activeSelf) frostRoot.SetActive(true);
            // the worse you are frozen, the narrower you see: a dark ring closes in under the frost
            if (darkImg == null)
            {
                var go = new GameObject("Dark", typeof(RectTransform));
                go.transform.SetParent(frostRoot.transform, false);
                go.transform.SetAsFirstSibling();
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                darkImg = go.AddComponent<UnityEngine.UI.RawImage>();
                darkImg.raycastTarget = false;
                darkImg.texture = DarkTexture();
            }
            darkShown += (severity - darkShown) * Mathf.Min(1f, step);
            float s = Mathf.Clamp01(darkShown);
            darkImg.color = new Color(1, 1, 1, s * 0.95f);
            darkImg.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.6f, 0.85f, s);   // the ring tightens
            // the texture's alpha is "how far in from the edge": a cutoff moved inwards with the cold
            frostImg.color = new Color(1, 1, 1, Mathf.Clamp01(frostShown * 6f));   // the last thin rim fades out instead of popping
            Cut(frostShown);
        }

        /// <summary>A soft dark ring: clear in the middle, black at the corners.</summary>
        private static Texture2D DarkTexture()
        {
            const int w = 256, h = 144;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1) - 0.5f) * 2f * 16f / 9f, v = (y / (float)(h - 1) - 0.5f) * 2f;
                    float r = Mathf.Sqrt(u * u + v * v) / 1.5f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.0f, r));
                    t.SetPixel(x, y, new Color(0.02f, 0.03f, 0.06f, a));
                }
            t.Apply(false);
            return t;
        }

        private static Texture2D frostTex;
        private static Color32[] frostBase, frostNow;
        private static float cutAt = -1;
        private const int FW = 384, FH = 216;

        /// <summary>Re-thresholds the frost mask: only the pixels whose "reach" is within k show.</summary>
        private static void Cut(float k)
        {
            if (Mathf.Abs(k - cutAt) < 0.01f) return;
            cutAt = k;
            float edge = 0.12f + 0.55f * k;   // how far in it reaches (share of the half screen)
            for (int i = 0; i < frostBase.Length; i++)
            {
                var b = frostBase[i];
                float reach = b.a / 255f;   // 0 at the border, 1 in the middle (with crystal noise)
                float a = Mathf.Clamp01((edge - reach) / 0.08f) * (0.55f + 0.4f * k);
                frostNow[i] = new Color32(b.r, b.g, b.b, (byte)(a * 255));
            }
            frostTex.SetPixels32(frostNow);
            frostTex.Apply(false);
        }

        /// <summary>A frost mask made once: distance from the screen edge, broken up by feathery crystal noise.</summary>
        private static Texture2D FrostTexture()
        {
            frostTex = new Texture2D(FW, FH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            frostBase = new Color32[FW * FH];
            frostNow = new Color32[FW * FH];
            var rnd = new System.Random(7);
            float ox = (float)rnd.NextDouble() * 100, oy = (float)rnd.NextDouble() * 100;
            for (int y = 0; y < FH; y++)
                for (int x = 0; x < FW; x++)
                {
                    float u = x / (float)(FW - 1), v = y / (float)(FH - 1);
                    float d = Mathf.Min(Mathf.Min(u, 1 - u) * 16f / 9f, Mathf.Min(v, 1 - v)) * 2f;   // 0 edge .. 1 centre (aspect-corrected)
                    // feathery crystals: sharp ridged noise at a few scales, stretched towards the edge
                    float n = 0, amp = 0.5f, f = 6f;
                    for (int o = 0; o < 4; o++)
                    {
                        float r = 1f - Mathf.Abs(Mathf.PerlinNoise(ox + u * f * 1.78f, oy + v * f) * 2f - 1f);
                        n += r * r * amp; amp *= 0.5f; f *= 2.3f;
                    }
                    float reach = Mathf.Clamp01(d * 0.85f + (0.5f - n) * 0.35f);
                    float white = 0.85f + 0.15f * n;
                    frostBase[y * FW + x] = new Color32((byte)(white * 215), (byte)(white * 235), (byte)(white * 255), (byte)(reach * 255));
                }
            return frostTex;
        }

        /// <summary>Death by cold: the game's own death (shields and revive charms still save you), then its respawn.</summary>
        internal static void Kill()
        {
            var p = PlayerDriver.LocalPlayer;
            if (p == null || p.killed) return;
            Stare.Once("Frozen", "Frozen Solid", "The cold got you. Next time, find some warmth.");
            p.Kill();
        }
    }
}
