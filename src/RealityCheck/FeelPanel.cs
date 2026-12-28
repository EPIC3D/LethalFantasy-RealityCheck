using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Bottom-left gameplay readout: how warm the air feels to YOU and how your body copes.
    /// Felt temperature = air temperature + her radiant warmth (or her skin when you touch her).
    /// Your core temperature follows a simple heat balance, so heat builds up over time.
    /// </summary>
    internal static class FeelPanel
    {
        private static GameUI owner;
        private static GameObject root;
        private static TextMeshProUGUI text;
        private static float nextUpdate, lastUpdate;
        private static double core = 37.0;
        private static bool wasDead, survivalWas, heatDangerWas;
        private static float nextMpu;
        private static int groundMask;
        private static readonly RaycastHit[] groundHits = new RaycastHit[64];
        private static float graceUntil;
        private static int graceScene = -1;
        private static Giantess windG;
        private static double windMpu, windSlow = 1;
        private static double sweatLevel, activity = 1;

        /// <summary>A potion: your body temperature back to normal.</summary>
        internal static void Cure() { core = 37; sweatLevel = 0; feltSmooth = double.NaN; fatalTime = 0; frost = 0; Shiver.Amount = 0; }              // 0 … 1 of what your skin can sweat right now
        private static double feltSmooth = double.NaN, windSmooth;
        private const double SweatOnsetSeconds = 120, SweatFadeSeconds = 300, FeelSeconds = 30;   // FeelSeconds is real time (display smoothing)

        // Your body (normal adult).
        private const double BodyHeatW = 150;          // moving around
        private const double SkinAreaM2 = 1.9;
        private const double ExchangeW_m2K = 9;        // radiation + convection
        private const double SweatMaxW = 400;          // evaporative cooling in open air
        private const double SweatEnclosedW = 50;      // in her hand / hug: humid, little airflow
        private const double PlayerMassKg = 75, HeatCapacity = 3500;
        private const double RecoverSeconds = 200;     // core drifts back to 37 °C when you can cool
        private const double ExhaleShare = 0.4;        // part of each breathing cycle spent exhaling
        private const double ClothingFactor = 0.3;     // clothes cut the extra cold loss to ~30%
        private const double ChillLossW = 100;         // net loss above this (cold and/or wind) chills you

        /// <summary>True while she holds, hugs or touches you.</summary>
        internal static bool Busy;

        private const float ShowSeconds = 6f;   // how long a new state stays on screen
        private static string lastState;
        private static float stateChangedAt = -100, feelAlpha;
        private static bool herEffect, danger;
        private static CanvasGroup feelGroup;

        public static void Tick(GameUI ui)
        {
            if (owner != ui || root == null)
            {
                owner = ui;
                var font = ui.GetComponentInChildren<TextMeshProUGUI>(true);
                (root, text) = Ui.CreatePanel(ui.canvas, font,
                    new Vector2(0.01f, 0.02f), new Vector2(0.42f, 0.30f), "RealityCheck_FeelPanel", 20, background: false);
                text.alignment = TextAlignmentOptions.BottomLeft;
                text.enableAutoSizing = false; // fixed size: lines appearing or disappearing must not shrink the text
                text.fontSize = 22;
                text.enableWordWrapping = false;
                core = 37.0;
                sweatLevel = 0;
                feltSmooth = double.NaN;
                windSmooth = 0;
                Wind.Reset();
                lastUpdate = Time.time;
            }

            // Coming back to life (any death: stepped on, frozen …): a normal, warm body, like after a potion.
            // Read before the return below: the game hides its HUD while you are dead.
            var lp = PlayerDriver.LocalPlayer;
            if (lp != null)
            {
                bool dead = lp.killed;
                if (wasDead && !dead) { Cure(); graceUntil = Time.unscaledTime + 15f; }
                wasDead = dead;
            }
            if (Time.unscaledTime >= nextMpu)   // also for the report, the quakes and other mods while this panel is off
            {
                nextMpu = Time.unscaledTime + 1f;
                double m = Plugin.MetresPerUnit();
                if (m > 0) lastMpu = m;
            }

            var ls = LevelSelect.Instance;
            bool levelSelect = ls != null && ls.canvas != null && ls.canvas.enabled;
            bool show = Plugin.FeelEnabled.Value && ui.canvas != null && ui.canvas.enabled && !PauseMenu.IsPaused && !levelSelect
                        && PlayerDriver.LocalPlayer != null && !Ui.CraftingOpen();
            if (root.activeSelf != show) root.SetActive(show);
            Blackout(ui, show, text);
            Precip.Tick(show);
            if (!show)
            {
                Wind.Reset();   // no stale positions after a pause or menu
                Busy = false;   // nothing stays frozen while the panel is off
                Shiver.Amount = 0;
                if (!Plugin.FeelEnabled.Value)
                {
                    HerDrip.Clear(); WarmSpots.Clear(); Precip.MmPerHour = 0;   // nothing stale for other mods
                    ColdEffects.Apply(0, 20, 0);   // the frost and the slowdown fade out
                }
                return;
            }

            // Only when something happens: fade in fast, fade out after a few seconds of nothing new.
            bool wanted = !Plugin.FeelOnChange.Value || herEffect || danger || Time.unscaledTime - stateChangedAt < ShowSeconds;
            feelAlpha = Mathf.MoveTowards(feelAlpha, wanted ? 1 : 0, Time.unscaledDeltaTime / (wanted ? 0.25f : 1f));
            if (feelGroup == null) feelGroup = root.GetComponent<CanvasGroup>() ?? root.AddComponent<CanvasGroup>();
            feelGroup.alpha = feelAlpha;
            feelGroup.blocksRaycasts = false;
            // Body-part speeds are sampled every frame (a swinging foot must not cancel out); the panel reads the peak.
            if (windG != null && Time.deltaTime > 0)
                Wind.SampleFrame(windG, Ui.Eye() ?? PlayerDriver.LocalPlayer.transform.position, windMpu, Plugin.HeightOf(windG), Time.deltaTime, 1 / windSlow);
            int scn = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scn != graceScene) { graceScene = scn; Cure(); graceUntil = Time.unscaledTime + 15f; }
            if (Time.time < nextUpdate) return;

            float now = Time.time;               // game time: frozen while paused
            double dt = Math.Min(5, now - lastUpdate);
            lastUpdate = now;
            nextUpdate = now + 1f; // at most once a second
            text.text = Update(dt * Plugin.BodyTimeScale.Value);   // your body runs on (sped-up) game time
            Ui.FitToText(root, text, new Vector2(0.01f, 0.02f), new Vector2(0, 0));
        }

        // --- Passing out from the heat: the screen goes black, then you come to, cooled down a little ---------
        // Only a screen effect: no damage, no death. Game time, so a pause freezes it too.
        private const float FadeToBlack = 2.5f, StayBlack = 4f, FadeBack = 2.5f;
        private static GameObject blackRoot;
        private static UnityEngine.UI.Image blackImg;
        private static TextMeshProUGUI blackText;
        private static float blackStart = -1;
        private static double fatalTime;
        private const double FrostLimit = 180;   // frostbite dose that kills (~10 min body time at -40 °C felt)
        private static double frost;

        private static void Blackout(GameUI ui, bool visible, TMP_Text font)
        {
            if (blackRoot == null)
            {
                blackRoot = new GameObject("RealityCheck_Blackout", typeof(RectTransform));
                blackRoot.transform.SetParent(ui.canvas.transform, false);
                var rt = (RectTransform)blackRoot.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                blackImg = blackRoot.AddComponent<UnityEngine.UI.Image>();
                blackImg.raycastTarget = false;
                var t = new GameObject("Text", typeof(RectTransform));
                t.transform.SetParent(blackRoot.transform, false);
                var trt = (RectTransform)t.transform;
                trt.anchorMin = new Vector2(0.1f, 0.4f); trt.anchorMax = new Vector2(0.9f, 0.6f); trt.offsetMin = trt.offsetMax = Vector2.zero;
                blackText = t.AddComponent<TextMeshProUGUI>();
                if (font != null) blackText.font = font.font;
                blackText.fontSize = 40;
                blackText.alignment = TextAlignmentOptions.Center;
                blackText.raycastTarget = false;
                blackRoot.SetActive(false);
            }
            if (blackStart < 0 || !visible) { if (blackRoot.activeSelf) blackRoot.SetActive(false); return; }

            float t0 = Time.time - blackStart;
            float a = t0 < FadeToBlack ? t0 / FadeToBlack
                : t0 < FadeToBlack + StayBlack ? 1f
                : 1f - (t0 - FadeToBlack - StayBlack) / FadeBack;
            if (t0 >= FadeToBlack + StayBlack && core > 38.5) Revive();
            blackImg.color = new Color(0, 0, 0, Mathf.Clamp01(a));
            blackText.text = t0 < FadeToBlack + StayBlack ? "Everything goes dark…" : "You come to. Somehow you're alive – stay out of her heat.";
            blackText.color = new Color(1, 1, 1, Mathf.Clamp01(t0 < FadeToBlack ? (t0 - 1f) / 1f : a));
            blackRoot.transform.SetAsLastSibling();
            if (!blackRoot.activeSelf) blackRoot.SetActive(true);
            if (t0 >= FadeToBlack + StayBlack + FadeBack) { blackStart = -1; blackRoot.SetActive(false); }
        }

        /// <summary>Waking up: your body has cooled while you were out (as if moved into the shade).</summary>
        private static void Revive()
        {
            core = 38.5;
            sweatLevel = 1;
            stateChangedAt = Time.unscaledTime;
            Stare.Once("Fainted", "Too Hot to Handle", "You fainted from her heat. She didn't even notice.");
        }

        /// <summary>Closest giantess: distance from you to her body and to her mouth (m), her stats, and your height above her feet (m).</summary>
        private static (double distance, SizeStats s, double altitude, double mouth, Giantess g, double mPerUnit, double facing) Nearest()
        {
            Vector3 bodyPos = PlayerDriver.LocalPlayer.transform.position;
            Vector3? eye = Ui.Eye();
            double best = double.PositiveInfinity, altitude = 0, mouthDist = double.PositiveInfinity, bestMpu = 1, facing = 0;
            Giantess bestG = null;
            SizeStats bestStats = null;
            foreach (var g in PausePanel.Giantesses())
            {
                if (g.headTransform == null) continue;
                Vector3 feet = g.transform.position, head = g.headTransform.position;
                float headUnits = head.y - feet.y;
                if (headUnits <= 0.01f) continue;
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                float h = Plugin.HeightOf(g);
                double mPerUnit = Math.Max(1e-6, Plugin.MetresPerUnit());   // fixed scale: her head moves when she crouches
                // You: your eyes (camera) and the feet under them; without a camera, the body position.
                Vector3 yourHead = eye ?? bodyPos + Vector3.up * (float)(1.58 / mPerUnit);
                Vector3 p = yourHead - Vector3.up * (float)(1.6 / mPerUnit);
                // Her body as a vertical line from feet to head, ~12% of her height in radius.
                Vector3 axis = head - feet;
                float t = Mathf.Clamp01(Vector3.Dot(p - feet, axis) / axis.sqrMagnitude);
                double d = Vector3.Distance(p, feet + axis * t) * mPerUnit - 0.12 * h;
                if (d < best)
                {
                    best = Math.Max(0, d);
                    bestStats = SizeStats.Compute(body.height, body.mass, h, body.footL, body.footW);
                    altitude = Math.Max(0, (p.y - feet.y) * mPerUnit);   // climbing her lifts you into thinner, colder air
                    Vector3 mouth = g.mouthTransform != null ? g.mouthTransform.position : head;
                    mouthDist = Vector3.Distance(yourHead, mouth) * mPerUnit;
                    facing = BreathFacing(g, head, mouth, yourHead);
                    bestG = g;
                    bestMpu = mPerUnit;
                }
            }
            return (best, bestStats, altitude, mouthDist, bestG, bestMpu, facing);
        }

        /// <summary>
        /// 1 when you are in the jet of her breath, falling to 0 outside it. The jet leaves her face forward
        /// (headFront direction) tilted ~25° down (breathing out through the nose); the cone is ~20° wide.
        /// </summary>
        private static double BreathFacing(Giantess g, Vector3 head, Vector3 mouth, Vector3 you)
        {
            Vector3 forward = g.headFrontTransform != null ? (g.headFrontTransform.position - head) : g.headTransform.forward;
            if (forward.sqrMagnitude < 1e-6f) return 0;   // unknown direction: not towards you
            forward.Normalize();
            // Keep her head's pitch (she may look down at you); tilt the jet 25° further down, towards her chin.
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
            Vector3 chin = Vector3.Cross(right.normalized, forward).normalized;
            Vector3 jet = (forward * Mathf.Cos(25f * Mathf.Deg2Rad) + chin * Mathf.Sin(25f * Mathf.Deg2Rad)).normalized;
            Vector3 toYou = you - mouth;
            if (toYou.sqrMagnitude < 1e-6f) return 1;
            double angle = Vector3.Angle(jet, toYou);
            return Math.Exp(-(angle / 20) * (angle / 20));
        }

        /// <summary>
        /// Contact during her interactions (user's mapping): pet = hand, hug = chest + hand + breath,
        /// lap = body/thigh + hand, foot massage = sole, carried = hand.
        /// cover = share of you her skin covers; enclosed = humid, little airflow (poor sweating).
        /// </summary>
        private static (string name, double skinC, double cover, bool enclosed, bool breath) Interaction(Giantess g)
        {
            try
            {
                var b = g != null && g.aiLogic != null ? g.aiLogic.currentBehaviour : null;
                if (b == null) return (null, 0, 0, false, false);
                string t = b.GetType().Name;
                if (t.Contains("Hug")) return ("chest & hands", 34.5, 0.9, true, true);   // chest, breath, left hand under you, right hand on top
                if (t.Contains("Lap")) return ("lap & left hand", 33, 0.7, true, false);
                if (t.Contains("FootMassage")) return ("left sole", 29, 0.4, false, false);
                if (t.Contains("Pet")) return ("right hand", 34, 0.5, false, false);
                if (t.Contains("GrabPlayer")) return ("hand", 34, 0.8, true, false);
                // Revived on her open, upturned palm: warm skin only under you, the rest of you in the open air.
                if (t.Contains("Revive")) return ("open palm", 34, 0.25, false, false);
            }
            catch { }
            return (null, 0, 0, false, false);
        }

        private static string OxygenFor(double alt)
        {
            int lvl = SizeStats.OxygenLevel(alt);
            string pct = Fmt.Num(SizeStats.PressureRatio(alt) * 100) + "%";
            return lvl switch
            {
                1 => $"<color={PausePanel.Warn}>{pct} · thin air, you get short of breath</color>",
                2 => $"<color={PausePanel.Warn}>{pct} · hypoxia, headache and dizziness</color>",
                3 => $"<color={PausePanel.Bad}>{pct} · death zone, minutes to pass out</color>",
                4 => $"<color={PausePanel.Bad}>{pct} · your blood would boil</color>",
                _ => $"<color={PausePanel.Bad}>{pct} · space</color>",
            };
        }

        // --- Her heat piling up on the map --------------------------------------------------------
        // Each giantess warms the air within ~her height around her (mixed up to max(1 km, her height)).
        // Fantasy body heat (every cell like ours, ∝ k³); a light wind (3 m/s) slowly airs the region out:
        // dT/dt = P / C − T / τ, τ = radius / wind. Steady state ≈ +2 °C at 1 km tall, ~+30 °C at 10 km.
        private const double BuildupWind = 3, AirHeatPerM3 = 1000;   // J/(m³·K), air ~0.85 kg/m³ on average
        private static readonly Dictionary<Giantess, double> buildup = new Dictionary<Giantess, double>();
        private static int buildupScene = -1;
        private static bool loggedMpu;
        private static double printAirSmooth;
        internal static double lastMpu = 1;
        /// <summary>For the public API: each giantess's warmed air (centre, radius in units, warming °C).</summary>
        internal static readonly List<(Vector3, float, float)> WarmSpots = new List<(Vector3, float, float)>();
        private static string Her => PausePanel.Giantesses().Count() > 1 ? "THEIR" : "HER";
        private static double buildupAtYou, drawAtYou, printAtYou, mmAtYou;
        private static Vector3 drawWind;


        // --- Fresh footprints: crushing the ground turns her step's work into heat, ΔT ≈ p / (ρ·c) ---------
        // (rock/soil ρ·c ≈ 2.2 MJ/m³K). A print cools in minutes when small, in up to half an hour when huge.
        /// <summary>A fresh footprint. water: the film on it in mm (her sweat, wet ground), used up by steam.</summary>
        internal class Print { public Vector3 pos; public double radius, heatC, born, tau, water; }

        /// <summary>Fresh footprints still warmer than the ground: position, radius (m) and excess heat (°C).</summary>
        internal static IEnumerable<(Print print, double heatC, float age)> HotPrints()
        {
            foreach (var p in prints)
            {
                double left = p.heatC * Math.Exp(-(Time.time - p.born) / p.tau);
                if (left > 1) yield return (p, left, (float)(Time.time - p.born));
            }
        }

        /// <summary>Open-air temperature (°C) and humidity (%) where you are, for effects (steam).</summary>
        internal static double AirC = 15, HumidityPct = 50;
        private static readonly List<Print> prints = new List<Print>();
        private static readonly Dictionary<GiantessFootIK, bool> wasGrounded = new Dictionary<GiantessFootIK, bool>();
        private static readonly Dictionary<GiantessFootIK, float> lastLanding = new Dictionary<GiantessFootIK, float>();

        /// <summary>
        /// One of her steps landed (the game's own footstep event: its sound, dust and ground paint): a warm print.
        /// Called by StepHook for every step of every giantess.
        /// </summary>
        /// <summary>
        /// Water left on a fresh print (mm): a little soil moisture, the sweat film off her sole (more as she
        /// sweats), and wet ground when it rains or snows on you.
        /// </summary>
        private static double PrintWater(string name, SizeStats s = null)
        {
            double w = 0.02 + (s != null ? SqueezedWater(s) : 0);
            if (name != null && HerState.TryGetValue(name, out var st)) w += 0.3 * Math.Max(0, Math.Min(1, st.sweat)) * (s?.ShoeSweat ?? 1);   // shoes keep her sweat
            if (Precip.MmPerHour > 0.1 || Precip.Snow) w += 0.3;
            return w;
        }

        // Water held by each ground layer (share of its volume), in the order of SizeStats.Ground.
        private static readonly double[] LayerMoisture = { 0.25, 0.35, 0.10, 0.05, 0.01 };

        /// <summary>
        /// Pore water squeezed up when her foot sinks in (mm over the print): the depth she sinks (as on the
        /// LIMITS page) through each layer × its moisture × ~30% pressed out. Only a surface film can steam
        /// off; the rest soaks back in, so it is capped at 5 mm.
        /// </summary>
        private static double SqueezedWater(SizeStats s)
        {
            double depth = s.SinkDepth().depth;
            if (depth <= 0) return 0;
            double mm = 0, top = 0;
            for (int i = 0; i < SizeStats.Ground.Length && top < depth; i++)
            {
                double bottom = Math.Min(depth, SizeStats.Ground[i].depth);
                mm += (bottom - top) * 1000 * LayerMoisture[Math.Min(i, LayerMoisture.Length - 1)] * 0.3;
                top = bottom;
            }
            return Math.Min(5, mm);
        }

        /// <summary>
        /// A jump stomp lands: her fall (a fantasy jump, 0.35 m × k – twice that for a big jump) on both soles;
        /// half the energy heats the crushed layer under each foot.
        /// </summary>
        private static void AddPrint(Giantess g, SizeStats s, string name, Vector3 foot, double heat)
        {
            if (heat < 0.5) return;
            // The foot bone sits at the ankle: the print is on the ground right below it (not her own body).
            Vector3 pos = foot;
            float reach = (float)(0.2 * s.Height / Math.Max(1e-6, lastMpu));
            float best = float.MaxValue;
            // no allocation, ground-like layers only (not her, you, items or flying debris), reach capped
            if (groundMask == 0) groundMask = ~LayerMask.GetMask("Giantess", "Player", "Item", "UI", "Ignore Raycast");
            reach = Mathf.Min(reach, 4000f)   /* her ankle is hundreds of metres up at the largest size */;
            int nh = Physics.RaycastNonAlloc(foot + Vector3.up * 0.05f * reach, Vector3.down, groundHits, reach, groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nh; i++)
            {
                var hit = groundHits[i];
                if (hit.distance < best && !hit.transform.IsChildOf(g.transform)) { best = hit.distance; pos = hit.point; }
            }
            prints.Add(new Print
            {
                pos = pos, radius = Math.Sqrt(s.SoleArea / Math.PI), heatC = heat, born = Time.time,
                tau = Math.Min(1800, Math.Max(60, 30 * Math.Sqrt(s.K))),
                water = PrintWater(name, s),
            });
            if (prints.Count > 40) prints.RemoveAt(0);
            ShakeOff(s, name, pos);
        }

        /// <summary>A jump lands: her real fall (drop in game units) on both soles; half the energy heats the crushed layer.</summary>
        internal static void AddJumpLanding(Giantess g, Vector3 foot, float dropUnits)
        {
            if (g == null || !Plugin.HeatGameplay.Value || LootZoneManager.Instance == null) return;
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            var s = Footwear.Apply(SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(g), body.footL, body.footW), g);
            double depth = Math.Max(0.05, 0.02 * s.FootLength);
            double drop = dropUnits * lastMpu;
            double heat = 0.5 * s.JumpStompEnergy(drop) / (2.2e6 * 2 * s.SoleArea * depth);
            AddPrint(g, s, body.name, foot, heat);
            Plugin.Log.LogInfo($"[Jump] {body.name} lands after {drop:0} m: +{heat:0} °C per print");
        }

        internal static void AddStep(Giantess g, Vector3 foot, bool stomp = false)
        {
            if (g == null || !Plugin.HeatGameplay.Value || LootZoneManager.Instance == null)
                return;
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            var s = Footwear.Apply(SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(g), body.footL, body.footW), g);
            // The ground only takes the work of being squeezed (~20% compaction), not the full pressure.
            double crush = 0.2 * s.GroundPressurePa / 2.2e6;
            // Her warm sole (34 °C) rests on the ground for seconds: the surface takes on about half the
            // difference (skin and soil conduct heat about alike) – in the cold this is the bigger part.
            double contact = Math.Max(0, 0.5 * (SizeStats.SkinK - 273.15 - AirC)) * (1 - s.ShoeInsulation);   // a shoe sole holds her warmth back
            double heat = crush + contact;
            if (stomp) heat = Math.Max(heat, StompPrintHeat(s));   // an angry stomp: the blow's energy heats the crushed layer
            if (heat < 0.5) return;
            AddPrint(g, s, body.name, foot, heat);
        }

        // --- Sweat shaken off by her step ---------------------------------------------------------------
        // The sweat film running down her leg is jolted loose when the foot lands. It does not fall as big drops
        // (surface tension caps drops at ~5 mm, bigger blobs are torn apart by the air), but as a short, dense
        // shower around the foot, arriving after the fall time from her ankles and calves (~9 m/s).
        private static void ShakeOff(SizeStats s, string name, Vector3 landing)
        {
            if (s.Height < 50 || !Plugin.HerSweat.Value || !HerState.TryGetValue(name, out var st) || st.sweat < 0.3) return;
            var me = PlayerDriver.LocalPlayer;
            if (me == null) return;
            Vector3 off = me.transform.position - landing; off.y = 0;
            double d = off.magnitude * lastMpu, radius = 1.5 * Math.Sqrt(s.SoleArea / Math.PI) + 0.05 * s.Height;
            if (d > radius) return;
            double drop = 0.12 * s.Height;                          // shaken from her ankles and calves
            double wet = Math.Min(1, (st.sweat - 0.3) / 0.7);       // drenched: the most water
            Precip.Burst(Time.time + (float)Math.Min(30, drop / 9), (float)Math.Min(6, 1.5 + drop / 200), 10 + 50 * wet);
        }

        /// <summary>
        /// She stomped on you: half of the stomp's kinetic energy turns into heat in the crushed layer under
        /// her sole (~2% of her foot length deep); the rest goes into the quake and flying debris.
        /// </summary>
        /// <summary>Half of a stomp's kinetic energy heats the crushed layer (~2% of her foot deep) under her sole, °C.</summary>
        internal static double StompPrintHeat(SizeStats s)
        {
            double depth = Math.Max(0.05, 0.02 * s.FootLength);
            return 0.5 * s.StompEnergy(s.StompSpeedReal) / (2.2e6 * s.SoleArea * depth);
        }

        internal static void StompHeat()
        {
            if (!Plugin.HeatGameplay.Value) return;
            var me = PlayerDriver.LocalPlayer;
            if (me == null) return;
            Giantess best = null;
            float bestD = float.MaxValue;
            foreach (var g in PausePanel.Giantesses())
            {
                float d = Vector3.Distance(me.transform.position, g.transform.position);
                if (d < bestD) { bestD = d; best = g; }
            }
            if (best == null) return;
            var body = Plugin.BodyOf(Plugin.CharacterOf(best));
            var s = Footwear.Apply(SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(best), body.footL, body.footW), best);
            // the print goes where her sole is, not where you stood: on a near miss there is no print under you
            if (best.animator == null) return;
            var lf = best.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rf = best.animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (lf == null || rf == null) return;
            Vector3 you = me.transform.position;
            Vector3 foot = (lf.position - you).sqrMagnitude < (rf.position - you).sqrMagnitude ? lf.position : rf.position;
            double mpu = Math.Max(1e-6, Plugin.MetresPerUnit());
            Vector2 d2 = new Vector2(foot.x - you.x, foot.z - you.z);
            if (d2.magnitude > s.FootLength / mpu + 1) return;   // ankle bone: the sole reaches a foot length
            double heat = StompPrintHeat(s);
            heat = Math.Max(heat, 0.2 * s.GroundPressurePa / 2.2e6);   // at least a normal step's warmth
            if (heat < 0.5) return;
            // held under her foot the game hurts you every frame: keep one print warm instead of adding more
            foreach (var p in prints)
                if (Time.time - p.born < 2f && new Vector2(p.pos.x - foot.x, p.pos.z - foot.z).magnitude < p.radius / mpu)
                {
                    p.heatC = Math.Max(p.heatC, heat); p.born = Time.time;
                    return;
                }
            prints.Add(new Print
            {
                pos = new Vector3(foot.x, you.y, foot.z), radius = Math.Sqrt(s.SoleArea / Math.PI), heatC = heat, born = Time.time,
                tau = Math.Min(1800, Math.Max(60, 30 * Math.Sqrt(s.K))),
                water = PrintWater(null),
            });
            if (prints.Count > 40) prints.RemoveAt(0);
        }

        /// <summary>Extra warmth (°C) from fresh footprints where you stand: full on the print, fading off it.</summary>
        private static double PrintHeat(Vector3 you, double mpu)
        {
            double best = 0;
            prints.RemoveAll(p => Time.time - p.born > 4 * p.tau);
            foreach (var p in prints)
            {
                double left = p.heatC * Math.Exp(-(Time.time - p.born) / p.tau);
                double d = Vector3.Distance(you, p.pos) * mpu;
                double off = Math.Max(0, d - p.radius) / 2.0;   // felt only on and right at the print (a couple of metres)
                best = Math.Max(best, left / (1 + off * off));
            }
            return best;
        }

        /// <summary>How much her (and her neighbours') heat has warmed the air around each giantess, °C.</summary>
        internal static readonly Dictionary<string, double> AtHer = new Dictionary<string, double>();

        // --- Her own body temperature ----------------------------------------------------------------
        // She makes heat (Real: whale-like ∝ k^2.25, Fantasy: every cell like ours ∝ k³). Her skin (core − 3 °C)
        // loses heat to the air (dry: convection + radiation, warms the air) and by sweating (latent: humid
        // air and clouds, no local warming). What neither removes heats her up; a hotter skin loses more.
        // Below 37 °C she holds her temperature (less blood to the skin).
        internal static readonly Dictionary<string, double> HerDrip = new Dictionary<string, double>();
        internal static readonly Dictionary<string, (double core, double sweat)> HerState = new Dictionary<string, (double, double)>();
        private static readonly Dictionary<Giantess, double> herCore = new Dictionary<Giantess, double>();

        internal static double HerHeatW(SizeStats s) => Plugin.HeatModelSetting.Value == HeatModel.Real ? s.HeatKleiberW : s.HeatRealW;

        /// <summary>Her skin temperature now (34 °C until she warms up).</summary>
        internal static double HerSkinC(Giantess g) => herCore.TryGetValue(g, out double c) ? c - 3 : SizeStats.NormalSkinC;

        private static double HerBody(Giantess g, string name, SizeStats s, double warmed, double dt)
        {
            if (!herCore.TryGetValue(g, out double core)) core = 37;
            double net = s.NetHeat(HerHeatW(s));                               // breathing takes its share (latent)
            double mid = s.Height / 2, airMid = Climate.TempAt(mid) + warmed;
            double dryCap = SizeStats.NonEvapWm2 * s.SurfaceArea * Math.Sqrt(SizeStats.DensityRatio(mid))
                            * Math.Max(0, core - 3 - airMid) / (SizeStats.NormalSkinC - 15);
            double dry = dryCap, sweat = 0;
            if (net < dryCap && core <= 37) dry = net;                         // she keeps warm: holds 37 °C
            else sweat = Math.Min(s.MaxEvapW, Math.Max(0, net - dry) * Math.Min(1, Math.Max(0.3, core - 36.5)));
            core += (net - dry - sweat) * dt / (SizeStats.BodyHeatCapacity * s.Mass);
            core = Math.Max(36, Math.Min(46, core));
            herCore[g] = core;
            HerState[name] = (core, s.MaxEvapW > 0 ? sweat / s.MaxEvapW : 0);
            // Sweat that runs off instead of evaporating (kg/s): glands make up to twice what the skin can evaporate
            // when she overheats, and even a drenched normal body drips ~30% of its sweat.
            double ratio = s.MaxEvapW > 0 ? sweat / s.MaxEvapW : 0;
            double made = Math.Min(Math.Max(0, net - dry), 2 * s.MaxEvapW);
            HerDrip[name] = (Math.Max(0, made - sweat) + 0.3 * sweat * Math.Max(0, Math.Min(1, (ratio - 0.7) / 0.3))) / 2.43e6;
            return dry;
        }

        private static void Buildup(double dt, double mpu)
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (scene != buildupScene) { buildupScene = scene; loggedMpu = false; buildup.Clear(); AtHer.Clear(); prints.Clear(); wasGrounded.Clear(); lastLanding.Clear(); herCore.Clear(); HerState.Clear(); HerDrip.Clear(); WarmSpots.Clear(); }
            buildupAtYou = 0;
            drawAtYou = 0;
            printAtYou = 0;
            mmAtYou = 0;
            Vector3 drawVec = Vector3.zero;
            var spots = new List<(string name, Vector3 pos, double r, double t)>();
            var me = PlayerDriver.LocalPlayer;
            if (!Plugin.HeatGameplay.Value) { buildup.Clear(); AtHer.Clear(); herCore.Clear(); HerState.Clear(); HerDrip.Clear(); WarmSpots.Clear(); return; }   // switched off: no build-up, no draw
            if (me == null || dt <= 0 || LootZoneManager.Instance == null) return;   // missions only
            if (!loggedMpu)
            {
                loggedMpu = true;
                Plugin.Log.LogInfo($"[Probe] metres per unit (from her body) {mpu:0.###}, you {me.transform.localScale.y:0.##} scale");
            }
            foreach (var g in PausePanel.Giantesses())
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                var s = Footwear.Apply(SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(g), body.footL, body.footW), g);
                double r = Math.Max(50, s.Height), mix = Math.Max(1000, s.Height);
                buildup.TryGetValue(g, out double t);
                double dryW = HerBody(g, body.name, s, t, dt);   // only her dry heat loss warms the air
                // Her own plume flushes the region too: the inflow at her radius adds to the light wind.
                double flush = BuildupWind + 0.15 * Math.Pow(9.81 * dryW / 3.5e5 / r, 1.0 / 3);
                double c = AirHeatPerM3 * Math.PI * r * r * mix, tau = r / flush;
                t += (dryW / c - t / tau) * Math.Min(dt, tau);
                buildup[g] = t;
                spots.Add((body.name, g.transform.position, r, t));
                double d = Vector3.Distance(me.transform.position, g.transform.position) * mpu;
                buildupAtYou += t / (1 + (d / r) * (d / r));
                // Her sweat rises as vapour in her plume, condenses at the cloud base and rains back down
                // over ~her height around her (at least 1 km): mm/h = kg/s · 3600 / area.
                // Besides sweat she always gives off water: her breath (~70% of the breathing loss is vapour) and
                // the skin's insensible loss (~7% of her heat). In freezing air all of it freezes out of her plume
                // right away (like visible breath) and falls as snow around her, no cloud needed.
                bool freezing = Climate.TempAt(s.Height / 2) + t < 0;
                if ((s.Height >= s.CloudHeight || freezing) && HerState.TryGetValue(body.name, out var hst))
                {
                    double rainR = Math.Max(1000, s.Height), heat = HerHeatW(s);
                    double vapourW = hst.sweat * s.MaxEvapW + 0.7 * s.RespiratoryW(heat) + 0.07 * heat;
                    if (d < rainR && Plugin.HerSweat.Value) mmAtYou += vapourW / SizeStats.LatentHeat * 3600 / (Math.PI * rainR * rainR);
                }
                // Her rising heat is a plume: air streams in towards her from all sides, like around a big fire.
                // Buoyancy flux B = g·P/(ρ·cp·T); inflow ≈ 0.15·(B/r)^(1/3), weaker far beyond her height.
                double b = 9.81 * dryW / 3.5e5, rr = Math.Max(d, 0.3 * s.Height);
                double u = 0.15 * Math.Pow(b / rr, 1.0 / 3) * Math.Pow(Math.Min(1, 3 * s.Height / Math.Max(d, 1)), 2.0 / 3);
                // Add as vectors (towards each of them): between two giantesses the inflows cancel, beside both they add.
                Vector3 dir = g.transform.position - me.transform.position;
                dir.y = 0;
                if (dir.sqrMagnitude > 1e-6f) drawVec += dir.normalized * (float)u;
            }
            drawAtYou = drawVec.magnitude;
            drawWind = drawVec;
            printAtYou = PrintHeat(me.transform.position, mpu);
            // Standing in a glowing print behind your shield: the heat slowly wears the shield down
            // (from 60 °C up, 1%/s, up to 5%/s on molten ground; real seconds, not the sped-up body time).
            if (Plugin.HeatDanger.Value && printAtYou > 60 && me.isShielding && me.shield != null && !me.killed)
            {
                float rate = Mathf.Clamp((float)(printAtYou - 60) / 400f, 0.01f, 0.05f);
                me.DamageShield(rate * me.shield.maxCharge.GetModifiedValue * (float)(dt / Plugin.BodyTimeScale.Value), DamageTags.IgnoreDamageCall | DamageTags.IgnoreDifficulty | DamageTags.NonLethal | DamageTags.IgnoreShieldAnimation);
            }
            lastMpu = mpu;
            WarmSpots.Clear();
            foreach (var a in spots) WarmSpots.Add((a.pos, (float)(a.r / System.Math.Max(1e-6, mpu)), (float)a.t));
            // The warmed air at each giantess herself (her own heat plus her neighbours').
            AtHer.Clear();
            foreach (var a in spots)
            {
                double sum = 0;
                foreach (var b in spots)
                {
                    double dd = Vector3.Distance(a.pos, b.pos) * mpu;
                    sum += b.t / (1 + (dd / b.r) * (dd / b.r));
                }
                AtHer[a.name] = sum;
            }
            foreach (var gone in buildup.Keys.Where(k => k == null).ToList()) buildup.Remove(gone);
        }

        private static string Update(double dt)
        {
            // Survival just switched on: start with a normal body, not with what piled up unseen.
            bool survival = Plugin.ColdGameplay.Value, heatDanger = Plugin.HeatDanger.Value;
            if (survival && !survivalWas || heatDanger && !heatDangerWas) { Cure(); graceUntil = Time.unscaledTime + 15f; }
            survivalWas = survival; heatDangerWas = heatDanger;
            double core0 = core, frost0 = frost;
            var u = Plugin.Units.Value;
            var (d, s, alt, mouthDist, nearG, mpu, facing) = Nearest();
            // Air around you: map + time of day + environment, cooled by the atmosphere's layers at your height
            // (not inside her sock or stomach – there her body sets the temperature).
            var climate = Climate.Current();
            bool inside = climate.where.StartsWith("inside");
            bool roof = !inside && PlayerDriver.LocalPlayer != null && PlayerDriver.LocalPlayer.underRoof;   // in a house
            double air = inside ? climate.tempC : climate.tempC + (SizeStats.AirTemperatureC(alt) - SizeStats.AirTemperatureC(0));
            AirC = air;
            double ambientHumidity = climate.humidity;
            // The warm ground heats the air you breathe only partly (it radiates and warms a thin layer).
            if (!inside) { Buildup(dt, mpu); double printAir = 0.15 * printAtYou * Math.Exp(-Math.Max(0, alt) / 20);
                printAirSmooth += (printAir - printAirSmooth) * Math.Min(1, dt / 15);   // the air over a hot print warms in ~15 s
                air += buildupAtYou + printAirSmooth; }
            Precip.MmPerHour = inside ? 0 : mmAtYou;
            Precip.Snow = air < 0.5;

            // Warmth and touch from her nearest body parts (foot, shin, hand …), not from her body as a whole.
            double radiant = 0;
            string warmPart = null;
            if (nearG != null)
            {
                Vector3 you = Ui.Eye() ?? PlayerDriver.LocalPlayer.transform.position;
                var (rad, surface, part) = Wind.Warmth(nearG, you, mpu, s.Height);
                if (part != null) { radiant = rad; d = surface; warmPart = part; }
                else radiant = s.RadiantWm2(d);
                // A feverish skin glows more: scale by her skin temperature now (34 °C at rest).
                double normal = s.RadiantWm2(0);
                if (normal > 0) radiant *= s.RadiantWm2(0, HerSkinC(nearG)) / normal;

                // Every other giantess adds her own warmth (e.g. the Twins on both sides of you).
                int warmers = radiant >= SizeStats.FeltRadiantWm2 ? 1 : 0;
                foreach (var other in PausePanel.Giantesses())
                {
                    if (other == nearG || other.headTransform == null) continue;
                    float units = other.headTransform.position.y - other.transform.position.y;
                    if (units <= 0.01f) continue;
                    float h = Plugin.HeightOf(other);
                    var (r2, _, p2) = Wind.Warmth(other, you, Math.Max(1e-6, Plugin.MetresPerUnit()), h);
                    if (p2 == null) continue;
                    radiant += r2;
                    if (r2 >= SizeStats.FeltRadiantWm2) warmers++;
                }
                double full = 0.97 * SizeStats.Sigma * (Math.Pow(SizeStats.SkinK, 4) - Math.Pow(SizeStats.AmbientK, 4));
                radiant = Math.Min(radiant, full);   // at most: warm skin all around you
                if (warmers > 1) warmPart = "both of them";
            }
            // Shoe level: the giant sole above covers most of the sky – a 29 °C ceiling instead of the cold sky.
            double soleRadiant = !inside && EnvInfo.Current() == EnvInfo.Kind.Shoe ? EnvInfo.SoleRadiantWm2 : 0;
            radiant += soleRadiant;
            if (roof) { air = Math.Max(air, Math.Min(18, air + 15)); radiant *= 0.2; }   // walls and roof keep the worst out
            bool touching = s != null && d < 0.5;   // her skin within half a metre: in her hand, on her foot, hugged
            double hearth = Hearth.Radiant(PlayerDriver.LocalPlayer.transform.position);   // anvil forge, cauldron fire
            radiant += hearth;
            double feel = touching ? Math.Max(air, SizeStats.NormalSkinC) : air + radiant / ExchangeW_m2K;
            // Standing on a warm print: your soles take its warmth too (through the shoe, about a fifth of it).
            double groundFeel = !inside && printAtYou >= 0.5 ? Math.Min(15, 0.2 * printAtYou) : 0;
            feel += groundFeel;

            // Interactions: the game only moves the camera, so the contact comes from what she is doing.
            var act = Interaction(nearG);
            Busy = act.name != null || touching;   // held, hugged, in her lap …: no fun facts now
            if (act.name != null)
            {
                touching = act.enclosed || touching;
                double skin = Math.Max(act.skinC, Math.Min(air, 37));  // in hot air her skin warms up too (max ~37 °C)
                feel = air + (skin - air) * act.cover;                   // how much of you her skin covers
                warmPart = act.name;
            }

            // Her breath: a warm (34 °C), fully humid jet. It mixes with the air like a round jet:
            // the share of her breath left at your distance ≈ 6 × mouth opening / distance.
            double mix = 0, gustC = 0, every = 0, humidity = ambientHumidity;
            HumidityPct = ambientHumidity;
            if (s != null && !double.IsInfinity(mouthDist))
            {
                double opening = 0.012 * s.Height;
                // A breath is a short puff, not a steady jet: it thins out with the square of the distance
                // (normal size: strong at 30 cm, faint at arm's length, gone a body length away).
                double reach = 6 * opening / Math.Max(mouthDist, 0.01);
                mix = Math.Min(1, reach * reach) * facing; // only inside the cone of her breath
                if (act.breath) mix = Math.Max(mix, 0.6);                           // hugged: she breathes right on you
                if (!Plugin.HerBreath.Value) mix = 0;
                if (mix > 0.05)
                {
                    gustC = air + (Math.Max(SizeStats.BreathC, Math.Min(air, 37)) - air) * mix;   // exhale: 34 °C, up to 37 in hot air
                    feel = Math.Max(feel, feel + (gustC - feel) * ExhaleShare); // averaged over the breathing cycle
                    every = 60 / s.BreathRateReal;
                    humidity = Math.Max(humidity, ambientHumidity + (100 - ambientHumidity) * mix);
                }
            }

            // Wind on you: her moving body (measured from the animation) and her breath.
            double motionWind = 0, breathWind = 0;
            string windFrom = null;
            if (nearG != null)
            {
                windG = nearG; windMpu = mpu;
                // The game plays her animations at human speed; a real body her size moves √k slower (like a
                // longer pendulum), so the air it stirs is that much gentler.
                windSlow = Math.Max(1, s.SlowMotion);
                var (mw, part) = Wind.Peak;
                // Held, hugged or in her lap you move with her: her body's motion is no wind to you.
                motionWind = act.name != null ? 0 : mw;
                windFrom = act.name != null ? null : part;
                if (mix > 0.05) breathWind = Wind.FromBreath(s, mouthDist) * facing;
            }
            // Optional base breeze: slowly gusting, stronger higher up (none inside her sock or stomach).
            double breeze = inside ? 0 : Plugin.BaseWind.Value * (climate.where.Contains("rain") ? 2 : 1)
                * (0.7 + 0.6 * Mathf.PerlinNoise(Time.time * 0.05f, 0.3f))
                * Math.Min(20, Math.Pow(Math.Max(alt, 2) / 2, 0.14));
            double draw = inside ? 0 : drawAtYou;
            double windNow = roof ? 0.2 * breeze : Math.Sqrt(breeze * breeze + motionWind * motionWind + breathWind * breathWind + draw * draw);
            windSmooth += (windNow - windSmooth) * Math.Min(1, dt / Plugin.BodyTimeScale.Value / 3); // ~3 s real-time average
            double wind = windSmooth;
            if (breathWind > motionWind) windFrom = "breath";
            if (Math.Max(motionWind, breathWind) < Math.Max(0.05, breeze)) windFrom = null;   // still air or just the breeze
            if (draw > Math.Max(Math.Max(motionWind, breathWind), Math.Max(0.3, breeze))) windFrom = "heat draws the air in";
            double exchange = ExchangeW_m2K + 3 * Math.Min(wind, 15);   // wind strips heat from (or brings it to) your skin

            // Your heat balance. Humid air (her breath, a hug) makes your sweat evaporate poorly.
            // Your skin does not jump to a new temperature: the felt value follows in ~20 s.
            feltSmooth = double.IsNaN(feltSmooth) ? feel : feltSmooth + (feel - feltSmooth) * Math.Min(1, dt / Plugin.BodyTimeScale.Value / FeelSeconds); // ~30 s real-time average
            feel = feltSmooth;
            if (Mushroom.Active) feel = Math.Max(feel, 22);   // the mushroom: warm inside, whatever the air
            LevelReport.Feel(feel, core);

            // Shrunk: you make less heat (k^2.25) but lose it over relatively more skin (k²), and your
            // small body warms and chills much faster (heat capacity k³) – like a mouse.
            double sc = Plugin.PlayerScale(), sc2 = sc * sc;
            var pv = PlayerDriver.LocalPlayer?.controller?.m_Velocity ?? Vector3.zero;
            double run = new Vector2(pv.x, pv.z).magnitude / Math.Max(0.05, sc);   // as if normal size
            // Exertion follows the stamina bar: walking adds a little, an empty bar means you worked hard (x6, MET).
            double staminaLeft = 1;
            try { var sp = PlayerDriver.LocalPlayer.sprint; staminaLeft = sp.charge / Math.Max(0.01f, sp.maxCharge.GetModifiedValue); } catch { }
            double target = 1 + (run > 0.3 ? 0.8 : 0) + 5 * Math.Max(0, Math.Min(1, (0.4 - staminaLeft) / 0.4));
            activity += (target - activity) * Math.Min(1, dt / 20);
            double bodyHeat = BodyHeatW * activity * Math.Pow(sc, 2.25), skinArea = SkinAreaM2 * sc2;
            double sweatCap = sc2 * (touching ? SweatEnclosedW : SweatMaxW) * (1 - 0.8 * Math.Max(0, humidity - Climate.DefaultHumidity) / (100 - Climate.DefaultHumidity));
            double dry = exchange * skinArea * (34 - feel);       // negative when the air is warmer than your skin
            if (dry > bodyHeat) dry = bodyHeat + (dry - bodyHeat) * ClothingFactor; // clothes hold heat in the cold
            double needSweat = Math.Max(0, bodyHeat - dry);
            // Sweating builds up over ~2 min and fades over ~5 min (you stay damp for a while).
            double demand = sweatCap > 0 ? Math.Min(1, needSweat / sweatCap) : 1;
            double tau = demand > sweatLevel ? SweatOnsetSeconds : SweatFadeSeconds;
            sweatLevel += (demand - sweatLevel) * Math.Min(1, dt / tau);
            double net = bodyHeat - dry - sweatLevel * sweatCap;     // > 0: you heat up
            double recover = RecoverSeconds / (1 + Math.Max(0, feel - 18) / 4);   // by a fire (warm felt air) you warm up faster: 30 °C felt ~4x
            double change = net * dt / (PlayerMassKg * sc2 * sc * HeatCapacity);
            if (net > 0)
            {
                // Gaining heat: back up to 37 °C quickly when chilled, then heat up from there.
                core = core < 37 ? Math.Min(37, core + Math.Max(change, (37 - core) * Math.Min(1, dt / recover))) : Math.Min(44, core + change);
            }
            else if (core > 37)
            {
                core += Math.Max(37.0 - core, change);
                core += (37.0 - core) * Math.Min(1, dt / recover);
            }
            else if (net < -ChillLossW * sc2)
            {
                core = Math.Max(25, core + change);   // clearly losing more heat than you make (cold, wind): you chill
            }
            else if (core < 37)
            {
                core += (37.0 - core) * Math.Min(1, dt / recover); // mild air: you warm back up
            }

            // A few seconds at a fatal core temperature and you pass out.
            fatalTime = core >= 43.5 ? fatalTime + dt : 0;
            Shiver.Amount = core >= 36 ? 0 : Math.Min(1, (36 - core) / 4);   // shivering from 36 °C, strongest at 32 °C
            if (fatalTime >= 5 && blackStart < 0 && Plugin.HeatGameplay.Value && Plugin.HeatDanger.Value) { blackStart = Time.time; fatalTime = 0; }

            // Frostbite builds up while it feels below -25 °C (faster the colder) and heals once you are out of it.
            // ~10 min (body time) at -40 °C felt, ~6 min at -50 °C
            frost = feel < -25 ? frost + (-25 - feel) / 50 * dt : Math.Max(0, frost - (feel > -10 ? 2.0 : 0.5) * dt);
            if (!survival)
            {
                frost = 0;   // cold is only a feeling then: no frostbite, no hypothermia alarms
                if (!Plugin.ColdShiver.Value) core = Math.Max(core, 35);
            }
            // a short grace after the level starts and after coming back to life: you arrive warm
            if (Time.unscaledTime < graceUntil) { frost = Math.Min(frost, frost0); core = Math.Max(core, core0); Shiver.Amount = core >= 36 ? 0 : Shiver.Amount; }
            ColdEffects.Apply(Math.Max(Shiver.Amount, frost / FrostLimit), feel, frost / FrostLimit);
            if (Plugin.ColdGameplay.Value && (frost >= FrostLimit || core <= 28))
            {
                ColdEffects.Kill();
                Cure();   // you come back warm
            }

            string feelColor = feel < 10 ? PausePanel.Dim : feel < 26 ? PausePanel.Good : feel < 32 ? PausePanel.Warn : PausePanel.Bad;
            string coreColor = core < 33 ? PausePanel.Bad : core < 35.5 ? PausePanel.Warn : core < 37.6 ? PausePanel.Good : core < 39 ? PausePanel.Warn : PausePanel.Bad;

            string state =
                core < 33 ? $"<color={PausePanel.Bad}>SEVERE HYPOTHERMIA! Get warm now</color>" :
                core < 35 ? $"<color={PausePanel.Warn}>Hypothermia – find warmth</color>" :
                core >= 43.5 ? $"<color={PausePanel.Bad}>FATAL – in reality you'd be dead</color>" :
                core >= 42 ? $"<color={PausePanel.Bad}>COLLAPSE – you'd pass out</color>" :
                core >= 40 ? $"<color={PausePanel.Bad}>HEATSTROKE! Get away, cool down</color>" :
                core >= 39 ? $"<color={PausePanel.Bad}>You are overheating – dizzy and weak</color>" :
                core >= 38 ? $"<color={PausePanel.Warn}>You are panting to vent the heat</color>" :
                sweatLevel > 0.7 && demand >= sweatLevel - 0.05 ? $"<color={PausePanel.Warn}>You are sweating heavily</color>" :
                sweatLevel > 0.25 && demand >= sweatLevel - 0.05 ? $"<color={PausePanel.Warn}>You are sweating</color>" :
                demand > 0.1 && demand > sweatLevel ? $"<color={PausePanel.Warn}>You are getting warm</color>" :
                sweatLevel > 0.1 && feel >= 14 ? $"<color={PausePanel.Good}>You are cooling down – still damp</color>" :
                feel < -25 ? $"<color={PausePanel.Bad}>Deadly cold{(survival ? $" – frostbite {Math.Min(99, frost / FrostLimit * 100):F0}%" : "")}</color>" :
                feel < -10 ? $"<color={PausePanel.Warn}>Bitter cold</color>" :
                feel < 0 ? $"<color={PausePanel.Dim}>Freezing</color>" :
                feel < 5 ? $"<color={PausePanel.Dim}>You are shivering</color>" :
                feel < 14 ? $"<color={PausePanel.Dim}>You feel cold</color>" :
                feel < 19 ? $"<color={PausePanel.Dim}>You feel cool</color>" :
                feel < 26 ? $"<color={PausePanel.Good}>You feel comfortable</color>" :
                $"<color={PausePanel.Warn}>You feel warm</color>";

            // When to show the panel: the state changed, she is warming / breathing / blowing on you, or it is dangerous.
            string stateKey = System.Text.RegularExpressions.Regex.Replace(state, "<[^>]+>", "");
            if (stateKey != lastState) { lastState = stateKey; stateChangedAt = Time.unscaledTime; }
            herEffect = act.name != null || touching || radiant >= SizeStats.FeltRadiantWm2 || mix > 0.05 || (windFrom != null && wind >= 0.5);
            danger = survival && (core < 35 || feel < -10) || heatDanger && core >= 39;

            string source = act.name != null || touching ? " <color={0}>– GTS warmth</color>" :
                soleRadiant > 0 && radiant - soleRadiant < SizeStats.FeltRadiantWm2 ? $" <color={{0}}>– her sole +{Fmt.Num(radiant / ExchangeW_m2K)} °</color>" : radiant >= SizeStats.FeltRadiantWm2 ? $" <color={{0}}>– GTS +{Fmt.Num(radiant / ExchangeW_m2K)} °</color>" : "";
            if (hearth / ExchangeW_m2K >= 0.5)
            {
                // The forge or the cauldron fire, not her: name it, and keep it out of the GTS warmth.
                double gts = (radiant - hearth) / ExchangeW_m2K;
                source = (act.name != null || touching ? source : gts >= 0.5 ? $" <color={{0}}>– GTS +{Fmt.Num(gts)} °</color>" : "")
                         + $" <color={{0}}>– fire +{Fmt.Num(hearth / ExchangeW_m2K)} °</color>";
            }
            if (groundFeel >= 0.3) source += $" <color={{0}}>– ground +{Fmt.Num(groundFeel)} °</color>";
            if (Mushroom.Active) source += " <color={0}>– mushroom</color>";
            source = string.Format(source, PausePanel.Dim);

            string breath = mix > 0.05
                ? $"<color={PausePanel.Dim}>HER BREATH</color> <color={(gustC >= 30 ? PausePanel.Warn : PausePanel.Good)}>{Fmt.Temp(gustC, u)}</color>" +
                  $" <color={PausePanel.Dim}>{Fmt.Num(humidity)}% humid, every {Fmt.Num(every)} s</color>\n"
                : "";
            string windLine = wind >= 0.5
                ? $"<color={PausePanel.Dim}>WIND</color> <color={(wind < 10 ? PausePanel.Good : wind < 33 ? PausePanel.Warn : PausePanel.Bad)}>{Fmt.Wind(wind)}</color>" +
                  $" <color={PausePanel.Dim}>{(windFrom != null ? " – her " + windFrom : "")}</color>\n"
                : "";
            string height = alt >= 10 ?$"<color={PausePanel.Dim}>YOU ARE</color> {Fmt.Length(alt, u)} up" +
                (SizeStats.OxygenLevel(alt) > 0 ? $"  <color={PausePanel.Dim}>O2</color> {OxygenFor(alt)}" : "") + "\n" : "";
            string airLine = $"<color={PausePanel.Dim}>AIR</color> {Fmt.Temp(air, u)} <color={PausePanel.Dim}>{Fmt.Num(ambientHumidity)}% · {climate.where}</color>\n" +
                (buildupAtYou >= 0.1 ? $"<color={PausePanel.Dim}>{Her} HEAT</color> <color={(buildupAtYou < 3 ? PausePanel.Good : buildupAtYou < 10 ? PausePanel.Warn : PausePanel.Bad)}>+{Fmt.Num(buildupAtYou)} °</color> <color={PausePanel.Dim}>builds up in the air</color>\n" : "") +
                (Precip.MmPerHour >= 0.02 ? $"<color={PausePanel.Dim}>{(Precip.Snow ? Her + " SNOW" : Her + " RAIN")}</color> {Fmt.Num(Precip.MmPerHour)} mm/h <color={PausePanel.Dim}>" +
                    (Precip.MmPerHour < 0.5 ? (Precip.Snow ? "light flurries" : "drizzle") : Precip.MmPerHour < 4 ? (Precip.Snow ? "snowfall" : "rain") : (Precip.Snow ? "heavy snow" : "downpour")) +
                    "</color>\n" : "") +
                (printAtYou >= 0.5 ? $"<color={PausePanel.Dim}>FOOTPRINT</color> <color={(printAtYou < 10 ? PausePanel.Warn : PausePanel.Bad)}>+{Fmt.Num(printAtYou)} °</color> <color={PausePanel.Dim}>{(printAtYou < 15 ? "warm crushed ground" : printAtYou < 40 ? "hot crushed rock" : "steaming crushed rock")}</color>\n" : "");
            if (climate.where.Contains("stomach"))
                airLine += $"<color={PausePanel.Dim}>O2</color> <color={PausePanel.Bad}>very low – stomach gas, you get short of breath</color>\n";
            if (sc < 0.95 || sc > 1.05)
                airLine += $"<color={PausePanel.Dim}>YOU</color> {Fmt.Length(Plugin.YouHeight, u)} <color={PausePanel.Dim}>(×{Fmt.Num(sc)}){(sc < 0.95 ? " – you chill and warm faster" : "")}</color>\n";
            return airLine + height + breath + windLine + $"<color={PausePanel.Dim}>FEELS LIKE</color> <color={feelColor}>{Fmt.Temp(feel, u)}</color>{source}\n" +
                   $"<color={PausePanel.Dim}>BODY</color> <color={coreColor}>{Fmt.Temp1(core, u)}</color>  {state}";
        }
    }
}
