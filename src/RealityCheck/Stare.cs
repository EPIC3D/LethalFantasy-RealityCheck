using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// The staring meter: how much of your mission time you spend staring at each giantess (kept between
    /// sessions) and your longest single stare, with a playful rank. A stare counts only while you hold the
    /// Q or the mouse wheel button (a small zoom, see StareZoom) on her. Missions only (the lobby has no LootZoneManager).
    /// </summary>
    internal static class Stare
    {
        private static readonly string[] Names = { "Akipo", "Solana", "Selena" };
        private static readonly Dictionary<string, float> stared = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> present = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> longest = new Dictionary<string, float>();
        private static float nextSave;
        private static bool loaded;

        // Ranks: one uninterrupted stare this long earns the next rank – one rank per stare at most,
        // so climbing needs several separate stares.
        private static readonly (float sec, string rank)[] Ranks =
        {
            (0, "Passer-by"), (15, "Curious glancer"), (30, "Admirer"), (45, "Sky watcher"), (60, "Devoted fan"),
            (90, "Professional gazer"), (120, "Giantess lover"), (180, "The Adoring Fan"),
        };
        private static readonly Dictionary<string, int> rank = new Dictionary<string, int>();
        private static bool rankedThisStare;
        private static int blessedMinutes;

        /// <summary>0 … 1: how far you have climbed the ranks with this giantess (null: none) – the zoom grows with it.</summary>
        internal static float RankShare(string name)
        {
            Load();
            if (name == null) name = staring;
            return name != null && rank.TryGetValue(name, out int r) ? (float)r / (Ranks.Length - 1) : 0f;
        }
        internal static string Current => staring;

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            foreach (var n in Names)
            {
                stared[n] = PlayerPrefs.GetFloat("RealityCheck.Stare." + n, 0);
                present[n] = PlayerPrefs.GetFloat("RealityCheck.Present." + n, 0);
                longest[n] = PlayerPrefs.GetFloat("RealityCheck.Longest." + n, 0);
                rank[n] = Mathf.Clamp(PlayerPrefs.GetInt("RealityCheck.Rank." + n, 0), 0, Ranks.Length - 1);
            }
        }

        private static bool InMission => LootZoneManager.Instance != null;

        /// <summary>Mission time with these giantesses on the map (call once per frame).</summary>
        public static void Present(IEnumerable<string> names, float dt)
        {
            Load();
            if (!InMission || dt <= 0 || dt > 1) return;
            foreach (var n in names) { present.TryGetValue(n, out float p); present[n] = p + dt; }
            Save();
        }

        // A stare: the same giantess for at least MinStare seconds – then the whole stare counts.
        // Losing her from view (a missed look test, a jolt) is forgiven for up to LookAwayGrace.
        private const float MinStare = 3f, LookAwayGrace = 10f;
        private static string staring;
        private static float stareTime, awayTime;

        /// <summary>name = the giantess you hold your stare on this frame (null: none).</summary>
        public static void Add(string name, float dt)
        {
            Load();
            if (dt <= 0 || dt > 1) return;
            SpeakPending();
            if (!InMission) { staring = null; stareTime = 0; return; }
            if (name != null && name != staring) { Done(); staring = name; stareTime = 0; awayTime = 0; rankedThisStare = false; spokeThisStare = false; blessedMinutes = 0; }
            if (name == null)
            {
                if (staring == null) return;
                awayTime += dt;
                if (!StareZoom.Held) awayTime = LookAwayGrace + 1;   // staring switched off (Q or wheel button): the stare ends now
                if (awayTime > LookAwayGrace) { Done(); staring = null; stareTime = 0; neckTime = feetTime = 0; rankedThisStare = false; spokeThisStare = false; blessedMinutes = 0; }
                return;
            }
            awayTime = 0;
            stareTime += dt;
            Aches(dt);
            if (stareTime < MinStare) return;
            float add = stareTime - dt < MinStare ? stareTime : dt;   // the first moment it counts: credit the whole stare
            stared.TryGetValue(name, out float s);
            stared[name] = s + add;
            Feed(name, dt);
            // Every full minute of one unbroken stare: a blessing for her.
            int minutes = (int)(stareTime / 60f);
            if (minutes > blessedMinutes) { blessedMinutes = minutes; Bless(name); }
            Devoted(name, s + add);
            Done();   // a new record raises the rank right away
            Speak(name);
            Save();
        }

        // --- She notices: after a while of staring she says one of her own staring lines (the game's
        // IDLE_STARING dialogue, which it otherwise plays only rarely) – once per stare, not too often.
        private const float SpeakAfter = 12f, SpeakCooldown = 90f;
        private static bool spokeThisStare;
        private static float nextSpeak;

        // A new rank: her line waits (up to 20 s) until nobody is talking – the game drops a line asked for
        // while another giantess speaks, and cutting in breaks its dialogue state.
        private static string pendingSpeaker;
        private static float pendingUntil;

        private static void Speak(string name, bool force = false)
        {
            if (!Plugin.StareDialogue.Value) return;
            if (force) { pendingSpeaker = name; pendingUntil = Time.unscaledTime + 20f; spokeThisStare = true; return; }
            if (spokeThisStare || stareTime < SpeakAfter || Time.unscaledTime < nextSpeak) return;
            if (Time.unscaledTime - lastGameStareLine < SpeakCooldown) return;   // the game said one lately
            if (Say(name)) spokeThisStare = true;
        }

        // --- A rank or an achievement is a blessing for her: one burst of growth like a shrine blessing
        // (the game's ShrineBlessing: 30 growth, may overfill the bar) and her little glow.
        private const float BlessingGrowth = 30f;

        internal static void Bless(string name)
        {
            if (!Plugin.StareGrowth.Value || name == null) return;
            foreach (var g in PausePanel.Giantesses())
            {
                if (g == null || g.growth == null || Plugin.BodyOf(Plugin.CharacterOf(g)).name != name) continue;
                try
                {
                    g.growth.UpdateScaleGrowth(BlessingGrowth * UnityEngine.Random.Range(0.9f, 1.1f), bypassMax: true);
                    g.PlayFresnelSmall();
                    Plugin.Log.LogInfo($"[Stare] blessing for {name}");
                }
                catch (System.Exception e) { Plugin.Log.LogWarning("[Stare] blessing: " + e.Message); }
                return;
            }
        }

        // --- Your gaze feeds her: while you stare, her own growth rate is boosted – more the higher your
        // rank with her, up to +100% (double speed) at the top rank.
        private const float BoostAtTop = 1.0f;

        private static void Feed(string name, float dt)
        {
            if (!Plugin.StareGrowth.Value) return;
            // The boost grows with the stare (+100% of her passive rate for every 10 s of one unbroken stare,
            // plus 100%) and your rank scales all of it: full at the top rank, nothing as a Passer-by.
            float boost = RankShare(name) * (BoostAtTop + stareTime / 10f);
            foreach (var g in PausePanel.Giantesses())
            {
                if (g == null || g.growth == null || Plugin.BodyOf(Plugin.CharacterOf(g)).name != name) continue;
                var gr = g.growth;
                gr.UpdateScaleGrowth(Time.deltaTime * gr.growthPassiveSpeed * boost);
                return;
            }
        }

        /// <summary>Every frame: a waiting rank line is said as soon as the dialogue box is free.</summary>
        // The game sometimes drops a queued line (another dialogue clears the queue): check that it was
        // really shown, and try again (up to 3 times).
        private static string sentKey, sentBy;
        private static float checkAt;
        private static int tries;

        // The game says staring lines itself too (often right after a growth). If one was just said, ours
        // would only repeat it: a rank line waiting then is dropped, and the 12 s line waits for its cooldown.
        private static string lastSeenText;
        private static float lastGameStareLine = -100;

        private static void WatchGameLines()
        {
            var dm = DialogueManager.Instance;
            string t = dm != null ? dm.lastExpression.text : null;
            if (t == lastSeenText) return;
            lastSeenText = t;
            if (t != null && t.Contains("_IDLE_STARING") && t != sentKey && t != lastOwnKey) lastGameStareLine = Time.unscaledTime;
        }

        private static string lastOwnKey;

        private static void SpeakPending()
        {
            WatchGameLines();
            if (pendingSpeaker != null && Time.unscaledTime - lastGameStareLine < 30f)
            {
                Plugin.Log.LogInfo("[Stare] she just said a staring line herself – ours skipped");
                pendingSpeaker = null;
                sentKey = null;
            }
            if (sentKey != null && Time.unscaledTime >= checkAt)
            {
                var dmc = DialogueManager.Instance;
                bool shown = dmc != null && dmc.lastExpression.text == sentKey;
                if (!shown && tries < 3) { pendingSpeaker = sentBy; pendingUntil = Time.unscaledTime + 20f; Plugin.Log.LogInfo($"[Stare] {sentKey} was dropped – again"); }
                else tries = 0;
                sentKey = null;
            }
            if (pendingSpeaker == null) return;
            if (Time.unscaledTime > pendingUntil) { pendingSpeaker = null; return; }
            string who = pendingSpeaker;
            if (Say(who)) { pendingSpeaker = null; if (sentKey != null) { sentBy = who; tries++; } }
        }

        private static readonly DialogueExpression[] Faces = { DialogueExpression.Smile, DialogueExpression.Smug, DialogueExpression.Happy, DialogueExpression.Embarrased };

        private static bool Say(string name)
        {
            var dm = DialogueManager.Instance;
            if (dm == null || (dm.parentGameObject != null && dm.parentGameObject.activeInHierarchy)) return false;   // someone is talking
            foreach (var g in PausePanel.Giantesses())
            {
                if (Plugin.BodyOf(Plugin.CharacterOf(g)).name != name) continue;
                nextSpeak = Time.unscaledTime + SpeakCooldown;
                sentBy = name;   // a dropped line is tried again with the same speaker
                try
                {
                    // One of her own IDLE_STARING lines, picked here: asking the game for the group can come
                    // back empty (its tag filters) and then fails.
                    var ch = Plugin.CharacterOf(g);
                    var (prefix, count) = ch == CharacterType.RedTwin ? ("REDTWIN", 9) : ch == CharacterType.BlueTwin ? ("BLUETWIN", 8) : ("AKIPO", 17);
                    int n = UnityEngine.Random.Range(1, count + 1);
                    string key = $"{prefix}_DIALOGUE_IDLE_STARING_{n}";
                    dm.AddDialgoue(ch, Faces[UnityEngine.Random.Range(0, Faces.Length)], key);
                    sentKey = key; lastOwnKey = key; checkAt = Time.unscaledTime + 2.5f;
                    Plugin.Log.LogInfo($"[Stare] {name} says {key}");
                }
                catch (System.Exception e) { Plugin.Log.LogWarning("[Stare] line: " + e.Message); }
                return true;
            }
            return true;   // she is not on the map any more: drop it
        }

        /// <summary>The current stare beats your record: keep it; a higher rank shows the achievement banner at once.</summary>
        private static void Done()
        {
            if (staring == null || stareTime < MinStare) return;
            longest.TryGetValue(staring, out float l);
            if (stareTime > l) longest[staring] = stareTime;
            rank.TryGetValue(staring, out int r);
            int next = r + 1;
            if (rankedThisStare || next >= Ranks.Length || stareTime < Ranks[next].sec) return;
            rank[staring] = next;
            rankedThisStare = true;   // the next rank needs a new stare
            nextSave = 0;
            Plugin.Log.LogInfo($"[Stare] rank up {staring}: {Ranks[next].rank} at {stareTime:0.0}s");
            HudPanel.ShowAchievement(Ranks[next].rank, RankUp(next, HudPanel.Colored(staring), Secs(stareTime)), rank: true);   // the blue banner, top right
            Speak(staring, force: true);   // and she reacts with one of her staring lines
            Bless(staring);
        }

        // --- It hurts: looking up at her for long (neck), standing still to stare (feet), both (everything),
        // and getting stepped on mid-stare. Each is a one-time achievement (kept between sessions).
        private const float NeckSeconds = 30f, FeetSeconds = 60f;
        private static float neckTime, feetTime;
        private static Vector3 lastPos;

        /// <summary>True while you are in a stare of at least the minimum length.</summary>
        public static bool Staring => staring != null && stareTime >= MinStare;

        private static void Aches(float dt)
        {
            var cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
            neckTime = fwd.y > 0.64f ? neckTime + dt : 0;                       // head tilted up more than ~40°
            var me = PlayerDriver.LocalPlayer;
            Vector3 pos = me != null ? me.transform.position : lastPos;
            feetTime = (pos - lastPos).magnitude / dt < 0.3f * (float)Plugin.PlayerScale() ? feetTime + dt : 0;   // not walking
            lastPos = pos;
            if (neckTime >= NeckSeconds) Once("Neck", "Stiff Neck", "Half a minute of looking straight up at her. Your neck hurts.");
            if (feetTime >= FeetSeconds) Once("Feet", "Aching Feet", "A full minute standing still, just staring. Your feet hurt.");
            if (Done("Neck") && Done("Feet")) Once("Everything", "Everything Hurts", "Neck hurts, feet hurt, everything hurts – and you still can't look away.");
        }

        /// <summary>Called when a giantess hurts you: stepped on while staring.</summary>
        public static void Hit()
        {
            if (Staring) Once("Stepped", "Worth It?", "Saw it coming a mile away. Still got you.");
        }

        private static bool Done(string id) => PlayerPrefs.GetInt("RealityCheck.Ach." + id, 0) == 1;

        /// <summary>A one-time achievement banner (kept between sessions).</summary>
        internal static void Once(string id, string title, string line)
        {
            if (Done(id)) return;
            PlayerPrefs.SetInt("RealityCheck.Ach." + id, 1);
            PlayerPrefs.Save();
            HudPanel.ShowAchievement(title, line);
            Bless(id.StartsWith("Devoted.") ? id.Substring(8) : staring);
        }

        // --- One for each of them: ten minutes of staring in total (all stares added up), her own reaction.
        private const float DevotedSeconds = 600f;
        // Each answers with one of her own staring lines from the game (dialogue key + face).
        private static readonly Dictionary<string, (string title, string line, string key, DialogueExpression face)> Devotion =
            new Dictionary<string, (string, string, string, DialogueExpression)>
        {
            ["Akipo"] = ("Akipo's Biggest Fan", "Ten minutes of staring at Akipo – and she noticed every second.",
                         "AKIPO_DIALOGUE_IDLE_STARING_16", DialogueExpression.Embarrased),
            ["Solana"] = ("Lost in the Sunshine", "Ten minutes on Solana. She loves the attention.",
                          "REDTWIN_DIALOGUE_IDLE_STARING_8", DialogueExpression.Smug),
            ["Selena"] = ("Moonstruck", "Ten minutes on Selena. Lucky for you, she finds it flattering.",
                          "BLUETWIN_DIALOGUE_IDLE_STARING_6", DialogueExpression.Smug),
        };

        private static void Devoted(string name, float total)
        {
            if (total < DevotedSeconds || !Devotion.TryGetValue(name, out var a) || Done("Devoted." + name)) return;
            Once("Devoted." + name, a.title, a.line);
            try
            {
                foreach (var g in PausePanel.Giantesses())
                {
                    if (Plugin.BodyOf(Plugin.CharacterOf(g)).name != name) continue;
                    var dm = DialogueManager.Instance;
                    dm.InterruptCurrentDialogue(g, 0);
                    dm.AddDialgoue(Plugin.CharacterOf(g), a.face, a.key);
                    spokeThisStare = true;
                    nextSpeak = Time.unscaledTime + SpeakCooldown;
                    break;
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Stare] devoted line: " + e.Message); }
        }

        private static readonly string[] AchIds = { "Neck", "Feet", "Everything", "Stepped", "Fainted", "Frozen", "Devoted.Akipo", "Devoted.Solana", "Devoted.Selena" };

        internal static void ResetAchievements()
        {
            foreach (var id in AchIds) PlayerPrefs.DeleteKey("RealityCheck.Ach." + id);
            PlayerPrefs.Save();
            Plugin.Log.LogInfo("Achievements reset");
        }

        internal static void ResetStats()
        {
            Load();
            stared.Clear(); present.Clear(); longest.Clear(); rank.Clear(); rankedThisStare = false;
            staring = null; stareTime = 0;
            foreach (var n in Names)
                foreach (var k in new[] { "Stare", "Present", "Longest", "Rank" }) PlayerPrefs.DeleteKey("RealityCheck." + k + "." + n);
            PlayerPrefs.Save();
            Plugin.Log.LogInfo("Staring stats reset");
        }

        /// <summary>The game closes: keep the last minute too.</summary>
        internal static void SaveNow() { if (loaded) { nextSave = 0; Save(); } }

        private static void Save()
        {
            if (Time.unscaledTime < nextSave) return;
            nextSave = Time.unscaledTime + 60;   // a rank-up saves at once
            foreach (var n in Names)
            {
                PlayerPrefs.SetFloat("RealityCheck.Stare." + n, stared.TryGetValue(n, out float s) ? s : 0);
                PlayerPrefs.SetFloat("RealityCheck.Present." + n, present.TryGetValue(n, out float p) ? p : 0);
                PlayerPrefs.SetFloat("RealityCheck.Longest." + n, longest.TryGetValue(n, out float l) ? l : 0);
                PlayerPrefs.SetInt("RealityCheck.Rank." + n, rank.TryGetValue(n, out int r) ? r : 0);
            }
            PlayerPrefs.Save();
        }

        private static string Percent(string name)
        {
            present.TryGetValue(name, out float p);
            stared.TryGetValue(name, out float s);
            return $"{(p > 0 ? Mathf.Clamp01(s / p) : 0) * 100:0}%";
        }

        private static string RankUp(int r, string her, string time) => r switch
        {
            1 => $"{time} on {her}. A curious glance… or the start of something?",
            2 => $"{her} has an admirer. {time} of looking.",
            3 => $"Neck craned, mouth open: {time} of gazing up at {her}.",
            4 => $"{time} without looking away. {her} has definitely noticed.",
            5 => $"{time} of staring at {her}. At this point it's your job.",
            6 => $"{time} on {her}. Some people watch sunsets – you have her.",
            _ => $"{time} of staring at {her} – you are her Adoring Fan!",
        };

        private static string Secs(float t) => t < 60 ? $"{t:0} s" : $"{(int)(t / 60)} min {(int)(t % 60)} s";

        /// <summary>Pause panel line: your rank with her and her own achievement once you have it.</summary>
        public static string Line(string name)
        {
            Load();
            rank.TryGetValue(name, out int r);
            string own = Devotion.TryGetValue(name, out var a) && Done("Devoted." + name) ? " · " + a.title : "";
            return Ranks[r].rank + own;
        }
    }
}
