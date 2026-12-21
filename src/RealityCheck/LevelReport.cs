using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// End-of-level report: when the mission is complete, a box in the middle third of the screen (between the
    /// "mission complete" title above and the dialogue / affection counters below) sums up the level:
    /// how big each giantess grew, her steps, stomps, jumps and strongest quake, how far she walked;
    /// how far you walked and the coldest and hottest you felt.
    /// </summary>
    internal class LevelReport : MonoBehaviour
    {
        private class Her
        {
            public double natH, walkedNat, startH, maxH, maxMass, walked, maxQuake, highestJump;
            public int steps, stomps, jumps;
            public Vector3 lastPos; public bool hasPos;
        }

        private static readonly Dictionary<string, Her> hers = new Dictionary<string, Her>();
        private static double youWalked, coldest = double.NaN, hottest = double.NaN, coreMin = double.NaN, coreMax = double.NaN;
        private static int mushrooms;
        private static Vector3 youLast; private static bool youHas;
        private static int scene = -1;
        private static float levelStart, nextSample, showUntil = -1;
        private static GameObject root;
        private static TextMeshProUGUI text;
        private static CanvasGroup group;

        private static void ResetLevel()
        {
            hers.Clear(); youWalked = 0; youHas = false; mushrooms = 0;
            coldest = hottest = coreMin = coreMax = double.NaN;
            levelStart = Time.time;
        }

        private void Update()
        {
            try
            {
                int s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
                if (s != scene) { scene = s; ResetLevel(); Hide(); }
                if (root != null && root.activeSelf)
                {
                    float left = showUntil - Time.unscaledTime;
                    group.alpha = Mathf.Clamp01(Mathf.Min((Time.unscaledTime - (showUntil - ShowSeconds)) / 0.6f, left / 1f));
                    if (left <= 0) Hide();
                }
                if (Time.time < nextSample || !Plugin.LevelReportOn.Value) return;
                nextSample = Time.time + 0.5f;
                Sample();
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Report] " + e.Message); nextSample = Time.time + 5f; }
        }

        private static void Sample()
        {
            double mpu = FeelPanel.lastMpu;
            foreach (var g in PausePanel.Giantesses())
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                var st = SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(g), body.footL, body.footW);
                if (st.Height <= 0) continue;
                if (!hers.TryGetValue(body.name, out var h)) hers[body.name] = h = new Her { startH = st.Height, natH = body.height };
                h.maxH = Math.Max(h.maxH, st.Height);
                h.maxMass = Math.Max(h.maxMass, st.Mass);
                Vector3 p = g.transform.position;
                if (h.hasPos)
                {
                    Vector3 d = p - h.lastPos; d.y = 0;
                    double m = d.magnitude * mpu;
                    if (m < 0.5 * st.Height) { h.walked += m; h.walkedNat += m * h.natH / st.Height; }   // also in her own scale, at the size she had then   // a jump across the map (respawn) does not count
                }
                h.lastPos = p; h.hasPos = true;
            }
            var me = PlayerDriver.LocalPlayer;
            if (me != null)
            {
                Vector3 p = me.transform.position;
                if (youHas)
                {
                    Vector3 d = p - youLast; d.y = 0;
                    double m = d.magnitude * mpu;
                    if (m < 30) youWalked += m;   // carried or thrown across the map does not count as walking
                }
                youLast = p; youHas = true;
            }
        }

        // --- what the other parts report -----------------------------------------------------------------
        internal static void Step(Giantess g, bool stomp)
        {
            if (g == null) return;
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            if (!hers.TryGetValue(body.name, out var h)) return;
            h.steps++;
            if (stomp) h.stomps++;
            var st = SizeStats.Compute(body.height, body.mass, Plugin.HeightOf(g), body.footL, body.footW);
            h.maxQuake = Math.Max(h.maxQuake, st.StepMagnitude);
        }

        internal static void Jump(Giantess g, double dropM)
        {
            if (g == null) return;
            var body = Plugin.BodyOf(Plugin.CharacterOf(g));
            if (!hers.TryGetValue(body.name, out var h)) return;
            h.jumps++;
            h.highestJump = Math.Max(h.highestJump, dropM);
        }

        internal static void Feel(double feltC, double coreC)
        {
            if (double.IsNaN(feltC)) return;
            coldest = double.IsNaN(coldest) ? feltC : Math.Min(coldest, feltC);
            hottest = double.IsNaN(hottest) ? feltC : Math.Max(hottest, feltC);
            coreMin = double.IsNaN(coreMin) ? coreC : Math.Min(coreMin, coreC);
            coreMax = double.IsNaN(coreMax) ? coreC : Math.Max(coreMax, coreC);
        }

        internal static void Mushroom() => mushrooms++;

        // --- the box ------------------------------------------------------------------------------------
        private const float ShowSeconds = 40f;

        internal static void Show()
        {
            if (!Plugin.LevelReportOn.Value) return;
            Sample();
            string body = Build();
            if (string.IsNullOrEmpty(body)) return;
            if (root == null) Make();
            if (root == null) return;
            text.text = body;
            showUntil = Time.unscaledTime + ShowSeconds;
            group.alpha = 0;
            root.SetActive(true);
            Plugin.Log.LogInfo("[Report]\n" + System.Text.RegularExpressions.Regex.Replace(body, "<.*?>", ""));
        }

        private static void Hide() { if (root != null && root.activeSelf) root.SetActive(false); }

        private static void Make()
        {
            var canvasGo = new GameObject("RealityCheck_LevelReport");
            DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;   // over the game's end screen
            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            TMP_Text font = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<TextMeshProUGUI>()) if (t != null && t.font != null) { font = t; break; }
            // the free space at the top: the mission title and its button sit in the middle, her lines below
            (root, text) = Ui.CreatePanel(canvas, font, new Vector2(0.16f, 0.68f), new Vector2(0.84f, 0.94f), "Report", 24);
            text.alignment = TextAlignmentOptions.Center;
            group = root.AddComponent<CanvasGroup>();
            group.interactable = false; group.blocksRaycasts = false;
            var bg = root.GetComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0f, 0.035f, 0.07f, 0.97f);   // the game's menu navy; less opaque lets the grey frame show through
        }

        private const string Dim = "#B8C4D0", Head = "#FFD27A";

        private static string Build()
        {
            var u = Plugin.Units.Value;
            var sb = new StringBuilder();
            float t = Time.time - levelStart;
            sb.AppendLine($"<color={Head}><b>LEVEL REPORT</b></color>  <color={Dim}>{(int)(t / 60)}:{(int)(t % 60):00}</color>");
            foreach (var kv in hers)
            {
                var h = kv.Value;
                string name = HudPanel.Colored(kv.Key);
                double grew = h.startH > 0 ? h.maxH / h.startH : 1;
                sb.AppendLine();
                sb.AppendLine($"{name}: {Fmt.Length(h.startH, u)} → <b>{Fmt.Length(h.maxH, u)}</b>" +
                              (grew >= 1.05 ? $" <color={Dim}>(×{Fmt.Num(grew)})</color>" : "") +
                              $"  <color={Dim}>as tall as {Fmt.LikeHeight(h.maxH)} · up to {Fmt.Mass(h.maxMass, u)}</color>");
                var line = new List<string>();
                if (h.steps > 0) line.Add($"{Fmt.Round(h.steps)} steps");
                if (h.stomps > 0) line.Add($"{h.stomps} stomps");
                if (h.maxQuake > 0) line.Add($"strongest M {h.maxQuake:0.0}");
                // what her walk felt like to her: each stretch scaled down by the size she had while walking it
                if (h.walked > 0.5) line.Add($"walked {Fmt.Length(h.walked, u)}" +
                    (h.walkedNat > 1 ? $" (to her a {Fmt.Length(h.walkedNat, u)} stroll)" : ""));
                if (h.jumps > 0) line.Add($"{h.jumps} jumps, highest {Fmt.Length(h.highestJump, u)}");
                if (line.Count > 0) sb.AppendLine($"<color={Dim}>{string.Join(" · ", line)}</color>");
            }
            sb.AppendLine();
            var you = new List<string> { $"walked {Fmt.Length(youWalked, u)}" };
            if (!double.IsNaN(coldest)) you.Add($"felt {Fmt.Temp(coldest, u)} … {Fmt.Temp(hottest, u)}");
            if (!double.IsNaN(coreMin) && (coreMin < 36.4 || coreMax > 37.6)) you.Add($"body {Fmt.Temp(coreMin, u)} … {Fmt.Temp(coreMax, u)}");
            if (mushrooms > 0) you.Add($"{mushrooms} mushroom{(mushrooms > 1 ? "s" : "")} eaten");
            sb.Append($"<b>You</b>: <color={Dim}>{string.Join(" · ", you)}</color>");
            return sb.ToString();
        }
    }

    /// <summary>The mission is complete: show the report (the game's score screen comes up now).</summary>
    [HarmonyPatch(typeof(ScoreManager), nameof(ScoreManager.OnComplete))]
    internal static class LevelReportHook
    {
        private static void Postfix()
        {
            try { LevelReport.Show(); } catch (Exception e) { Plugin.Log.LogWarning("[Report] " + e.Message); }
        }
    }
}

namespace RealityCheck
{
    /// <summary>Game over (you died): the same report.</summary>
    [HarmonyLib.HarmonyPatch(typeof(ScoreManager), nameof(ScoreManager.OnDeath))]
    internal static class LevelReportDeathHook
    {
        private static void Postfix()
        {
            try { LevelReport.Show(); } catch (System.Exception e) { Plugin.Log.LogWarning("[Report] " + e.Message); }
        }
    }
}
