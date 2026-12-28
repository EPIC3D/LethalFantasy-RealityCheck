using System;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Visible steam: warm, wet surfaces in cool air – her sweating body and her still-hot footprints.
    /// Vapour only shows when it condenses, so the colder the air (and the warmer and wetter the surface),
    /// the more steam. Drawn with a copy of the game's own "Foot Toon Smoke" (the puff at her steps),
    /// turned white, see-through and slowly rising. Off by default (Feel → Steam).
    /// </summary>
    internal class Steam : MonoBehaviour
    {
        private const int MaxParticles = 200;
        private const float MaxPerSecond = 25f;   // the whole budget, all sources together
        // A +20 °C print boils off 0.3 mm of sweat film in ~15 s; 40 puffs/s at that pace.
        private const double EvapMmPerS = 0.02;
        private const float FreshPuffsPerSecond = 20f;
        private const float PrintPuffsPerSecond = 0.2f, BodyPuffsPerSecond = 4f;
        private readonly System.Collections.Generic.Dictionary<Giantess, float> nextBreath = new System.Collections.Generic.Dictionary<Giantess, float>();
        private float myBreath;
        private readonly System.Collections.Generic.Dictionary<Giantess, Vector3> lastHead = new System.Collections.Generic.Dictionary<Giantess, Vector3>();

        // Who is talking now (set when a dialogue line is shown) and for how long her words make puffs.
        private const float TalkPuffsPerSecond = 3f;
        private static CharacterType talker;
        private static float talkUntil;

        internal static void Talk(CharacterType who, string text)
        {
            talker = who;
            talkUntil = Time.unscaledTime + Mathf.Clamp(0.06f * (text?.Length ?? 30), 1.2f, 5f);   // about as long as the line takes
        }

        /// <summary>A random event at this rate (per second) happens in this frame.</summary>
        private static bool Chance(double perSecond, float dt) => UnityEngine.Random.value < perSecond * dt;

        private static ParticleSystem template;
        private static Material white, whiteFrom;
        private ParticleSystem steam;
        private int scene = -1;
        private float nextFind, budget;
        private bool failed;

        private static readonly HumanBodyBones[] Body =
        {
            // Warm air rises off the top of her: the head (crown) and the shoulders.
            HumanBodyBones.Head, HumanBodyBones.Head, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
        };

        private void Update()
        {
            if (failed) return;
            try { Tick(); }
            catch (Exception e) { failed = true; Plugin.Log.LogWarning("[Steam] off: " + e); }
        }

        private void Tick()
        {
            if (!Plugin.SteamOn.Value || !Plugin.FeelEnabled.Value || PauseMenu.IsPaused) { Pause(); return; }
            int s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (s != scene) { scene = s; steam = null; nextBreath.Clear(); lastHead.Clear(); logged.Clear(); restDir.Clear(); lipsLocal.Clear(); }   // the copy went with the old scene
            if (steam == null && !Make()) return;
            bool lobby = SetupManager.Instance != null && SetupManager.Instance.isLobby;   // the lobby: breath only

            double air = FeelPanel.AirC, mpu = Math.Max(1e-6, FeelPanel.lastMpu);
            // How readily vapour condenses: breath shows from about 7 °C (4 °C in dry air, 12 °C in damp air),
            // full near freezing.
            double onset = 4 + 8 * FeelPanel.HumidityPct / 100;
            double cold = Clamp01((onset - air) / (onset + 2));
            if (cold <= 0) return;
            float dt = Time.deltaTime;
            budget = Mathf.Min(budget + MaxPerSecond * dt, 15f);

            // Her hot footprints: now and then a small wisp from each, fewer as it cools.
            // Her fresh footprints steam only while there is water on them: the hotter the print, the faster
            // its film boils off – a hot print hisses briefly and is dry, a warm one breathes out slowly.
            foreach (var (p, heatC, age) in FeelPanel.HotPrints())
            {
                if (lobby) break;
                if (p.water <= 0) continue;
                double rate = EvapMmPerS * Math.Pow(heatC / 20, 1.5) * Clamp01(p.water / 0.1);   // mm/s; drying patches slow it down at the end
                p.water -= rate * dt;
                double k = cold * Clamp01(rate / EvapMmPerS * 0.5 + 0.05);   // how strong the steam looks now
                if (budget < 1 || !Chance(FreshPuffsPerSecond * rate / EvapMmPerS * cold + PrintPuffsPerSecond * k, dt)) continue;
                float r = (float)(p.radius / mpu);
                Vector2 o = UnityEngine.Random.insideUnitCircle * r;   // anywhere on the print
                Puff(p.pos + new Vector3(o.x, -0.05f * r, o.y), r * UnityEngine.Random.Range(0.12f, 0.25f), (float)(0.2 * p.radius + 0.5) / (float)mpu, 0.4f * (float)k);
            }

            foreach (var g in PausePanel.Giantesses())
            {
                if (g == null || g.animator == null) continue;
                var head = g.animator.GetBoneTransform(HumanBodyBones.Head);
                var foot = g.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                if (head == null || foot == null) continue;
                float h = Mathf.Max(0.01f, head.position.y - foot.position.y) * 1.15f;   // her height in units
                string name = Plugin.BodyOf(Plugin.CharacterOf(g)).name;
                FeelPanel.HerState.TryGetValue(name, out var st);
                // How fast her head moves: her breath is carried along, so she does not walk into it.
                Vector3 carry = Vector3.zero;
                if (lastHead.TryGetValue(g, out var was) && dt > 0) carry = Vector3.ClampMagnitude((head.position - was) / dt, 0.5f * h);
                lastHead[g] = head.position;

                // Her sweating body: a faint wisp here and there, more when she sweats.
                double k = cold * (0.3 + 0.7 * Clamp01(st.sweat));   // warm skin steams in the cold, sweat makes it more
                if (!lobby && k > 0.05 && budget >= 1 && Chance(BodyPuffsPerSecond * k, dt))
                {
                    var which = Body[UnityEngine.Random.Range(0, Body.Length)];
                    var bone = g.animator.GetBoneTransform(which);
                    if (bone != null)
                    {
                        // The crown sits above the head bone; the shoulders' tops a little above theirs.
                        Vector3 top = bone.position + Vector3.up * (which == HumanBodyBones.Head ? 0.06f : 0.015f) * h;
                        Vector2 o = UnityEngine.Random.insideUnitCircle * 0.025f * h;
                        Puff(top + new Vector3(o.x, 0, o.y), 0.03f * h, 0.015f * h, 0.7f * (float)k);
                    }
                }

                // Her breath: a cloud from her mouth with each exhale (bigger breaths come slower).
                float period = 4f * Mathf.Pow(Mathf.Max(1f, h * (float)mpu / 1.7f), 0.25f);
                if (!nextBreath.TryGetValue(g, out float due)) due = Time.time + UnityEngine.Random.value * period;
                if (Plugin.HerBreath.Value && Time.time >= due)
                {
                    nextBreath[g] = Time.time + period * UnityEngine.Random.Range(0.85f, 1.15f);
                    var (mouth, fwd) = Lips(g, head, h);
                    // In front of her lips, big enough to see.
                    float b = 0.8f * Mathf.Clamp(0.15f / (float)mpu, 0.02f * h, 0.05f * h);   // at least 15 cm, but in her proportion (the metre scale is off outside a level)
                    float ahead = Mathf.Clamp(0.05f / (float)mpu, 0.012f * h, 0.02f * h);
                    Close(mouth, h, ref ahead, ref b);
                    for (int n = 0; n < 3; n++)
                        Puff(mouth + fwd * ahead, b, 0f, 0.45f * (float)cold, carry + fwd * 0.05f * h);   // no rise: it follows her mouth's direction
                }
                else nextBreath[g] = Mathf.Max(due, Time.time - 1f);

                // Talking: little puffs with her words while her line is on screen.
                if (Plugin.HerBreath.Value && Time.unscaledTime < talkUntil && Plugin.CharacterOf(g) == talker && Chance(TalkPuffsPerSecond, dt))
                {
                    var (mouth, fwd) = Lips(g, head, h);
                    float ahead = Mathf.Clamp(0.05f / (float)mpu, 0.012f * h, 0.02f * h), tb = 0.8f * Mathf.Clamp(0.1f / (float)mpu, 0.014f * h, 0.035f * h);
                    Close(mouth, h, ref ahead, ref tb);
                    Puff(mouth + fwd * ahead, tb, 0f, 0.4f * (float)cold, carry + fwd * 0.06f * h);
                }
            }

            // Your own breath, in front of your face.
            var me = PlayerDriver.LocalPlayer;
            var cam = Camera.main;
            if (me != null && cam != null && Plugin.PlayerBreath.Value && Time.time >= myBreath)
            {
                // Out of breath (stamina bar low or refilling): quicker, bigger puffs – panting.
                float left = 1f;
                try { var sp = me.sprint; left = Mathf.Clamp01(sp.charge / Mathf.Max(0.01f, sp.maxCharge.GetModifiedValue)); } catch { }
                float pant = 1f - left;
                myBreath = Time.time + Mathf.Lerp(3.7f, 1.0f, pant) * UnityEngine.Random.Range(0.85f, 1.15f);
                float you = (float)(Plugin.PlayerScale() / mpu);   // one metre of you, in units
                // Just below the middle of the view (about the lower third), carried along as you move,
                // short-lived: it billows out fast and is gone in about a second.
                // At your mouth: a little below the eyes and only just in front, drifting gently.
                Vector3 f = cam.transform.forward; f.y = 0;
                f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
                Vector3 carry = me.controller != null ? me.controller.m_Velocity : Vector3.zero;
                carry.y = 0;   // walking along carries it; the controller's ground-hugging pull must not drop it
                Puff(cam.transform.position - Vector3.up * 0.12f * you + f * 0.08f * you, (0.1f + 0.06f * pant) * you, 0.04f * you,
                     (0.04f + 0.07f * pant) * (float)cold, carry + f * (0.08f + 0.08f * pant) * you, 1.1f);   // slower billow, fainter: gone sooner to the eye
            }
        }

        /// <summary>
        /// Her mouth point and where her face points, following the head when it bows or turns. The game's
        /// mouth / head-front points are not always parented to the animated head bone, so the one that is
        /// moves with the head is used (logged once per giantess).
        /// </summary>
        private (Vector3 mouth, Vector3 face) MouthAndFace(Giantess g, Transform head)
        {
            Transform m = g.mouthTransform, f = g.headFrontTransform;
            bool mOk = m != null && m.IsChildOf(head), fOk = f != null && f.IsChildOf(head);
            if (!logged.Contains(g))
            {
                logged.Add(g);
                Plugin.Log.LogInfo($"[Steam] {g.name}: mouth {(m == null ? "-" : m.parent?.name)} on head={mOk}, front {(f == null ? "-" : f.parent?.name)} on head={fOk}");
            }
            if (mOk)
            {
                Vector3 d = m.position - head.position;
                if (d.sqrMagnitude > 1e-8f) return (m.position, d.normalized);
            }
            if (fOk)
            {
                // Only a head-front point (Akipo has no mouth point): it gives the direction, but it can sit
                // well in front of the face – put the mouth at a head's depth from the head bone.
                Vector3 d = f.position - head.position;
                if (d.sqrMagnitude > 1e-8f)
                {
                    d.Normalize();
                    float hh = HeightOf(g, head);
                    return (head.position + d * 0.05f * hh, d);
                }
            }
            // Neither follows the head: keep the head's own rotation from a moment when she looks straight ahead.
            if (!restDir.TryGetValue(g, out var local))
            {
                local = Quaternion.Inverse(head.rotation) * g.transform.forward;
                restDir[g] = local;
            }
            Vector3 face = (head.rotation * local).normalized;
            Vector3 mouth = m != null ? m.position : head.position;
            return (head.position + face * Vector3.Distance(head.position, mouth), face);
        }

        private static float HeightOf(Giantess g, Transform head)
        {
            var foot = g.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            return foot != null ? Mathf.Max(0.01f, head.position.y - foot.position.y) * 1.15f : 1f;
        }

        private readonly System.Collections.Generic.HashSet<Giantess> logged = new System.Collections.Generic.HashSet<Giantess>();
        private readonly System.Collections.Generic.Dictionary<Giantess, Vector3> restDir = new System.Collections.Generic.Dictionary<Giantess, Vector3>();

        /// <summary>
        /// Face to face (a hug, her hand): the camera is closer to her mouth than the puff would start, so it
        /// would appear behind you. Start it nearer her lips and smaller, so you see it come at you.
        /// </summary>
        private static void Close(Vector3 mouth, float h, ref float ahead, ref float size)
        {
            var cam = Camera.main;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, mouth);
            if (d >= 3f * ahead) return;
            float k = Mathf.Clamp(d / (3f * ahead), 0.15f, 1f);
            ahead *= k * 0.5f;
            size *= k;
        }

        /// <summary>How far below the game's mouth point her lips are (share of her height): the rigs differ.</summary>
        private static float LipDrop(Giantess g) => 0.03f;

        // Her lips and the way her face points, kept in the head bone's own frame: taken while she looks
        // straight ahead (the lips a little below the mouth point), then they turn with her head – a bowed
        // head breathes down, not out of her forehead.
        private readonly System.Collections.Generic.Dictionary<Giantess, (Vector3 lips, Vector3 face)> lipsLocal =
            new System.Collections.Generic.Dictionary<Giantess, (Vector3, Vector3)>();

        private (Vector3 lips, Vector3 face) Lips(Giantess g, Transform head, float h)
        {
            var (mouth, face) = MouthAndFace(g, head);
            var inv = Quaternion.Inverse(head.rotation);
            bool level = Mathf.Abs(face.y) < 0.25f;   // looking about straight ahead: (re)learn the lips
            if (level || !lipsLocal.ContainsKey(g))
            {
                Vector3 flat = g.transform.forward; flat.y = 0;
                Vector3 lipsWorld = mouth - Vector3.up * LipDrop(g) * h;
                lipsLocal[g] = (inv * (lipsWorld - head.position), inv * (flat.sqrMagnitude > 1e-6f ? flat.normalized : face));
            }
            var l = lipsLocal[g];
            return (head.position + head.rotation * l.lips, (head.rotation * l.face).normalized);
        }

        /// <summary>One rising, growing, fading puff (size and rise speed in game units).</summary>
        private void Puff(Vector3 pos, float size, float rise, float strength, Vector3 push = default, float life = 0)
        {
            // Only what you can see near you is drawn (the heat and drying go on everywhere): within ~60 units
            // of the camera (plus the puff's own size) and not behind it.
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 d = pos - cam.transform.position;
                float reach = 60f + size;
                if (d.sqrMagnitude > reach * reach || Vector3.Dot(d, cam.transform.forward) < -size) return;
            }
            budget -= 1;
            var ep = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = push + new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f) * rise, rise, UnityEngine.Random.Range(-0.15f, 0.15f) * rise),
                startSize = size * UnityEngine.Random.Range(0.7f, 1.3f),
                startLifetime = life > 0 ? life * UnityEngine.Random.Range(0.8f, 1.2f) : UnityEngine.Random.Range(3f, 5f),
                startColor = new Color(1f, 1f, 1f, Mathf.Clamp01(0.08f + 0.3f * strength)),
                rotation3D = new Vector3(0, UnityEngine.Random.Range(0f, 360f), 0),
            };
            steam.Emit(ep, 1);
        }

        private void Pause()
        {
            if (steam != null && steam.particleCount > 0 && !Plugin.SteamOn.Value) steam.Clear();
        }

        /// <summary>A copy of the game's footstep smoke, made into steam.</summary>
        private bool Make()
        {
            if (template == null)
            {
                if (Time.unscaledTime < nextFind) return false;
                nextFind = Time.unscaledTime + 10f;
                foreach (var ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
                    if (ps != null && ps.name == "Foot Toon Smoke") { template = ps; break; }
                if (template == null) return false;
                Plugin.Log.LogInfo($"[Steam] template '{template.transform.parent?.name}/{template.name}'");
            }
            var go = Instantiate(template.gameObject);
            go.name = "RealityCheck_Steam";
            go.transform.SetParent(null, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.SetActive(true);
            steam = go.GetComponent<ParticleSystem>();
            steam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = steam.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = MaxParticles;
            main.gravityModifier = 0;
            main.startSize3D = false;
            var em = steam.emission; em.enabled = false;            // we emit by hand
            var shape = steam.shape; shape.enabled = false;
            var vel = steam.velocityOverLifetime; vel.enabled = false;
            var force = steam.forceOverLifetime; force.enabled = false;
            var lim = steam.limitVelocityOverLifetime; lim.enabled = true; lim.dampen = 0.05f; lim.limit = float.MaxValue;
            var col = steam.collision; col.enabled = false;
            var sub = steam.subEmitters; sub.enabled = false;
            var ext = steam.externalForces; ext.enabled = false;     // no wind zones lifting it
            var noise = steam.noise; noise.enabled = false;
            var inherit = steam.inheritVelocity; inherit.enabled = false;
            var rot = steam.rotationOverLifetime; rot.enabled = false;
            // Grows as it rises and spreads; fades in quickly and out slowly.
            var size = steam.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.35f), new Keyframe(0.3f, 1.3f), new Keyframe(1, 2.4f)));   // starts small, billows out quickly
            var fade = steam.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            fade.color = grad;
            // The game's smoke is dusty beige: a white copy of its material (once per session).
            var rend = steam.GetComponent<ParticleSystemRenderer>();
            if (rend != null && rend.sharedMaterial != null)
            {
                if (white == null || whiteFrom != rend.sharedMaterial)
                {
                    whiteFrom = rend.sharedMaterial;
                    white = new Material(whiteFrom) { name = "RealityCheck_Steam" };
                    white.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    var tint = new System.Text.StringBuilder();
                    foreach (var p in white.GetTexturePropertyNames()) tint.Append(p).Append(' ');
                    foreach (var c in new[] { "_Color", "_BaseColor", "_TintColor", "_MainColor", "_ShadowColor", "_ShadeColor" })
                        if (white.HasProperty(c)) { var old = white.GetColor(c); white.SetColor(c, new Color(1, 1, 1, old.a)); tint.Append(c).Append("=white "); }
                    Plugin.Log.LogInfo($"[Steam] material '{whiteFrom.name}' shader '{whiteFrom.shader?.name}': {tint}");
                }
                rend.sharedMaterial = white;
                rend.maxParticleSize = 0.35f;   // at most about a third of the screen: huge close puffs layered over each other cost the GPU dearly
            }
            steam.Play();
            Plugin.Log.LogInfo("[Steam] ready");
            return true;
        }

        private static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}
