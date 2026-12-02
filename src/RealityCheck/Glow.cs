using System;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Red-hot footprints: where a print is hotter than ~525 °C (the Draper point, where hot rock starts to
    /// glow) a soft glowing disc lies on it – dark red, cherry, orange, yellow as lava – and fades back to the
    /// game's own print as it cools. The game's ground is never touched. Only stomps of a big giantess (or
    /// one in heels) get that hot.
    /// </summary>
    internal class Glow : MonoBehaviour
    {
        private const double GlowStartC = 525, LavaC = 1200;
        private ParticleSystem ps;
        private ParticleSystem.Particle[] buf = new ParticleSystem.Particle[80];
        private int scene = -1;
        private bool failed;
        private static Material mat;
        private static Texture2D disc;

        private void LateUpdate()
        {
            if (failed) return;
            try { Tick(); }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Glow] off: " + e); }
        }

        private void Tick()
        {
            int s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (s != scene) { scene = s; ps = null; }
            int n = 0;
            if (Plugin.PrintGlow.Value && Plugin.FeelEnabled.Value)
            {
                double air = FeelPanel.AirC, mpu = Math.Max(1e-6, FeelPanel.lastMpu);
                lightCount = 0;
                foreach (var (p, heatC, age) in FeelPanel.HotPrints())
                {
                    double t = air + heatC;
                    if (t < GlowStartC - 25) continue;
                    if (ps == null && !Make()) return;
                    if (n + 2 > buf.Length) break;
                    float r = (float)(p.radius / mpu);
                    var c = Color32For(t);
                    // A steady seed per print: its own crack pattern turn and a slow, uneven flicker.
                    int seed = p.pos.GetHashCode();
                    float turn = (seed & 1023) / 1023f * 360f;
                    float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 0.7f, (seed & 255) * 0.37f);
                    var cracks = c; cracks.a = (byte)(c.a * flicker);
                    // The crust: glowing cracks over the whole print …
                    buf[n++] = new ParticleSystem.Particle
                    {
                        position = p.pos + Vector3.up * 0.012f * r, startSize = 2.1f * r, rotation = turn,
                        startColor = cracks, remainingLifetime = 1f, startLifetime = 1f,
                    };
                    // … and a hotter, brighter core where the blow was strongest.
                    var core = Color32For(t + 150); core.a = (byte)(c.a * 0.7f * flicker);
                    buf[n++] = new ParticleSystem.Particle
                    {
                        position = p.pos + Vector3.up * 0.015f * r, startSize = 1.1f * r, rotation = -turn * 0.7f,
                        startColor = core, remainingLifetime = 1f, startLifetime = 1f,
                    };
                    Light(p.pos + Vector3.up * 0.3f * r, r, t, flicker);
                }
            }
            if (ps != null) ps.SetParticles(buf, n);
            for (int i = lightCount; i < lights.Count; i++) if (lights[i] != null) lights[i].enabled = false;
        }

        // A few orange lights on the hottest prints: the glow lights up the ground and walls around.
        private const int MaxLights = 4;
        private readonly System.Collections.Generic.List<Light> lights = new System.Collections.Generic.List<Light>();
        private int lightCount;

        private void Light(Vector3 at, float r, double t, float flicker)
        {
            if (lightCount >= MaxLights) return;
            if (lightCount >= lights.Count || lights[lightCount] == null)
            {
                var go = new GameObject("RealityCheck_GlowLight");
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
                if (lightCount >= lights.Count) lights.Add(l); else lights[lightCount] = l;
            }
            var light = lights[lightCount++];
            light.enabled = true;
            light.transform.position = at;
            light.range = 1.3f * r;   // the glow reaches just past the print, not the whole square
            // A warm ember orange (a deep red light turns the night's blue into pink), dimmer than a lantern.
            Color c = Color32For(Math.Max(t, 950));
            light.color = new Color(c.r, c.g * 0.9f, c.b * 0.5f);
            light.intensity = Mathf.Clamp01((float)((t - GlowStartC) / 800)) * 1.2f * flicker;
        }

        /// <summary>Glow colour of hot rock: dark red → cherry → orange → yellow, more opaque as it heats.</summary>
        private static Color32 Color32For(double t)
        {
            float x = Mathf.Clamp01((float)((t - GlowStartC) / (LavaC - GlowStartC)));
            Color c = x < 0.4f ? Color.Lerp(new Color(0.35f, 0.02f, 0f), new Color(0.85f, 0.1f, 0.02f), x / 0.4f)
                    : x < 0.75f ? Color.Lerp(new Color(0.85f, 0.1f, 0.02f), new Color(1f, 0.45f, 0.05f), (x - 0.4f) / 0.35f)
                    : Color.Lerp(new Color(1f, 0.45f, 0.05f), new Color(1f, 0.85f, 0.4f), (x - 0.75f) / 0.25f);
            c.a = Mathf.Clamp01((float)((t - (GlowStartC - 25)) / 150)) * 0.9f;
            return c;
        }

        private bool Make()
        {
            if (mat == null)
            {
                Shader sh = null;
                foreach (var name in new[] { "Universal Render Pipeline/Particles/Unlit", "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended" })
                    if ((sh = Shader.Find(name)) != null) break;
                if (sh == null) { failed = true; Plugin.Log.LogWarning("[Glow] no unlit particle shader found"); return false; }
                mat = new Material(sh) { name = "RealityCheck_Glow", hideFlags = HideFlags.DontUnloadUnusedAsset, mainTexture = Disc() };
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", disc);
                if (mat.HasProperty("_Surface")) { mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); }   // transparent, alpha
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = 3000;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                Plugin.Log.LogInfo($"[Glow] shader '{sh.name}'");
            }
            var go = new GameObject("RealityCheck_Glow");
            ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = buf.Length;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1f;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;   // lies flat on the ground
            r.maxParticleSize = 1000f;   // Unity caps a particle at half the screen: close up it would shrink
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return true;
        }

        /// <summary>
        /// Cracked glowing crust: a round spot, fading at the edge, its glow concentrated in a web of cracks
        /// (Voronoi cell borders) – cooled plates of rock with the heat showing through between them.
        /// </summary>
        private static Texture2D Disc()
        {
            if (disc != null) return disc;
            const int n = 256, cells = 30;
            var rnd = new System.Random(7);
            var pts = new Vector2[cells];
            for (int i = 0; i < cells; i++) pts[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var uv = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                    float d1 = 9, d2 = 9;
                    foreach (var p in pts)
                    {
                        float d = (uv - p).sqrMagnitude;
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
                    float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);              // 0 on a crack
                    float crack = Mathf.Clamp01(1 - edge / 0.03f);
                    crack = crack * crack + 0.35f * Mathf.Clamp01(1 - edge / 0.08f);   // a sharp bright line with a soft halo
                    float dx = uv.x - 0.5f, dy = uv.y - 0.5f;
                    float round = Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) * 2));
                    // The plates are a dark, cooled crust (nearly black, covering the ground); the cracks between
                    // them carry the glow at full colour.
                    float lit = Mathf.Clamp01(crack);
                    float v = Mathf.Lerp(0.12f, 1f, lit);
                    float a = round * Mathf.Lerp(0.55f, 1f, lit);
                    t.SetPixel(x, y, new Color(v, v, v, a));
                }
            t.Apply();
            return disc = t;
        }
    }
}
