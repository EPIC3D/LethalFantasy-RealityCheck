using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using Math = System.Math;

namespace RealityCheck
{
    /// <summary>Small gameplay panel in the top-right corner: key numbers + a rotating fun fact.</summary>
    internal static class HudPanel
    {
        private static GameUI owner;
        private static GameObject root, band;
        private static TextMeshProUGUI text, tickerText;
        private static CanvasGroup popupGroup;
        private static float popupStart;
        private static float nextCheck, nextTicker;
        private static int tipIndex;
        private static string shown, nearest;

        private const string Dim = PausePanel.Dim, Head = PausePanel.Head, Bad = PausePanel.Bad;

        /// <summary>Cached texts per character; rebuilt only when her height changed and has settled (growth spurt over).</summary>
        private static bool shownSeveral;

        /// <summary>
        /// Crater from a fall: part of her mass hitting at speed v. Blast-crater size from the energy,
        /// at least the size of the print (width) the body part leaves.
        /// </summary>
        internal static double FallCrater(SizeStats s, double massShare, double v, double width)
        {
            double kgTnt = 0.5 * massShare * s.Mass * v * v / 4.184e6;
            return Math.Max(width, 1.2 * Math.Pow(kgTnt, 1.0 / 3));
        }

        // --- Achievement: a one-time banner in the top-right corner (staring ranks, achievements) ---------------
        private const float AchShow = 6.5f, AchPop = 0.35f, AchFade = 1f;
        private static GameObject achRoot;
        private static TextMeshProUGUI achText;
        private static CanvasGroup achGroup;
        private static UnityEngine.UI.Image achBg;
        private static readonly Queue<(string text, SoundType sound)> achPending = new Queue<(string, SoundType)>();   // one after the other
        private static float achStart = -1;

        private static SoundType achSound;

        /// <summary>The blue banner, top right. rank = a staring rank (a smaller sound), otherwise an achievement.</summary>
        internal static void ShowAchievement(string title, string line, bool rank = false)
        {
            achPending.Enqueue(($"<size=70%><color={PausePanel.Head}>{(rank ? "NEW RANK" : "ACHIEVEMENT")}</color></size>\n<b>{title}</b>\n<size=75%>{line}</size>",
                rank ? SoundType.GameplayEnchantmentCollect : SoundType.EnchantmentBuffSuccess));
        }

        private static void Achievement(GameUI ui, bool allowed)
        {
            if (achRoot == null)
            {
                var font = ui.GetComponentInChildren<TextMeshProUGUI>(true);
                (achRoot, achText) = Ui.CreatePanel(ui.canvas, font, new Vector2(0.3f, 0.55f), new Vector2(0.7f, 0.72f),
                    "RealityCheck_Achievement", 24, background: false);   // no frame: like the corner panels
                achText.alignment = TextAlignmentOptions.Center;
                achText.enableAutoSizing = false;
                achText.fontSize = 24;
                achBg = achRoot.GetComponent<UnityEngine.UI.Image>();
                achGroup = achRoot.AddComponent<CanvasGroup>();
                achGroup.blocksRaycasts = false;
                achRoot.SetActive(false);
            }
            float now = Time.unscaledTime;
            if (achStart < 0)
            {
                if (achPending.Count == 0 || !allowed) return;
                string next;
                (next, achSound) = achPending.Dequeue();
                achText.text = next;
                var rt = (RectTransform)achRoot.transform;
                Vector2 size = achText.GetPreferredValues(achText.text, 560, 0);
                rt.anchorMin = rt.anchorMax = new Vector2(0.992f, 0.975f);   // top-right corner
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(Mathf.Min(size.x, 560) + 32, size.y + 24);
                achStart = now;
                achRoot.SetActive(true);
                try
                {
                    // An achievement: the statue trap's explosion; a rank: a small UI sound.
                    if (achSound == SoundType.EnchantmentBuffSuccess) AchSound.Play();   // the statue trap's bang, like a firework
                    else if (GameUI.Instance != null) GameUI.Instance.PlayUISound(achSound, 0.6f);
                }
                catch { }
            }
            float t = now - achStart;
            // Pop in (overshoot), hold, fade out.
            float scale = t < AchPop ? Mathf.Lerp(0.5f, 1f, t / AchPop) + 0.12f * Mathf.Sin(Mathf.PI * t / AchPop) : 1f;
            achRoot.transform.localScale = Vector3.one * scale;
            float a = Mathf.Clamp01(Mathf.Min(t / 0.15f, (AchShow - t) / AchFade));
            achGroup.alpha = a;
            achText.alpha = a;                                              // fade the text itself too
            if (achBg != null) achBg.color = new Color(0f, 0.035f, 0.07f, 0.75f * a);   // the main menu navy, a little see-through
            if (t >= AchShow || !allowed) { achRoot.SetActive(false); achStart = -1; }
        }

        /// <summary>Show a message in the popup next (like a milestone), e.g. a reply to her dialogue.</summary>
        internal static void Announce(string message)
        {
            if (!Plugin.HudInfo.Value) return;   // replies are off: leave the fun fact on screen alone
            reply = message;   // kept apart: a new level's reset must not swallow a reply to her level-start line
            if (band != null && band.activeSelf) band.SetActive(false);   // replaces a fun fact on screen right away
        }

        /// <summary>Her name in her dialogue-box colour.</summary>
        internal static string Colored(string name) => $"<color={NameColor(name)}>{ShortName(name)}</color>";

        // --- Looking at her --------------------------------------------------------------------
        private const float LookLinger = 2f, FadeOutSeconds = 0.67f;
        private static float lookAlpha;
        private static CanvasGroup lookGroup;
        private static string lastLooked, seenCache;
        private static float nextLookTest;
        private static float lookUntil;
        private static readonly Dictionary<Giantess, Renderer[]> bodies = new Dictionary<Giantess, Renderer[]>();

        /// <summary>The giantess under the centre of the screen (her body's bounding boxes), or null.</summary>
        private static string LookedAt()
        {
            var cam = Camera.main;
            if (cam == null) return null;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            string best = null;
            float bestD = float.MaxValue;
            foreach (var g in PausePanel.Giantesses())
            {
                if (!bodies.TryGetValue(g, out var rs) || rs.Length == 0 || rs[0] == null)
                {
                    foreach (var dead in bodies.Keys.Where(k => k == null).ToList()) bodies.Remove(dead);
                    rs = g.GetComponentsInChildren<SkinnedMeshRenderer>(false);
                    bodies[g] = rs;
                }
                foreach (var r in rs)
                {
                    if (r == null || !r.enabled) continue;
                    if (r.bounds.IntersectRay(ray, out float d) && d < bestD)
                    {
                        bestD = d;
                        best = Plugin.BodyOf(Plugin.CharacterOf(g)).name;
                    }
                }
            }
            return best;
        }

        // --- Pop of changed examples -------------------------------------------------------------
        private const float PulseSeconds = 0.45f, PulseScale = 0.3f;
        private static string pulsePick;
        private static float pulseStart = -1;
        private static readonly List<(int line, int skip)> pulseLines = new List<(int, int)>();
        private static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<[^>]+>");

        /// <summary>Remember which lines changed; on each, the part after the label pops.</summary>
        private static void StartPulse(string before, string after)
        {
            var a = (before ?? "").Split('\n');
            var b = (after ?? "").Split('\n');
            pulseLines.Clear();
            for (int i = 0; i < b.Length; i++)
            {
                if (i < a.Length && a[i] == b[i]) continue;
                // Skip the label: "<color=…>Weight</color> Eiffel Tower" → 7 visible characters.
                int end = b[i].IndexOf("</color>");
                int skip = end > 0 ? Tags.Replace(b[i].Substring(0, end), "").Length + 1 : 0;
                pulseLines.Add((i, skip));
            }
            pulseStart = pulseLines.Count > 0 ? Time.unscaledTime : -1;
        }

        private static void Pulse()
        {
            if (pulseStart < 0) return;
            float t = (Time.unscaledTime - pulseStart) / PulseSeconds;
            text.ForceMeshUpdate();
            if (t >= 1) { pulseStart = -1; return; }   // back to the normal mesh
            float scale = 1 + PulseScale * Mathf.Sin(Mathf.PI * t);
            var info = text.textInfo;
            foreach (var (line, skip) in pulseLines)
            {
                if (line >= info.lineCount) continue;
                var li = info.lineInfo[line];
                int first = li.firstCharacterIndex + skip, last = li.lastCharacterIndex;
                if (first > last) continue;
                // Grow around the middle of the example.
                Vector3 lo = info.characterInfo[first].bottomLeft, hi = info.characterInfo[last].topRight;
                Vector3 c = (lo + hi) / 2;
                for (int i = first; i <= last; i++)
                {
                    var ch = info.characterInfo[i];
                    if (!ch.isVisible) continue;
                    var verts = info.meshInfo[ch.materialReferenceIndex].vertices;
                    for (int v = 0; v < 4; v++)
                        verts[ch.vertexIndex + v] = c + (verts[ch.vertexIndex + v] - c) * scale;
                }
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        // --- Growth milestones: "SOLANA is now taller than the Eiffel Tower!" ----------------------
        private static readonly Dictionary<string, double> tallest = new Dictionary<string, double>();
        private static int milestoneScene = -1;
        private static SizeShown milestoneSizes;
        private static string milestone;   // waiting to be shown (only the newest counts)
        private static string reply;       // a fact answering her line: always shown, first

        private static void CheckMilestone(string name, double baseH, double baseKg, double h)
        {
            int scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            // a new level, or the "Heights" setting changed: her number jumps without her growing
            if (scene != milestoneScene || milestoneSizes != Plugin.SizeDisplay.Value) { milestoneScene = scene; milestoneSizes = Plugin.SizeDisplay.Value; tallest.Clear(); spurtFrom.Clear(); milestone = null; }
            if (!tallest.TryGetValue(name, out double last)) { tallest[name] = h; return; }   // first sight: no popup
            // One milestone per growth spurt: remember where it began, judge it once she has stopped growing.
            if (h > last * 1.001) { if (!spurtFrom.ContainsKey(name)) spurtFrom[name] = last; tallest[name] = h; return; }
            if (!spurtFrom.TryGetValue(name, out double before)) return;
            spurtFrom.Remove(name);
            h = System.Math.Max(h, last);
            if (h < before * 1.02) return;   // a twitch, not a spurt

            // The biggest height example passed in this spurt ("… height", layers: "reaches").
            string passed = null;
            bool reach = false;
            foreach (var (m, en) in Fmt.HeightLadder)
                if (m >= 5 && m > before && m <= h) { passed = en; reach = en.Contains("height") || en.Contains("layer") || en.Contains("top") || en.Contains("peak") || en.Contains("space") || en.Contains("skydive"); }
            double kgBefore = baseKg * System.Math.Pow(before / baseH, 3), kg = baseKg * System.Math.Pow(h / baseH, 3);
            string heavier = null;
            foreach (var (m, en) in Fmt.MassLadder)
                if (m >= 1000 && m > kgBefore && m <= kg) heavier = en;

            string who = $"<color={NameColor(name)}>{ShortName(name)}</color>";
            // Her ice cubes (15 g at natural size) reach the iceberg that sank the Titanic (~1.5 million t).
            double titanic = 1.5e9, cube = 0.015 / baseKg;   // ice cube mass per kg of her
            if (kgBefore * cube < titanic && kg * cube >= titanic)
            {
                milestone = $"{who} needs a cold drink – with ice cubes as big as the iceberg that sank the Titanic!";
                return;
            }
            if (passed != null) milestone = reach ? $"{who}'s head now reaches {Fmt.WithArticle(passed)}!" : $"{who} is now taller than {Fmt.WithArticle(passed)}!";
            else if (heavier != null) milestone = $"{who} now outweighs {Fmt.WithArticle(heavier)}!";
            else milestone = $"{who} grew – now as tall as {Fmt.LikeHeight(h)}!";
        }

        private static readonly Dictionary<string, double> spurtFrom = new Dictionary<string, double>();

        private static string ShortName(string name) => name.ToUpperInvariant();

        /// <summary>The colour of her dialogue box: Akipo pink, Red red, Blue blue.</summary>
        private static string NameColor(string name) =>
            name == "Solana" ? "#FF4A4A" : name == "Selena" ? "#4A9BFF" : "#FF6EC7";

        private sealed class Entry
        {
            public float BuiltHeight, LastSeen;
            public double BuiltWarm, BuiltCore = 37, BuiltHeadC;
            public string BuiltShoe;
            public string Panel, PanelNoName;
            public List<string> Tips;
        }

        private static readonly Dictionary<string, Entry> cache = new Dictionary<string, Entry>();
        private static readonly List<string> order = new List<string>();

        /// <summary>Settings changed (units, bodies ...): rebuild everything on the next check.</summary>
        public static void Invalidate()
        {
            cache.Clear();
            shown = null;
            nextCheck = 0;
        }

        public static void Tick(GameUI ui)
        {
            if (owner != ui || root == null || band == null)
            {
                owner = ui;
                var font = ui.GetComponentInChildren<TextMeshProUGUI>(true);
                (root, text) = Ui.CreatePanel(ui.canvas, font,
                    new Vector2(0.70f, 0.02f), new Vector2(0.992f, 0.30f), "RealityCheck_HudPanel", 17, background: false);
                root.transform.SetAsFirstSibling();   // behind the game's own HUD and dialogue box
                text.alignment = TextAlignmentOptions.BottomRight;
                text.enableAutoSizing = false; // fixed size, no shrinking
                text.fontSize = 30;
                text.enableWordWrapping = false;
                (band, tickerText) = Ui.CreatePanel(ui.canvas, font,
                    new Vector2(0.74f, 0.80f), new Vector2(0.99f, 0.97f), "RealityCheck_TipPopup", 22);
                tickerText.fontSizeMin = 14;
                tickerText.alignment = TextAlignmentOptions.MidlineLeft;
                popupGroup = band.AddComponent<CanvasGroup>();
                popupGroup.blocksRaycasts = false;
                var popupBg = band.GetComponent<UnityEngine.UI.Image>();
                if (popupBg != null) popupBg.color = new Color(0f, 0f, 0f, 0.5f); // like the bottom panels
                var frame = band.GetComponent<UnityEngine.UI.Outline>();
                if (frame != null) Object.Destroy(frame);   // the outline effect copied the box in grey
                Ui.Readable(tickerText);
                nextTicker = Time.unscaledTime + 15f;
                Invalidate();
                Plugin.Log.LogDebug("HUD panel attached");
            }

            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                CheckHeights();
                AchSound.Scan();
            }

            var ls = LevelSelect.Instance;
            bool levelSelect = ls != null && ls.canvas != null && ls.canvas.enabled;
            bool any = order.Count > 0 && ui.canvas != null && ui.canvas.enabled && !PauseMenu.IsPaused && !levelSelect && !Ui.CraftingOpen();
            bool achOk = any;
            bool show = any && Plugin.HudPanelEnabled.Value;
            string looked = null;
            // Who you look at: a few ray-box tests, ten times a second is plenty.
            if (!any) seenCache = null;
            else if (Time.unscaledTime >= nextLookTest) { nextLookTest = Time.unscaledTime + 0.1f; seenCache = LookedAt(); }
            string seen = seenCache;
            // Staring counts only when you choose where to look: not while she holds or hugs you, and not
            // while an animation moves the camera away from your body.
            var me = PlayerDriver.LocalPlayer;
            Vector3? eye = Ui.Eye();
            bool cameraFree = me != null && eye.HasValue &&
                              Vector3.Distance(eye.Value, me.transform.position) < 4f * (float)Plugin.PlayerScale() + 1f;
            // Paused (Esc): the stare is frozen and goes on when you come back.
            try
            {
                if (!PauseMenu.IsPaused) Stare.Add(StareZoom.Held && cameraFree && !FeelPanel.Busy ? seen : null, Time.unscaledDeltaTime);
                if (any) Stare.Present(order, Time.unscaledDeltaTime);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Stare] " + e.Message); }   // never takes the corner panel down
            if (show && Plugin.HudOnLook.Value)
            {
                // Only while you look at her – and a moment after, so it doesn't flicker.
                looked = seen;
                if (looked != null) { lastLooked = looked; lookUntil = Time.unscaledTime + LookLinger; }
                bool wanted = Time.unscaledTime < lookUntil && lastLooked != null && cache.ContainsKey(lastLooked);
                // Quick fade in, slow fade out once you have looked away for a few seconds.
                lookAlpha = Mathf.MoveTowards(lookAlpha, wanted ? 1 : 0, Time.unscaledDeltaTime / (wanted ? 0.25f : FadeOutSeconds));
                show = lookAlpha > 0 && lastLooked != null && cache.ContainsKey(lastLooked);
                looked = lastLooked;
            }
            else lookAlpha = 1;
            if (lookGroup == null) lookGroup = root.GetComponent<CanvasGroup>() ?? root.AddComponent<CanvasGroup>();
            lookGroup.alpha = lookAlpha;
            lookGroup.blocksRaycasts = false;
            if (root.activeSelf != show) root.SetActive(show);
            if (show)
            {
                // The one you look at; otherwise (several in the lobby) the one closest to you.
                string pick = looked != null && cache.ContainsKey(looked) ? looked
                    : nearest != null && cache.ContainsKey(nearest) ? nearest : order[0];
                bool several = order.Count > 1;
                if ((pick != shown || several != shownSeveral) && cache.TryGetValue(pick, out var e))
                {
                    string next = several ? e.Panel : e.PanelNoName;
                    // Same giantess, new comparisons (she grew): the changed examples pop like the size bar.
                    if (pick == pulsePick && text.text != next) StartPulse(text.text, next);
                    pulsePick = pick;
                    shown = pick;
                    shownSeveral = several;
                    text.text = next;
                    Ui.FitToText(root, text, new Vector2(0.992f, 0.02f), new Vector2(1, 0));
                }
                Pulse();
            }
            Ticker(any);
            Achievement(ui, achOk);
        }

        /// <summary>Once a second: read heights; rebuild a character's texts when her height has changed and settled.</summary>
        private static double lastPlayerScale = 1;

        private static void CheckHeights()
        {
            // You shrank or grew back (shrink house, enchantment, mods): rebuild "you to her".
            double ps = Plugin.PlayerScale();
            if (System.Math.Abs(ps - lastPlayerScale) > 0.02 * lastPlayerScale) { lastPlayerScale = ps; Invalidate(); }
            var present = new HashSet<string>();
            var heights = new List<(string name, float h)>();
            foreach (var g in PausePanel.Giantesses())
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                float h = Plugin.HeightOf(g);
                CheckMilestone(body.name, body.height, body.mass, h);
                present.Add(body.name);
                heights.Add((body.name, h));
                if (!cache.TryGetValue(body.name, out var e))
                {
                    cache[body.name] = Build(g, body.name, body.height, body.mass, h);
                    if (shown == body.name) shown = null;
                    continue;
                }
                bool settled = Mathf.Abs(h - e.LastSeen) <= 0.001f * h;
                bool changed = Mathf.Abs(h - e.BuiltHeight) > 0.001f * h;
                e.LastSeen = h;
                FeelPanel.AtHer.TryGetValue(body.name, out double warmNow);
                bool warmed = System.Math.Abs(warmNow - e.BuiltWarm) >= (warmNow < 10 ? 1 : 3);
                if (FeelPanel.HerState.TryGetValue(body.name, out var hs) && System.Math.Abs(hs.core - e.BuiltCore) >= 0.3) warmed = true;
                if (System.Math.Abs(HeadC(h, warmNow) - e.BuiltHeadC) >= 1) warmed = true;   // the time of day
                if (settled && (changed || warmed || Footwear.Of(g).name != e.BuiltShoe))
                {
                    cache[body.name] = Build(g, body.name, body.height, body.mass, h);
                    if (shown == body.name) shown = null;
                }
            }
            foreach (var gone in cache.Keys.Where(k => !present.Contains(k)).ToList()) cache.Remove(gone);
            order.Clear();
            order.AddRange(heights.OrderByDescending(x => x.h).Select(x => x.name));

            // Closest giantess to the player.
            nearest = null;
            var player = PlayerDriver.LocalPlayer;
            if (player != null)
            {
                float best = float.MaxValue;
                foreach (var g in PausePanel.Giantesses())
                {
                    float d = Vector3.Distance(player.transform.position, g.transform.position);
                    if (d < best) { best = d; nearest = Plugin.BodyOf(Plugin.CharacterOf(g)).name; }
                }
            }
        }

        /// <summary>The air at her head: map, time of day, height and her own heat.</summary>
        private static double HeadC(double h, double warm) => Climate.TempAt(0.935 * h) + warm;

        private static Entry Build(Giantess g, string name, double baseHeight, double baseMass, float h)
        {
            var ch = name == "Solana" ? CharacterType.RedTwin : name == "Selena" ? CharacterType.BlueTwin : CharacterType.Akipo;
            var fb = Plugin.BodyOf(ch);
            var s = Footwear.Apply(SizeStats.Compute(baseHeight, baseMass, h, fb.footL, fb.footW), g);
            var u = Plugin.Units.Value;
            double ph = Plugin.YouHeight;
            var sb = new StringBuilder();
            double you = ph / s.K;
            double youKg = Plugin.YouMass / (s.K * s.K * s.K);
            sb.Append($"<color={Dim}>Weight</color> {Fmt.LikeMass(s.Mass)}\n");
            sb.Append($"<color={Dim}>You to her</color> {Fmt.LikeLength(you)}\n");
            sb.Append($"<color={Dim}>Height</color> {Fmt.LikeHeight(s.Height)}\n");
            // Her own heat piling up in the air around her (the column is mixed up to her head).
            FeelPanel.AtHer.TryGetValue(name, out double warm);
            double headC = HeadC(h, warm);
            // Only how it feels up at her head – no label, no numbers.
            int o2 = SizeStats.OxygenLevel(s.EyeHeight);
            string air = o2 == 0 ? "" : " · " + (o2 == 1 ? $"<color={PausePanel.Warn}>thin air</color>" : o2 == 2 ? $"<color={PausePanel.Warn}>gasping</color>" :
                o2 == 3 ? $"<color={Bad}>death zone</color>" : $"<color={Bad}>no air</color>");
            string word = Fmt.TempWord(headC);
            if (word.StartsWith("a ")) word = word.Substring(2);
            sb.Append($"<color={Dim}>Feels</color> {Fmt.Temp(headC, Plugin.Units.Value)} ({word})" + air + "\n");
            if (warm >= 1)
                sb.Append($"<color={Dim}>Her heat</color> <color={(warm < 10 ? PausePanel.Warn : Bad)}>+{Fmt.Num(warm)} °</color> " +
                          (warm < 5 ? "warming the air" : warm < 15 ? "a heat dome over her" : warm < 30 ? "sweltering in her own heat" : "cooking in her own heat") + "\n");
            // Her own body: fever and sweat from her heat (only shown once she is out of the normal).
            double core = 37, sweat = 0;
            if (FeelPanel.HerState.TryGetValue(name, out var st)) (core, sweat) = st;
            if (core >= 37.3 || sweat >= 0.05)
            {
                string how = core >= 42 ? $"<color={Bad}>collapsing</color>" : core >= 40 ? $"<color={Bad}>heatstroke</color>"
                    : core >= 38 ? $"<color={PausePanel.Warn}>feverish</color>" : "warm";
                string wet = sweat >= 0.7 ? " · drenched in sweat" : sweat >= 0.05 ? " · sweating" : "";
                sb.Append($"<color={Dim}>Her body</color> {Fmt.Temp1(core, Plugin.Units.Value)} {how}{wet}\n");
            }
            return new Entry
            {
                BuiltCore = core,
                BuiltWarm = warm,
                BuiltHeadC = headC,
                BuiltShoe = s.ShoeName,
                BuiltHeight = h,
                LastSeen = h,
                // Her name in her dialogue-box colour; left out when she is the only giantess on the map.
                Panel = $"<color={NameColor(name)}>{ShortName(name)}</color>\n" + sb,
                PanelNoName = sb.ToString(),
                Tips = Tips(name, s, ph, Plugin.YouMass, u),
            };
        }

        private const float PopupSeconds = 9f, FadeSeconds = 0.8f;

        /// <summary>Every TipInterval seconds one cached fun fact pops up for a few seconds, then fades out.</summary>
        private static void Ticker(bool enabled)
        {
            if (!enabled)
            {
                // Paused or in a menu: hide, and give a short breather after coming back (no tip right on resume).
                if (band.activeSelf) band.SetActive(false);
                nextTicker = Mathf.Max(nextTicker, Time.unscaledTime + Mathf.Min(15f, Plugin.TickerInterval.Value));
                return;
            }
            float now = Time.unscaledTime;
            DialogueFacts.Retry();
            if (!Plugin.HudInfo.Value) milestone = reply = null;   // growth milestones, replies to her dialogue, stare ranks
            if (reply != null && band.activeSelf) band.SetActive(false);   // her line just appeared: its fact replaces what is on screen
            if (!band.activeSelf)
            {
                if (reply != null)
                {
                    // the fact answering her line comes right away, even while she talks
                    tickerText.text = reply;
                    reply = null;
                }
                else if (milestone != null)
                {
                    // A growth milestone goes first, without waiting for the tip interval.
                    tickerText.text = milestone;
                    milestone = null;
                }
                else
                {
                    // Only in calm moments: no dialogue on screen, not held or hugged.
                    var dm = DialogueManager.Instance;
                    bool talking = dm != null && dm.parentGameObject != null && dm.parentGameObject.activeInHierarchy;
                    // A due tip waits for the calm and comes 2 s after it, not a whole interval later.
                    if (talking || FeelPanel.Busy) { nextTicker = Mathf.Max(nextTicker, now + 2f); return; }
                    if (!Plugin.HudTips.Value || now < nextTicker || order.Count == 0 || !cache.TryGetValue(order[0], out var e) || e.Tips.Count == 0) return;
                    tipIndex = (tipIndex + 1) % e.Tips.Count;
                    tickerText.text = e.Tips[tipIndex];
                }
                Ui.PlacePopup((RectTransform)band.transform, Plugin.TipPosition.Value);
                Ui.FitPopup(band, tickerText, Plugin.TipPosition.Value == TipPosition.AboveDialogue ? 760f : 520f);   // wide and flat above the dialogue box   // box hugs the text, pinned to its corner
                popupStart = now;
                band.SetActive(true);
            }
            float t = now - popupStart;
            popupGroup.alpha = Mathf.Clamp01(Mathf.Min(t / FadeSeconds, (PopupSeconds - t) / FadeSeconds));
            if (t >= PopupSeconds)
            {
                band.SetActive(false);
                nextTicker = now + Plugin.TickerInterval.Value;
            }
        }

        internal static string Tnt(double tons) => Fmt.Tnt(tons);

        /// <summary>Shadow, footprint, weather, everyday body things – each only once it is worth saying.</summary>
        /// <summary>
        /// Goosebumps: below ~15 °C (the air around her middle) her skin rises in bumps ~0.7 mm high, ~1.5 mm apart
        /// at natural size. Returns false when it is warm enough.
        /// </summary>
        internal static bool Goosebumps(SizeStats s, out double high, out double apart, out double airC)
        {
            airC = FeelPanel.AirC - 0.0065 * 0.5 * s.Height;   // the air around her middle
            high = 0.0007 * s.K; apart = 0.0015 * s.K;
            return airC < 15;
        }

        internal static string GoosebumpLike(double high) =>
            high < 0.005 ? "like fine sandpaper" : high < 0.03 ? "like a gravel path" : high < 0.15 ? "like cobblestones"
            : high < 0.6 ? "like a field of boulders" : high < 3 ? "like a field of haystacks" : high < 20 ? "rolling hills"
            : high < 100 ? "a land of round hills" : "a range of rounded mountains";

        private static void EverydayFacts(List<string> t, SizeStats s, WeightUnits u)
        {
            double k = s.K, h = s.Height;
            if (Goosebumps(s, out double gbH, out double gbGap, out _) && gbH >= 0.01)
                t.Add($"She has goosebumps in the cold – each bump {Fmt.Length(gbH, u)} high, {Fmt.Length(gbGap, u)} apart: her arm is {GoosebumpLike(gbH)}.");

            // Shadow from the game's own sun, as on the SIZE page.
            double hour = Climate.Hour();
            double? sun = PausePanel.SunElevationDeg();
            if (sun >= 5 && hour >= 0)
            {
                double shadow = h / Math.Tan(sun.Value * Math.PI / 180);
                if (shadow >= 50)
                    t.Add($"At {(int)hour}:00 her shadow is {Fmt.Length(shadow, u)} long – like {Fmt.LikeLength(shadow)}. In it the air is a few degrees cooler.");
            }

            // Footprint filled by rain.
            double depth = s.SinkDepth().depth, pond = s.SoleArea * depth;
            if (pond >= 1)
                t.Add($"After rain, one of her footprints holds {Fmt.Lake(pond)}.");

            // Seen from afar.
            if (s.HorizonKm >= 20)
                t.Add($"Her head can be seen from {Fmt.Length(s.HorizonKm * 1000, u)} away" +
                      (h >= 1000 ? $" – from the space station she'd look {Fmt.Num(h / 400_000 * 180 / Math.PI)}° tall, easy to spot." : "."));

            // Sneeze (~4.5 m/s, droplets ~8 m for us), blink (~0.15 s), yawn (~3 L), heartbeat.
            if (k >= 10)
            {
                double sneeze = 4.5 * k;
                t.Add($"One sneeze of hers (fantasy): {Fmt.Speed(sneeze, u)} – {Fmt.Wind(sneeze)}; the spray flies {Fmt.Length(8 * k, u)}.");
                t.Add($"A blink of hers takes {Fmt.Time(0.15 * Math.Sqrt(k))} (real) – her eyelid sweeps {Fmt.Length(0.024 * k, u)}.");
                double yawn = 0.003 * k * k * k;
                t.Add($"One yawn draws in as much air as {Fmt.LikeVolume(yawn)}.");
                t.Add($"Her heart beats only {Fmt.Num(s.HeartRateReal)} times a minute (real) – one deep thump every {Fmt.Time(60 / s.HeartRateReal)}.");
            }

            // Lightning: strikes per year on a tall object ≈ 24e-6 · H^2.05 · flash density (~4 per km² a year).
            if (h >= 12000)
                t.Add("Her head is above the thunderclouds – lightning would hit her chest from the side, not the ground.");
            else if (h >= 300)
                t.Add($"As tall as she is, she'd draw about {Fmt.Num(24e-6 * Math.Pow(h, 2.05) * 4)} lightning strikes a year – the Empire State gets about 25.");

            // Rain and snow.
            if (k >= 50)
                t.Add($"Raindrops are as small to her as {Fmt.Length(0.0025 / k, u)} drops are to you – she feels rain as a fine mist.");
            if (k >= 10)
            {
                double snowKg = 0.04 * k * k * 0.1 * 100;   // shoulders ~0.04 m², 10 cm of fresh snow at 100 kg/m³
                t.Add($"10 cm of snow on her shoulders would weigh {Fmt.Mass(snowKg, u)} – like {Fmt.LikeMass(snowKg)}.");
            }

            // Clothes and things.
            if (k >= 2)
                t.Add($"Her shoe size: EU {Fmt.Num(1.5 * (s.FootLength * 100 + 2))}.");
            if (k >= 10)
            {
                double cloth = 0.7 * s.SurfaceArea;
                t.Add($"A dress for her takes {Fmt.Area(cloth, u)} of fabric – {Fmt.LikeArea(cloth)}.");
            }
            if (k >= 5)
            {
                t.Add($"An apple for her is as big as {Fmt.LikeLength(0.08 * k)}.");
                // A cold drink: 0.25 L glass, ~2.5 cm / 15 g ice cubes.
                // (Her ice cubes: see the Titanic milestone in CheckMilestone.)
            }

            // Sleeping: lying down helps her heart, but in real physics her weight presses on her lungs
            // (breathing muscles ~10 kPa vs. chest weight ~690 Pa per metre of height → ~15 m).
            if (h >= 15)
                t.Add("Lying down helps her heart – but in real physics her own weight would press on her lungs, like a beached whale's.");
            if (k >= 10)
            {
                t.Add("Like a whale, she'd sleep best floating in a warm sea – the water carries her weight and her heat.");
                // Fantasy night: resting heat vs. what she can lose lying down (~30% of her skin is on the ground).
                double night = s.NetHeat(s.HeatRealW * SizeStats.RestShare) - 0.7 * (s.NonEvapW + s.MaxEvapW);
                double feet = 0.07 * s.SurfaceArea * 300 * (34 - 20);   // feet and ankles in a 20 °C lake
                if (night > 0)
                    t.Add(night <= feet
                        ? $"In fantasy she'd be too hot to sleep – unless she dangles her feet in a lake: the water takes away {PausePanel.Power(feet)}."
                        : night <= 0.5 * s.SurfaceArea * 300 * 14
                            ? "In fantasy, cooling her feet isn't enough at night – she'd have to sit waist-deep in a lake."
                            : "In fantasy, the only cool bed for her is the sea – she'd have to lie in it.");
            }

            // Barefoot in town: a ~10 m house at her scale, and her k× thicker sole skin (~3 mm for us).
            if (k >= 10)
            {
                double house = 10 / k;
                string like = house >= 0.4 ? "a cardboard box" : house >= 0.1 ? "a shoebox" : house >= 0.03 ? "a matchbox"
                    : house >= 0.008 ? "a sugar cube" : house >= 0.001 ? "a grain of rice" : "a grain of sand";
                t.Add($"To her a house is like {like} – it crumbles under her bare foot, and her {Fmt.Length(0.003 * k, u)} thick sole skin barely notices.");
            }

            // What the ground feels like under her: her sole pressure vs. soil and rock (granite ~150 MPa).
            if (k >= 10)
            {
                double p = s.GroundPressurePa;
                t.Add(p < 1.5e6 ? "To her the ground feels like a soft lawn – it gives a little with every step."
                    : p < 30e6 ? "Soil and loose rock crunch under her feet like fresh snow."
                    : p < SizeStats.GraniteStrengthMPa * 1e6 ? "Loose rock crunches under her like packed snow – the bedrock below holds."
                    : "Even loose granite cracks under her sole – only the solid bedrock below, squeezed from all sides, still holds her.");
            }

            // Crushing rock turns her step's work into heat: ΔT ≈ p / (ρ·c), rock ρ ≈ 2700 kg/m³, c ≈ 800 J/kgK.
            double crushC = s.GroundPressurePa / (2700 * 800.0);
            if (crushC >= 10)
                t.Add($"Each step crushes rock so hard it heats up by {Fmt.Num(crushC)} °C – " +
                      (crushC < 40 ? "her footprints feel like sun-warmed stones."
                       : "her footprints steam like hot beach sand."));   // the game stops at 23 040 m (~110 °C)

            // Stretching up on tiptoe: overhead reach ~1.3 × height, +~7% on her toes. Only the balls of her
            // feet (~35% of the bare sole) carry her then, so she presses ~3× harder into the ground.
            if (k >= 5)
            {
                double reach = 1.37 * h;
                double tipDepth = SizeStats.SinkDepth(s.GroundPressurePa * s.ShoeArea / 0.35, s.FootWidth * Math.Sqrt(0.35)).depth;
                string sink = tipDepth >= 0.1 ? $" – on her toes she'd sink {Fmt.Length(tipDepth, u)} into the ground." : ".";
                t.Add($"Stretching up on tiptoe she reaches {Fmt.Length(reach, u)} – {Fmt.LikeHeight(reach)}" +
                      (reach > 12_000 && h <= 12_000 ? ", fingertips above the thunderclouds" : "") + sink);
            }

            // Cannonball jump (F) into the sea. Rough splash model: curled up she is a ball of diameter D;
            // the first wave is ~0.4·D high (capped by a 4 km deep ocean) and shrinks ~1/r as it spreads.
            if (k >= 10)
            {
                double vol = s.Mass / SizeStats.BodyDensity, ball = Math.Pow(6 * vol / Math.PI, 1.0 / 3);
                double wave0 = Math.Min(0.4 * ball, 0.8 * 4000), far = 20 * ball, waveFar = wave0 * ball / far;
                double joules = s.Mass * SizeStats.G * s.JumpFantasy;
                t.Add($"Her cannonball (fantasy) raises a {Fmt.Length(wave0, u)} wave" +
                      (wave0 >= 100 ? $" – a megatsunami, still {Fmt.Length(waveFar, u)} high {Fmt.Length(far, u)} away." : $" – {Fmt.LikeHeight(wave0)}."));
                // Water hits back with ~ρ·v² whatever her size: ~15 m/s stings, ~30 m/s is like concrete (same as for us).
                double entry = Math.Sqrt(2 * SizeStats.G * s.JumpFantasy);
                // Concrete crumbles under her (~30 MPa), but water can't crumble – it has to flow away.
                double hitMPa = 1000 * entry * entry / 1e6;
                t.Add($"She'd hit the water at {Fmt.Speed(entry, u)} – " +
                      (entry < 15 ? "a big, happy splash."
                       : hitMPa < 30 ? "it would sting her skin like a belly flop."
                       : "concrete would crumble under her, but water can't – it hits her skin harder than concrete."));
            }

            // You jump off her shoulder (~82% of her height) into a lake: speed with air drag (terminal ~55 m/s).
            if (k >= 5)
            {
                double drop = 0.82 * h, vYou = Math.Min(Math.Sqrt(2 * SizeStats.G * drop), 55 * Math.Sqrt(1 - Math.Exp(-2 * SizeStats.G * drop / (55 * 55))));
                t.Add($"Jumping off her shoulder into a lake, you'd fall {Fmt.Length(drop, u)} and hit the water at {Fmt.Speed(vYou, u)} – " +
                      (vYou < 15 ? "a thrilling but safe splash." : vYou < 26 ? "only for trained cliff divers, feet first."
                       : "the water would hit you like concrete."));
            }

            // Falls: crater from the impact energy (like a surface blast, D ≈ 1.2·W^(1/3) m, W in kg TNT),
            // but never smaller than the print of the part that hits.
            if (k >= 10)
            {
                double gh = SizeStats.G * h;
                double butt = FallCrater(s, 0.5, Math.Sqrt(gh), 0.35 * h);
                double chest = FallCrater(s, 0.5, 0.72 * Math.Sqrt(3 * gh), 0.3 * h);
                t.Add($"If she sat down hard, she'd leave a {Fmt.Length(butt, u)} crater – {Fmt.LikeLength(butt)}.");
                t.Add($"Tripping forward, chest first, she'd leave a {Fmt.Length(chest, u)} crater – {Fmt.LikeLength(chest)}.");
            }

            // The game plays her stomp equally fast at any size: her foot speed grows ×k (the fantasy stomp).
            double vStomp = s.StompSpeedFantasy;
            if (vStomp >= SizeStats.SpeedOfSound)
            {
                double airMPa = SizeStats.SeaLevelDensity * vStomp * vStomp / 1e6, soleMPa = s.GroundPressurePa / 1e6;
                t.Add($"Her stomp is as quick as in the game: her foot comes down at Mach {Fmt.Num(vStomp / SizeStats.SpeedOfSound)} – " +
                      (airMPa > soleMPa ? "so fast that the air itself would hold her foot up, like stepping on a trampoline."
                       : vStomp > 1500 ? "her sole would glow like a meteor, with a sonic boom on every step."
                       : "every step ends in a sonic boom."));
            }

            // Straits in one step (narrowest widths); politics-free natural features only.
            (double w, string name)[] straits =
            {
                (700, "the Bosphorus"), (3_100, "the Strait of Messina"),
            };
            string crossed = null;
            // Only just after she can: a strait far narrower than her step is no longer worth saying.
            foreach (var (w, name) in straits) if (s.StepLength >= w && s.StepLength < 2 * w) crossed = $"{name} ({Fmt.Length(w, u)})";
            if (crossed != null)
                t.Add($"One step of hers is {Fmt.Length(s.StepLength, u)} – she could step right over {crossed}.");

            // A walking stick reaches her wrist: ~48.5% of her height.
            double cane = 0.485 * h;
            if (cane >= 8 && cane <= 140)   // only while a tree is a fair match
                t.Add($"Her walking stick would be {Fmt.Length(cane, u)} long – " +
                      (cane < 25 ? "a young tree." : cane < 45 ? "a full-grown oak." : cane < 90 ? "a tall pine."
                       : "a giant redwood, the tallest kind of tree."));

            // Travel.
            double canyon = 16_000 / s.StepLength;   // the Grand Canyon is ~16 km wide
            if (canyon <= 10)
                t.Add($"She could step across the Grand Canyon in {Fmt.Num(Math.Max(1, canyon))} step{(canyon > 1.5 ? "s" : "")}.");
            if (k >= 100)
                t.Add($"Walking non-stop, she'd go around the Earth in {PausePanel.Duration(40_075_000 / s.WalkSpeedReal)} (real) and {Fmt.Round(s.StepsRoundEarth)} steps.");
        }

        private static List<string> Tips(string name, SizeStats s, double ph, double pm, WeightUnits u)
        {
            var t = new List<string>();
            double b = s.BaseHeight;
            t.Add($"{name} weighs as much as {Fmt.Num(s.Mass / pm)} of you.");
            t.Add($"One of her steps is {Fmt.Length(s.StepLength, u)} – {Fmt.Num(s.StepLength / (0.413 * ph))} of yours.");
            t.Add($"A baseball scaled to her size: {Fmt.Length(s.BallSize, u)}, {Fmt.Mass(s.BallKg, u)} – she could throw it {SizeStats.DragResult(SizeStats.ThrowWithDrag(s.ThrowSpeedReal, s.BallSize, s.BallKg, s.ReleaseHeight), u)} (real) or {SizeStats.DragResult(SizeStats.ThrowWithDrag(s.ThrowSpeedFantasy, s.BallSize, s.BallKg, s.ReleaseHeight), u)} (fantasy). You: {Fmt.Length(SizeStats.PlayerThrowRangeDrag, u)}.");
            t.Add($"That ball leaves her hand with {Tnt(s.ImpactRealTnt)} (real) – {Tnt(s.ImpactFantasyTnt)} in fantasy.");
            t.Add($"Walking, she makes as much heat as {Fmt.WithArticle(Fmt.LikePower(s.HeatRealW))} and must drink {Fmt.WithArticle(Fmt.Lake(s.WaterPerDayM3(s.HeatRealW)))} a day (fantasy).");
            if (s.HeatRealW >= SizeStats.CloudPowerW)
                t.Add("In fantasy, her body heat would build its own cumulus cloud above her.");
            t.Add($"You can feel her body warmth from {Fmt.Length(s.RadiantFeltDistance, u)} – right next to her it's {PausePanel.Warmth(s.RadiantMaxWm2)}.");
            t.Add($"If not for the magic crucible, her daily food would feed {PausePanel.Settlement(s.KcalWhale / 2000)} (real) – {PausePanel.Settlement(s.KcalReal / 2000)} in fantasy.");
            if (s.KcalReal >= 1e-3 * 2.32e13)   // from "food prices tick up"
                t.Add($"Feeding her (fantasy) would take {PausePanel.FeedNumbers(s.KcalReal)} – {PausePanel.FeedShare(s.KcalReal)}. For real: {PausePanel.FeedShare(s.KcalWhale)}.");
            // Her weight against groups of living things (living weight ≈ 5.5 × their carbon), always the
            // nearest one below her: "as much as" within ×1.5, otherwise "N×".
            (double kg, string what)[] life =
            {
                (4e10, "all the wild mammals on Earth"),
                (4e11, "all of humanity"),
                (3.9e12, "all the fish in the sea"),
                (5.5e12, "all the insects and other arthropods on Earth"),
                (1.1e13, "all the animals on Earth"),
                (6.6e13, "all the fungi on Earth"),
                (3.9e14, "all the bacteria on Earth"),
                (2.2e15, "all life on Earth"),
            };
            (double kg, string what) near = (0, null);
            foreach (var g in life) if (s.Mass >= 0.7 * g.kg) near = g;
            if (near.what != null)
                t.Add(s.Mass < 1.5 * near.kg
                    ? $"She alone weighs about as much as {near.what} together."
                    : $"She alone weighs {Fmt.Num(s.Mass / near.kg)}× {near.what} together.");
            t.Add($"If she threw you, you'd feel {Fmt.Num(s.ThrowG(s.ThrowSpeedReal))} g in her hand (real) – {Fmt.Num(s.ThrowG(s.ThrowSpeedFantasy))} g in fantasy.");
            double stompT = s.StompEnergy(s.StompSpeedReal) / SizeStats.TntJoulePerTon;
            t.Add($"One stomp of hers: {Fmt.Tnt(stompT)} – like {Fmt.LikeEnergy(stompT)}.");
            t.Add($"Real physics: she jumps only {Fmt.Length(s.JumpReal, u)} high, like any woman – in fantasy {Fmt.Length(s.JumpFantasy, u)}, landing with {Fmt.Tnt(s.JumpStompEnergy(s.JumpFantasy) / SizeStats.TntJoulePerTon)}.");
            if (s.ExcessHeatW(s.HeatRealW) > 0)
                t.Add($"In fantasy, walking would give her heatstroke in {PausePanel.Duration(s.OverheatSeconds(s.HeatRealW, 3))}.");
            t.Add(s.NetHeat(s.HeatRealW * SizeStats.RestShare) > s.SeaCoolingW(false)
                ? "In fantasy, even floating in a cold sea she would overheat – the sea can't carry the heat away."
                : "Floating in the sea would keep her cool – water carries heat away much better than air.");
            if (Climate.TempAt(s.EyeHeight) < SizeStats.FogC)
                t.Add("It's so cold at her head that her breath turns into a little cloud.");
            t.Add($"In one go she could drink {Fmt.Lake(s.DrinkM3)}.");
            if (s.ThrowSpeedFantasy > SizeStats.SpeedOfSound)
                t.Add($"Her fantasy throw would fly at Mach {Fmt.Num(s.ThrowSpeedFantasy / SizeStats.SpeedOfSound)} – the ball would glow from air friction.");
            t.Add($"Floating in the sea she'd displace {Fmt.Lake(s.SeaFloatDisplacedM3)}.");
            t.Add($"Her footsteps are like an M{s.StepMagnitude:0.0} quake, felt {Fmt.Length(s.StepFeltDistance, u)} away.");
            t.Add($"If she blew at you (fantasy): {Fmt.Speed(s.BlowWindFantasy, u)} – {Fmt.Wind(s.BlowWindFantasy)}.");
            t.Add($"One breath of hers is as big as {Fmt.LikeVolume(s.BreathM3)}.");
            // Fun "what if" facts: growing by bigger cells, or by bigger atoms, instead of more cells.
            double cellR = 5e-6 * s.K, oxygenS = cellR * cellR / (2 * 2e-9);   // O2 diffusion in water, D = 2e-9 m²/s
            if (s.K >= 200)   // below that the cell still breathes fine
                t.Add($"Bigger cells instead of more? Each would be {Fmt.LikeLength(2 * cellR)}-sized – oxygen needs {PausePanel.Duration(oxygenS)} to reach the middle.");
            double natKg = s.Mass / (s.K * s.K * s.K), density = natKg / (s.Mass / SizeStats.BodyDensity);
            // Bigger atoms: same charge spread over a bigger cloud – weaker bonds (1/k), diluted electron
            // clouds (normal atoms slip through, like through real Rydberg atoms), energy levels 1/k² (light passes).
            if (s.K >= 10)
            {
                t.Add($"Bigger atoms instead? She'd weigh just {Fmt.Mass(natKg, u)}, and air and ground would pass through her thin atoms.");
                t.Add($"Atoms {Fmt.Num(s.K)}× bigger bind {Fmt.Num(s.K)}× weaker – she'd evaporate into a see-through ghost.");
                t.Add("Magic atoms with stronger forces? Then she's simply the fantasy (F) giantess.");
            }
            t.Add($"In her body shape, ~{Fmt.Length(PausePanel.MaxWorkingHeight(s.BaseHeight), u)} is the most that could work – limping, and not for long.");
            t.Add($"On Mars (38% gravity) her bones would hold up to ~{Fmt.Length(s.BaseHeight * SizeStats.BoneStrengthMPa / SizeStats.WalkingBoneStressMPa / 0.378, u)} – only her body heat would still stop her.");
            // Her own gravity in space: treat her as a ball of the same volume.
            if (s.K >= 1000)
            {
                double vol = s.Mass / SizeStats.BodyDensity, r = System.Math.Pow(3 * vol / (4 * System.Math.PI), 1.0 / 3);
                double gHer = 6.674e-11 * s.Mass / (r * r), escape = System.Math.Sqrt(2 * gHer * r);
                t.Add($"In space her own gravity would be {Fmt.Num(100 * gHer / SizeStats.G)}% of Earth's – a dropped coin takes {PausePanel.Duration(System.Math.Sqrt(2 / gHer))} to fall 1 m, and a jump at {Fmt.Speed(escape, u)} would fling you off her for good.");
            }
            // Self-gravity squeezing her: centre pressure of a ball of her thickness, P = 2π/3·G·ρ²·R².
            // Soft tissue (~100 kPa) gives way when her body is ~53 km thick (~350 km tall).
            if (s.K >= 1000)
            {
                double rBody = 0.075 * s.Height, rho = SizeStats.BodyDensity;
                double squeeze = 2 * System.Math.PI / 3 * 6.674e-11 * rho * rho * rBody * rBody;
                double ballH = System.Math.Sqrt(1e5 / (2 * System.Math.PI / 3 * 6.674e-11 * rho * rho)) / 0.075;
                t.Add($"Her own gravity squeezes her middle with just {Fmt.Pressure(squeeze, u)} – only above ~{Fmt.Length(ballH, u)} tall would it crush her into a ball, like a small moon.");
            }
            // Night pupil ~7 mm × k: a point-like star is k² brighter to her (telescope-like).
            double pupil = 0.007 * s.K;
            if (pupil >= 1)
                t.Add($"Her pupils open {Fmt.Length(pupil, u)} wide at night – like {Fmt.LikeLength(pupil)}. Every star looks {Fmt.Num(s.K * s.K)}× brighter to her. No wonder she loves the starry sky.");
            // Smell: nose lining k² bigger with cells like ours → k² more smell cells (human ~6 million, bloodhound ~300 million).
            double smell = 6e6 * s.K * s.K;
            if (s.K >= 5)
                t.Add($"Her nose has {Fmt.Num(smell)} smell cells – {(smell >= 3e8 ? $"{Fmt.Num(smell / 3e8)}× a bloodhound's" : $"{Fmt.Num(smell / 6e6)}× yours, close to a dog's")}" +
                      (s.EyeHeight > 3000 ? ", but up there the air is too thin and clean to carry smells." : "."));
            // Touch: to her you weigh pm/k³; below ~5 mg (a speck of dust) the palm feels nothing.
            if (pm / (s.K * s.K * s.K) < 5e-6)
                t.Add($"To her you weigh {Fmt.Mass(pm / (s.K * s.K * s.K), u)} – less than a speck of dust. She wouldn't even feel you on her palm.");
            // Heart (~12 cm, ~250 g at natural size) and main artery (~2.5 cm wide); capillaries stay 5–10 µm in every mammal.
            double heartM = 0.12 * s.K, heartKg = 0.25 * s.K * s.K * s.K;
            if (s.K >= 2)
                t.Add($"She really is big-hearted: her heart is as big as {Fmt.LikeLength(heartM)} and weighs {Fmt.Mass(heartKg, u)} – like {Fmt.LikeMass(heartKg)}.");
            double aorta = 0.025 * s.K;
            if (s.K >= 10)
                t.Add($"Her main artery is {Fmt.Length(aorta, u)} wide – like {Fmt.LikeLength(aorta)}. Yet her tiniest blood vessels are as small as yours: just wide enough for one blood cell.");
            EverydayFacts(t, s, u);
            t.Add($"At her head it's {Fmt.Temp(Climate.TempAt(s.EyeHeight), u)}.");
            t.Add($"Each sole covers {Fmt.Area(s.SoleArea, u)}.");
            t.Add($"Her feet press the ground with {Fmt.Pressure(s.GroundPressurePa, u)}.");
            if (s.BoneStressMPa >= SizeStats.BoneStrengthMPa)
                t.Add($"<color={Bad}>" + "Real bones would shatter at her first step." + "</color>");
            if (s.GroundPressurePa >= SizeStats.SoilBearingKPa * 1000)
                t.Add("Real ground: she'd sink " + PausePanel.Sinking(s, u));
            if (s.BloodPressureMmHg >= 300)
                t.Add($"Her heart would need {Fmt.Num(s.BloodPressureMmHg)} mmHg to reach her brain.");
            if (s.ExcessHeatW(s.HeatRealW) > 0)
                t.Add("She would overheat just by walking.");
            if (s.VoiceHz < 20)
                t.Add("Her real voice would be infrasound – felt, not heard.");
            t.Add($"A touch on her toe reaches her brain after {Fmt.Time(s.NerveDelay)} – {PausePanel.Lag(s.NerveDelay).TrimStart('=', ' ')}.");
            t.Add($"Real physics: she'd move {Fmt.Num(s.SlowMotion)}× slower, like slow motion.");
            t.Add($"From her eyes the horizon is {Fmt.Length(s.HorizonKm * 1000, u)} away.");
            t.Add($"The largest a body shaped like hers could still work at: ~{Fmt.Length(PausePanel.MaxWorkingHeight(b), u)} – limping, at the edge. Bones and heat fail just above.");
            t.AddRange(EnvInfo.Tips(s, u));
            return t;
        }
    }
}
