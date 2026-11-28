using System;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Her own rain (or snow): the sweat she evaporates rises in her warm plume, condenses at the cloud
    /// base and falls back around her. Drawn with a copy of the game's own rain ("Inside Rain" of the
    /// rainfields modifier); below freezing the copy is turned into slow, drifting snowflakes.
    /// </summary>
    internal static class Precip
    {
        /// <summary>Precipitation where you are (mm/h) and whether it falls as snow – set by the feel panel.</summary>
        internal static double MmPerHour;
        internal static bool Snow;

        private static ParticleSystem rain, snow;
        private static float baseRate = 300;
        private static bool searched;
        private static int scene = -1;

        private static float burstStart = -1, burstEnd = -1;
        private static double burstMm;

        /// <summary>A short, dense shower (sweat shaken off her leg) from <paramref name="start"/> for some seconds.</summary>
        internal static void Burst(float start, float seconds, double mmPerHour)
        {
            if (Time.time < burstEnd && burstMm >= mmPerHour) return;
            burstStart = start; burstEnd = start + seconds; burstMm = mmPerHour;
        }

        public static void Tick(bool visible)
        {
            double mm = MmPerHour;
            bool snowNow = Snow, bursting = Time.time >= burstStart && Time.time < burstEnd;
            if (bursting) { mm = Math.Max(mm, burstMm); snowNow = false; }   // warm water from her skin: rain, not snow
            int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (sc != scene) { scene = sc; searched = false; rain = snow = null; }
            bool on = visible && Plugin.HeatGameplay.Value && mm >= 0.02;
            if (!on) { Stop(rain); Stop(snow); return; }
            if (!searched) Create();
            var ps = snowNow ? snow : rain;
            Stop(snowNow ? rain : snow);
            if (ps == null) return;
            var cam = Camera.main;
            if (cam != null) ps.transform.position = cam.transform.position + Vector3.up * 8f;
            // Drizzle 0.2 mm/h is a light sprinkle; 5 mm/h and more is the full effect.
            var em = ps.emission;
            em.rateOverTimeMultiplier = baseRate * (float)Math.Min(2.5, 0.15 + Math.Pow(mm / 5, 0.6));
            if (!ps.isPlaying) ps.Play(true);
        }

        private static void Stop(ParticleSystem ps)
        {
            if (ps != null && ps.isPlaying) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static void Create()
        {
            searched = true;
            ParticleSystem template = null;
            foreach (var p in Resources.FindObjectsOfTypeAll<ParticleSystem>())
                if (p != null && p.name == "Inside Rain") { template = p; break; }
            if (template == null) { Plugin.Log.LogInfo("[Precip] no rain template loaded – no own rain on this map"); return; }

            baseRate = Math.Max(50, template.emission.rateOverTimeMultiplier);
            rain = Copy(template, "RealityCheck_Rain");
            snow = Copy(template, "RealityCheck_Snow");

            // Snow: slow, drifting, round white flakes; no splashes.
            var main = snow.main;
            // Flakes sink at ~1.2 m/s whatever the rain template does (its own velocity/force modules are off).
            main.startSpeedMultiplier = 0f;
            main.gravityModifierMultiplier = 0f;
            main.startLifetimeMultiplier = 12f;
            var force = snow.forceOverLifetime; force.enabled = false;
            var vel = snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -1.0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            main.startSizeMultiplier *= 2.5f;
            main.startColor = new Color(1, 1, 1, 0.9f);
            // Flakes land and melt: on touching the ground they lose 90% of their life and fade out.
            var col = snow.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.dampen = 1f;
            col.bounce = 0f;
            col.lifetimeLoss = 0.92f;
            col.quality = ParticleSystemCollisionQuality.Medium;
            var fade = snow.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.03f), new GradientAlphaKey(1, 0.88f), new GradientAlphaKey(0, 1) });
            fade.color = grad;
            var noise = snow.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.4f;
            var r = snow.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
                // One snow material for the whole session (made from the rain's), not a new one per map.
                if (snowMat == null || snowFrom != r.sharedMaterial)
                {
                    if (snowMat != null) UnityEngine.Object.Destroy(snowMat);
                    snowFrom = r.sharedMaterial;
                    snowMat = new Material(snowFrom) { mainTexture = Flake() };
                    if (snowMat.HasProperty("_BaseMap")) snowMat.SetTexture("_BaseMap", snowMat.mainTexture);
                    snowMat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                }
                r.sharedMaterial = snowMat;
            }
            foreach (var child in snow.GetComponentsInChildren<ParticleSystem>(true))
                if (child != snow) child.gameObject.SetActive(false);   // no rain splats
            Plugin.Log.LogInfo($"[Precip] own rain/snow ready (template rate {baseRate})");
        }

        private static ParticleSystem Copy(ParticleSystem template, string name)
        {
            var go = UnityEngine.Object.Instantiate(template.gameObject);
            go.name = name;
            go.SetActive(true);
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private static Material snowMat, snowFrom;
        private static Texture2D flake;

        /// <summary>A soft white dot (made once).</summary>
        private static Texture2D Flake()
        {
            if (flake != null) return flake;
            const int n = 32;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float a = Mathf.Clamp01(1 - Mathf.Sqrt(dx * dx + dy * dy) * 2);
                    t.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            t.Apply();
            t.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return flake = t;
        }
    }
}
