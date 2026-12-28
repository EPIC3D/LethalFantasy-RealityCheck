using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RealityCheck
{
    public enum WeightUnits { Metric, Imperial, Both }
    public enum TipPosition { UnderSizeBar, TopRight, BottomLeft, BottomRight, AboveHotbar, AboveDialogue }
    public enum HeatModel { Real, Fantasy }


    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.epicopy.realitycheck";
        public const string Name = "LethalFantasy RealityCheck";
        public const string Version = "0.7.1";

        internal static ManualLogSource Log;

        internal static ConfigEntry<bool> HudWeight, CameraFollowsHeight;
        internal static ConfigEntry<SizeShown> SizeDisplay;
        internal static ConfigEntry<WeightUnits> Units;
        internal static ConfigEntry<bool> BodyProbeOn;
        internal static bool Debug => BodyProbeOn.Value;   // measuring logs (F8 probe, F9 line-up, true scale)
        internal static ConfigEntry<bool> HudPanelEnabled, HudTips, HudInfo, HudOnLook;
        internal static ConfigEntry<float> TickerInterval;
        internal static ConfigEntry<TipPosition> TipPosition;
        internal static ConfigEntry<HeatModel> HeatModelSetting;
        internal static ConfigEntry<bool> Mushrooms, FeelEnabled, FeelOnChange, ColdGameplay, FrostScreen, HeatGameplay, HeatDanger, HerBreath;
        internal static ConfigEntry<float> AmbientOffsetC, BodyTimeScale, BaseWind;
        internal static ConfigEntry<bool> ColdShiver, SteamOn, PlayerBreath, PrintGlow, SweatDropsOn, HerSweat, StareOn, StareDialogue, StareGrowth;
        internal static ConfigEntry<float> StareZoomStrength;
        internal static ConfigEntry<bool> PanelEnabled;
        internal static ConfigEntry<float> AkipoHeight, AkipoMass, RedHeight, RedMass, BlueHeight, BlueMass;
        internal static ConfigEntry<float> PlayerHeight, PlayerMass;
        internal static ConfigEntry<float> AkipoBust, RedBust, BlueBust;
        internal static ConfigEntry<bool> LevelReportOn, HoloScaleOn, HoloBuildingOn, HoloThrowOn, QuakeDelayOn, PauseRulerOn;
        internal static ConfigEntry<float> QuakeWaveSpeed;
        internal static ConfigEntry<KeyCode> HoloKey, HoloTableKey, LineupKey;

        /// <summary>Settings in BepInEx/config/realitycheck.cfg (BepInEx itself would name the file after the GUID).</summary>
        private static ConfigFile Cfg;
        /// <summary>The Mod Menu reads this, as the settings are not in the plugin's own Config.</summary>
        public static System.Collections.Generic.IEnumerable<ConfigEntryBase> ModMenuEntries =>
            Cfg == null ? new ConfigEntryBase[0] : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(Cfg, kv => kv.Value));

        private void OpenConfig()
        {
            string file = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "realitycheck.cfg");
            string old = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, Guid + ".cfg");   // up to 0.7.0
            try
            {
                if (!System.IO.File.Exists(file) && System.IO.File.Exists(old))
                {
                    System.IO.File.Move(old, file);
                    Log.LogInfo("Settings moved from " + Guid + ".cfg to realitycheck.cfg");
                }
            }
            catch (System.Exception e) { Log.LogWarning("Old settings not taken over: " + e.Message); }
            Cfg = new ConfigFile(file, true, Info.Metadata);
            try
            {
                // these moved to [Survival]: the old lines would only confuse
                var orphans = Traverse.Create(Cfg).Property("OrphanedEntries").GetValue<System.Collections.Generic.Dictionary<ConfigDefinition, string>>();
                if (orphans != null)
                    foreach (var k in new[] { "ColdEffects", "FrostScreen", "ColdShiver" }) orphans.Remove(new ConfigDefinition("Feel", k));
            }
            catch { }
        }

        private void Awake()
        {
            Log = Logger;
            OpenConfig();
            HudWeight = Cfg.Bind("HUD", "ShowWeight", true, "Show the giantess' weight next to her height on the size bar.");
            SizeDisplay = Cfg.Bind("General", "Heights", SizeShown.Real, "Her height: the game counts about 1.6× more than its own world (doors are 2.08 m, you are 1.70 m). Real (default) = the real height on the size bar, the tapes and in every comparison; GameAndReal = the game's number everywhere, with the real one beside it on the size bar; Game = the game's number only.");
            Units = Cfg.Bind("General", "Units", WeightUnits.Metric, "Units everywhere: Metric (m, kg), Imperial (ft, lb) or Both.");
            HudPanelEnabled = Cfg.Bind("HUD", "ShowCornerPanel", true, "Small comparison panel in the bottom-right corner during gameplay.");
            HudOnLook = Cfg.Bind("HUD", "CornerPanelOnLook", true, "Show the corner panel only while you look at a giantess (and a moment after).");
            HudTips = Cfg.Bind("HUD", "ShowTips", true, "Fun facts: a comparison popup now and then.");
            HudInfo = Cfg.Bind("HUD", "ShowInfoPopups", true, "Other popups: growth milestones and replies to her dialogue.");
            // Buttons: switch on to reset; they switch themselves back off.
            var resetAch = Cfg.Bind("HUD", "ResetAchievements", false, "Switch on to reset the achievements (Stiff Neck, Aching Feet, Everything Hurts, Worth It?, Too Hot to Handle).");
            resetAch.SettingChanged += (_, __) => { if (resetAch.Value) { Stare.ResetAchievements(); resetAch.Value = false; } };
            if (resetAch.Value) resetAch.Value = false;
            var resetStare = Cfg.Bind("HUD", "ResetStaringStats", false, "Switch on to reset the staring meter (time, longest stare, ranks).");
            resetStare.SettingChanged += (_, __) => { if (resetStare.Value) { Stare.ResetStats(); resetStare.Value = false; } };
            if (resetStare.Value) resetStare.Value = false;
            StareOn = Cfg.Bind("HUD", "StaringMeter", true, "Q or the mouse wheel button toggles staring (a small zoom): while on and looking at a giantess, the staring meter counts (shown in the pause menu).");
            StareGrowth = Cfg.Bind("HUD", "StareGrowth", true, "While you stare at her, her growth bar fills faster (her passive growth is boosted more and more the longer one stare lasts, scaled by your staring rank: none as a Passer-by, full at the top); a new rank or achievement gives her a blessing-sized burst of growth.");
            StareDialogue = Cfg.Bind("HUD", "StareDialogue", true, "After a while of staring she notices and says one of her own staring lines.");
            StareZoomStrength = Range("HUD", "StareZoomStrength", 100f, 0f, 100f, "How much of the earned staring zoom to use, in % (the zoom itself grows with your rank: 55° at first, 10° at the top).");
            FeelEnabled = Cfg.Bind("Feel", "Show", true, "Bottom-left: how warm it feels to you and how your body copes.");
            HeatGameplay = Cfg.Bind("Feel", "HerHeatEffects", true, "Her body heat builds up on the map, draws wind towards her and warms her footprints (what it does to you: Survival).");
            // Off unless you want them. New names (they were in [Feel], on), so that they start switched off for everybody.
            ColdGameplay = Cfg.Bind("Survival", "ColdEffects", false, "The cold slows you a little and your stamina refills slower; lasting frostbite or a deeply chilled body kills you (you come back as after any death).");
            FrostScreen = Cfg.Bind("Survival", "FrostScreen", false, "Frost creeps in from the screen edges as you get cold.");
            ColdShiver = Cfg.Bind("Survival", "ColdShiver", false, "The view shivers when your body is chilled (hypothermia).");
            HeatDanger = Cfg.Bind("Survival", "HeatEffects", false, "Too much of her heat makes you faint (screen effect only, no damage), and standing in a very hot footprint wears your shield down.");
            BodyProbeOn = Cfg.Bind("Debug", "BodyProbe", false, "Developer tool: F8 measures the giantess models in the level and writes their proportions to the log; also turns on the measuring logs of the F9 line-up and the true-scale check.");
            QuakeDelayOn = Cfg.Bind("Feel", "QuakeDelay", true, "Her far steps reach you late, as over the real distance: you see the step, then the ground shakes (ground wave, QuakeWaveSpeed), then you hear it (speed of sound).");
            PauseRulerOn = Cfg.Bind("PausePanel", "SizeTape", true, "A measuring tape beside her picture in the pause menu: her height and the well-known heights she has reached.");
            HoloScaleOn = Cfg.Bind("HUD", "HoloTape", false, "A holographic measuring tape beside the giantess you look at: her height, metre ticks and the well-known heights she has reached.");
            LineupKey = Cfg.Bind("HUD", "LineupKey", KeyCode.F9, "Line-up: copies of the giantesses in the level at their natural size (the configured heights, barefoot, no hat) stand beside you with a measuring tape. Press again to remove them (None = off).");
            HoloBuildingOn = Cfg.Bind("HUD", "HoloTapeBuilding", true, "With the holographic tape (H) and you at her size (J) both on: the building closest to her height stands beside her as a hologram, at its real size.");
            HoloThrowOn = Cfg.Bind("HUD", "HoloTableThrow", true, "Beside you at her size (J): a small Earth with the path of her fantasy throw over it, once she throws farther than 100 km.");
            HoloTableKey = Cfg.Bind("HUD", "HoloTableKey", KeyCode.J, "You at her size: the well-known things she has outgrown as small holograms in front of you, shrunk the way she sees them (press again to switch off; None = off).");
            HoloKey = Cfg.Bind("HUD", "HoloTapeKey", KeyCode.H, "Key that switches the holographic measuring tape on and off (None = settings only).");
            LevelReportOn = Cfg.Bind("HUD", "LevelReport", true, "When the mission is complete, a report in the middle of the screen: how big she grew, her steps, stomps, jumps and strongest quake, how far you walked, the coldest and hottest you felt.");
            Mushrooms = Cfg.Bind("Feel", "Mushrooms", true, "Hold one of the game's (rare) mushrooms and press Use to eat it: the world shimmers in rainbow colours for 90 s and the cold cannot touch you meanwhile.");
            HeatModelSetting = Cfg.Bind("Feel", "HerHeatModel", HeatModel.Real, "Her body heat on the map: Real = whale-like slow metabolism (hardly felt), Fantasy = every cell works like ours (her heat builds up, she can overheat).");
            FeelOnChange = Cfg.Bind("Feel", "OnlyOnChange", true, "Show the bottom-left panel only when your state changes, while a giantess warms or blows on you, or when it is dangerous.");
            BodyTimeScale = Range("Feel", "BodyTimeScale", 5f, 1f, 100f,
                "How fast your body heats up and chills compared to real time (the game day is ~80× faster).");
            HerSweat = Cfg.Bind("Feel", "HerSweat", true, "Her sweat reaches you: rain from her sweat plume and showers shaken off her legs when she steps.");
            SweatDropsOn = Cfg.Bind("Feel", "BigSweatDrops", false, "Big sweat drops fall from her feet, calves and hands while she drips (the giant-feet level's drops, harmless; not realistic – real drops stay ~5 mm).");
            SteamOn = Cfg.Bind("Feel", "Steam", false, "Visible steam in cool air: from her sweating body and her hot footprints (uses the game's footstep smoke; off by default for performance).");
            PlayerBreath = Cfg.Bind("Feel", "YourBreath", false, "With Steam on: your own breath shows in front of your face in cool air.");
            PrintGlow = Cfg.Bind("Feel", "GlowingPrints", true, "Footprints hotter than ~525 °C glow red to orange and fade as they cool (big stomps, or heels).");
            HerBreath = Cfg.Bind("Feel", "HerBreath", false, "Her breath on you: warm, humid air and wind in front of her mouth, and with Steam on a visible cloud in cool air.");
            BaseWind = Range("Feel", "BaseBreeze", 0f, 0f, 15f, "Everyday breeze in m/s (stronger higher up and in rain). 0 = still air.");
            AmbientOffsetC = Range("Feel", "AirTemperatureOffset", 0f, -30f, 30f, "Shift the map's air temperature (°C). The base follows the map and the time of day.");
            TipPosition = Cfg.Bind("HUD", "PopupPosition", RealityCheck.TipPosition.AboveDialogue, "Where the fun-fact popup appears (default: just above the dialogue box).");
            TickerInterval = Range("HUD", "FunFactEverySeconds", 40f, 5f, 600f, "Seconds between two fun facts.");

            PanelEnabled = Cfg.Bind("PausePanel", "Show", true, "Show the comparison panel in the pause menu.");

            // Natural (k = 1) body of each character. The game does not state them – edit to taste.
            AkipoHeight = Range("Bodies", "AkipoHeight", 1.62f, 1.3f, 2.2f, "Akipo's natural height in metres.");
            AkipoMass = Range("Bodies", "AkipoMass", 55f, 35f, 120f, "Akipo's natural weight in kg (her bust included).");
            RedHeight = Range("Bodies", "RedTwinHeight", 1.72f, 1.3f, 2.2f, "Red Twin's natural height in metres.");
            RedMass = Range("Bodies", "RedTwinMass", 68f, 35f, 120f, "Red Twin's natural weight in kg (her bust included).");
            BlueHeight = Range("Bodies", "BlueTwinHeight", 1.70f, 1.3f, 2.2f, "Blue Twin's natural height in metres.");
            BlueMass = Range("Bodies", "BlueTwinMass", 66f, 35f, 120f, "Blue Twin's natural weight in kg (her bust included).");
            AkipoBust = Range("Bodies", "AkipoBustKg", 1.1f, 0.1f, 5f, "Weight of one breast in kg at natural size (anime proportions).");
            RedBust = Range("Bodies", "RedTwinBustKg", 2.5f, 0.1f, 5f, "Weight of one breast in kg at natural size.");
            BlueBust = Range("Bodies", "BlueTwinBustKg", 2.5f, 0.1f, 5f, "Weight of one breast in kg at natural size.");
            PlayerHeight = Range("Bodies", "PlayerHeight", 1.70f, 1.3f, 2.2f, "Your height in metres (the comparison reference). The game's player is 1.70 m (eyes 1.58 m up).");
            CameraFollowsHeight = Cfg.Bind("Bodies", "CameraFollowsHeight", false, "Move your camera to the eye height of PlayerHeight (the game's player is 1.70 m). Only the view moves: your body and collisions stay the game's.");
            PlayerMass = Range("Bodies", "PlayerMass", 75f, 35f, 160f, "Your weight in kg.");
            QuakeWaveSpeed = Range("Feel", "QuakeWaveSpeed", 1500f, 300f, 6000f, "How fast her step's ground wave travels, m/s (loose soil ~300, packed ground ~1500, solid rock ~3000-6000).");

            Cfg.SettingChanged += (_, __) => 
            {
                HudPanel.Invalidate(); HudPatch.Clear();
                try { PausePanel.SettingsChanged(); PauseRuler.SettingsChanged(); }
                catch (System.Exception e) { Log.LogWarning("Pause menu refresh: " + e.Message); }
            };
            // Own host object: the BepInEx manager object does not get Update calls in this game.
            var host = new GameObject("RealityCheck_Host") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<Shiver>();
            host.AddComponent<SweatDrops>();
            host.AddComponent<StareZoom>();
            host.AddComponent<Steam>();
            host.AddComponent<Glow>();
            host.AddComponent<JumpWatch>();
            host.AddComponent<Mushroom>();
            host.AddComponent<BodyProbe>();   // debug (off by default): F8 writes her measured proportions to the log
            host.AddComponent<LevelReport>();
            host.AddComponent<HoloScale>();
            host.AddComponent<HoloTable>();
            host.AddComponent<Lineup>();
            new Harmony(Guid).PatchAll(typeof(Plugin).Assembly);
            Log.LogInfo($"{Name} {Version} loaded");
        }

        private ConfigEntry<float> Range(string section, string key, float def, float min, float max, string desc) =>
            Cfg.Bind(section, key, def, new ConfigDescription(desc, new AcceptableValueRange<float>(min, max)));

        // feet measured on the bare models with the F9 line-up (2026-12-21): length / height, width / length
        internal static (float height, float mass, string name, double footL, double footW) BodyOf(CharacterType c) => c switch
        {
            // her body plus what she wears now (outfit, skirt, shoes)
            CharacterType.RedTwin => (RedHeight.Value, RedMass.Value + Clothes.Kg(c), "Solana", 0.120, 0.41),
            CharacterType.BlueTwin => (BlueHeight.Value, BlueMass.Value + Clothes.Kg(c), "Selena", 0.120, 0.41),
            _ => (AkipoHeight.Value, AkipoMass.Value + Clothes.Kg(c), "Akipo", 0.129, 0.38),
        };

        internal static float BustOf(string name) =>
            name == "Solana" ? RedBust.Value : name == "Selena" ? BlueBust.Value : AkipoBust.Value;

        /// <summary>
        /// Your size factor: 1 normally, below 1 when shrunk (shrink house, enchantments, mods).
        /// The game scales the player's transform (PlayerDriver.UpdatePlayerScale), so read that.
        /// </summary>
        internal static double PlayerScale()
        {
            var p = PlayerDriver.LocalPlayer;
            if ((object)p == null || p == null) return 1;
            float sc = p.transform.localScale.y;
            return float.IsNaN(sc) || sc <= 0 ? 1 : System.Math.Max(0.001, System.Math.Min(100, sc));
        }

        /// <summary>Your current height (m) and weight (kg), shrinking included.</summary>
        internal static double YouHeight => PlayerHeight.Value * PlayerScale();
        internal static double YouMass { get { double sc = PlayerScale(); return PlayerMass.Value * sc * sc * sc; } }

        /// <summary>Height in metres as the game shows it; the lobby has no LootZoneManager, so use its default 30 m per scale unit.</summary>
        internal static float HeightOf(Giantess g)
        {
            float h = LootZoneManager.Instance != null ? g.GetScaleInMeters : g.scale * 30f;
            if (SizeDisplay.Value == SizeShown.Real) h *= (float)TrueScale.Ratio(g);
            return float.IsNaN(h) || h < 0.01f ? 0.01f : h;   // never 0: spawning or not yet scaled
        }

        /// <summary>Metres (as this mod shows them) per Unity unit: exactly 1 with real heights (the world is built in
        /// metres), else the game's metre, about 1.6 (0 if there is no giantess to measure).</summary>
        internal static double MetresPerUnit()
        {
            if (SizeDisplay.Value == SizeShown.Real) return 1;
            foreach (var g in PausePanel.Giantesses()) { double r = TrueScale.Ratio(g); if (r > 0) return 1 / r; }
            return 0;
        }

        /// <summary>The same for this giantess (Akipo's and the twins' models differ a little).</summary>
        internal static double MetresPerUnit(Giantess g) => SizeDisplay.Value == SizeShown.Real ? 1 : 1 / TrueScale.Ratio(g);

        /// <summary>Her real height in metres (= units), whatever the display setting.</summary>
        internal static double RealHeightOf(Giantess g)
        {
            float h = LootZoneManager.Instance != null ? g.GetScaleInMeters : g.scale * 30f;
            return h * TrueScale.Ratio(g);
        }

        internal static CharacterType CharacterOf(Giantess g)
        {
            var d = g.dialogue;
            return d != null ? d.character : CharacterType.Akipo;
        }
    }
}
