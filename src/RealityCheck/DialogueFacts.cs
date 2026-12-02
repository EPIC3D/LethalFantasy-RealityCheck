using System;
using System.Collections.Generic;
using HarmonyLib;

namespace RealityCheck
{
    /// <summary>
    /// Fun facts that answer what a giantess just said. DialogueManager.SetupNextString runs once per
    /// shown line; lastExpression.text is the line's localization key. Lines with an "_R" key ending in
    /// the Blue twin's set are Solana teasing Selena – the fact is about Selena.
    /// </summary>
    [HarmonyPatch(typeof(DialogueManager), nameof(DialogueManager.SetupNextString))]
    internal static class DialogueFacts
    {
        private const double MoonDistanceM = 384_400_000, SunDistanceM = 149_600_000_000;
        private const double Reach = 1.37;   // on tiptoe, arms up: ~1.37 × her height

        private static readonly Dictionary<string, (string who, Func<string, SizeStats, WeightUnits, string> fact)> Lines =
            new Dictionary<string, (string, Func<string, SizeStats, WeightUnits, string>)>
        {
            // Sky and space
            ["BLUETWIN_DIALOGUE_IDLE_NIGHTTIME_3_3"] = ("Selena", (n, s, u) => GrabFrom(n, s, u, MoonDistanceM, "the moon",
                "Earth would be a ball under her foot – and her big toe as big as the Moon itself.")),
            ["AKIPO_DIALOGUE_LEVELSTART_DAWN_3_2"] = ("Akipo", (n, s, u) => GrabFrom(n, s, u, SunDistanceM, "the Sun",
                "The Sun itself would be smaller than her fingernail.")),
            ["BLUETWIN_DIALOGUE_GROW_END_11_3"] = ("Selena", (n, s, u) =>
                $"To collapse like a star, {Hud(n)} would need 1.4 Suns of mass – she's {Fmt.Num(2.8e30 / s.Mass)}× too light."),
            ["BLUETWIN_DIALOGUE_LEVELSTART_DUSK_FIRST_2_1"] = ("Selena", (n, s, u) =>
                $"{Hud(n)}'s pupils open {Fmt.Length(0.007 * s.K, u)} wide – like a telescope; every star looks {Fmt.Num(s.K * s.K)}× brighter to her."),

            // Height and air
            ["AKIPO_DIALOGUE_GROW_END_53_3"] = ("Akipo", (n, s, u) => s.Height >= 8849
                ? $"{Hud(n)} is {Fmt.Num(s.Height / 8849)}× as tall as Mount Everest."
                : $"{Hud(n)} is {Fmt.LikeHeight(s.Height)} tall – Mount Everest is still {Fmt.Num(8849 / s.Height)}× taller."),
            ["AKIPO_DIALOGUE_GROW_END_29_2"] = ("Akipo", (n, s, u) =>
                $"At {Hud(n)}'s head: {CloudLayer(s.EyeHeight)}, {Fmt.Temp(SizeStats.AirTemperatureC(s.EyeHeight), u)}, and {Fmt.Num(100 * SizeStats.PressureRatio(s.EyeHeight))}% of sea-level air."),
            ["AKIPO_DIALOGUE_GROW_END_33_2"] = ("Akipo", (n, s, u) =>
                "A small fluffy cloud weighs about 500 t – as much as a jumbo jet – yet it floats."),
            ["BLUETWIN_DIALOGUE_GROW_END_14_2"] = ("Selena", (n, s, u) =>
                $"{Fmt.Num(100 * (1 - SizeStats.PressureRatio(s.EyeHeight)))}% of all the air on Earth is below {Hud(n)}'s head."),
            ["BLUETWIN_DIALOGUE_GROW_END_16_1"] = ("Selena", (n, s, u) =>
                $"From {Hud(n)}'s eyes the horizon is {Fmt.Length(s.HorizonKm * 1000, u)} away."),
            ["AKIPO_DIALOGUE_TITLE_RANDOM_4"] = ("Akipo", (n, s, u) => s.Height >= 11_000
                ? $"Even airliners cruise below {Hud(n)}'s head."
                : s.Height >= 1_000 ? $"Most birds fly below 1 km – {Hud(n)} is taller than their whole sky."
                : $"Most birds fly below 1 km – {Hud(n)}'s head is in their sky."),
            ["BLUETWIN_DIALOGUE_LARGEMODE_REPEAT_4_1"] = ("Selena", (n, s, u) => s.HeatRealW >= SizeStats.CloudPowerW
                ? $"She already is (fantasy): {Hud(n)}'s body heat, {PausePanel.Power(s.HeatRealW)}, would build its own cumulus cloud."
                : $"Not yet: {Hud(n)}'s body heat ({PausePanel.Power(s.HeatRealW)}, fantasy) is still too weak to build a cloud."),

            // Body
            ["AKIPO_DIALOGUE_GROW_END_66_1"] = ("Akipo", (n, s, u) => Heartbeat(n, s, u)),
            ["BLUETWIN_DIALOGUE_GROW_END_7_1"] = ("Selena", (n, s, u) => Heartbeat(n, s, u)),
            ["AKIPO_DIALOGUE_EVENT_HUG_HEARTBEAT_2"] = ("Akipo", (n, s, u) => Heartbeat(n, s, u)),
            ["AKIPO_DIALOGUE_BLESSING_CHEST_3_1"] = ("Akipo", (n, s, u) =>
                $"{Hud(n)} really does have a big heart: as big as {Fmt.LikeLength(0.12 * s.K)}, weighing {Fmt.Mass(0.25 * K3(s), u)} – like {Fmt.LikeMass(0.25 * K3(s))}."),
            ["REDTWIN_DIALOGUE_ATTACK_STOMP_SURVIVE_4_2"] = ("Solana", (n, s, u) =>
                $"{Hud(n)} weighs {Fmt.Mass(s.Mass, u)} – like {Fmt.LikeMass(s.Mass)}."),
            ["BLUETWIN_DIALOGUE_ATTACK_STOMP_TOOSMALL_1_3"] = ("Selena", (n, s, u) => s.Mass >= 4e11
                ? $"By weight too: {Hud(n)} outweighs all 8 billion people on Earth together, {Fmt.Num(s.Mass / 4e11)}×."
                : $"By weight, all 8 billion people together still outweigh {Hud(n)} {Fmt.Num(4e11 / s.Mass)}×."),
            ["REDTWIN_DIALOGUE_ENDGAME_EXCELLENT_SCORE_1_1"] = ("Solana", (n, s, u) =>
                $"{Hud(n)} would sweat {Fmt.Lake(s.SweatLph(s.HeatRealW) / 1000)} an hour (fantasy)."),
            ["AKIPO_DIALOGUE_TITLE_RANDOM_23"] = ("Akipo", (n, s, u) =>
                $"{Hud(n)}'s sneeze: {Fmt.Speed(4.5 * s.K, u)} – {Fmt.Wind(4.5 * s.K)} – spraying {Fmt.Length(8 * s.K, u)} far."),
            ["BLUETWIN_DIALOGUE_IDLE_NIGHTTIME_1"] = ("Selena", (n, s, u) => 20_000 / s.K < 4_000
                ? $"{Hud(n)}'s big ears hear only up to {Fmt.Num(20_000 / s.K)} Hz – crickets are ultrasound to her, like bats to us."
                : $"{Hud(n)}'s ears still catch the crickets – they chirp at 4 000 Hz."),

            // Ground and sea
            ["AKIPO_DIALOGUE_WALKING_WARN_10"] = ("Akipo", (n, s, u) =>
                $"{Hud(n)}'s steps shake like an M{s.StepMagnitude:0.0} quake – felt {Fmt.Length(s.StepFeltDistance, u)} away."),
            ["AKIPO_DIALOGUE_TITLE_RANDOM_10"] = ("Akipo", (n, s, u) => s.Height * 0.28 >= 11_000
                ? $"Even the deepest ocean trench (11 km) wouldn't reach {Hud(n)}'s knees."
                : $"The average ocean (3.7 km deep) would reach {Hud(n)}'s {BodyLevel(3700 / s.Height)}."),
            ["BLUETWIN_DIALOGUE_TITLE_RANDOM_10_1"] = ("Selena", (n, s, u) =>
            {
                // Toppling over: her head hits at ~√(3·g·h); the head is ~8% of her mass, ~13% of her height wide.
                double d = HudPanel.FallCrater(s, 0.08, Math.Sqrt(3 * SizeStats.G * s.Height), 0.13 * s.Height);
                return $"If {Hud(n)} fell on her face, she'd leave a {Fmt.Length(d, u)} crater – " +
                       (d >= 5_000 ? "like a big meteor crater." : $"{Fmt.LikeLength(d)}.");
            }),
            ["AKIPO_DIALOGUE_FOOTGRAB_LETGO_STAM_7"] = ("Akipo", (n, s, u) =>
                $"Climbing {Hud(n)} means {Fmt.Length(s.Height, u)} up – {Fmt.LikeHeight(s.Height)}."),

            // Teasing lines from Solana to Selena (neutral numbers only)
            ["BLUETWIN_DIALOGUE_CRUCIBLE_NEARLYFULL_4_R"] = ("Selena", (n, s, u) => Bust(n, s, u)),
            ["BLUETWIN_DIALOGUE_ENDGAME_CHASE_END_RESULT_1_2_R"] = ("Selena", (n, s, u) => Bust(n, s, u)),
            ["BLUETWIN_DIALOGUE_TITLE_RANDOM_10_R"] = ("Selena", (n, s, u) => Bust(n, s, u)),
            ["BLUETWIN_DIALOGUE_HOUSE_IDLE_7_R"] = ("Selena", (n, s, u) =>
                $"As an umbrella, {Hud(n)}'s chest would keep {Fmt.Area(0.03 * s.Height * s.Height, u)} dry – room for {Fmt.Num(0.03 * s.Height * s.Height / 0.35)} people."),
            ["REDTWIN_DIALOGUE_ATTACK_EARLY_MISS_4_1"] = ("Solana", (n, s, u) =>
            {
                double you = Plugin.YouMass / K3(s);
                return $"To {Hud(n)} you weigh {Fmt.Mass(you, u)} – like {Fmt.LikeMass(you)}" +
                       (you < 5e-6 ? ". She really can't feel you." : you < 5e-5 ? ". Only if you move." : ". She could feel you if she tried.");
            }),
        };

        [HarmonyPostfix]
        private static void Postfix(DialogueManager __instance)
        {
            try
            {
                string key = __instance?.lastExpression.text;
                if (key != null) try { Steam.Talk(__instance.lastExpression.character, Localization.GetString(key)); } catch { }   // her words steam in the cold
                if (key == null || !Lines.TryGetValue(key, out var entry)) return;
                foreach (var (n, s) in PausePanel.Current())
                    if (n == entry.who && s.Height > 0) { HudPanel.Announce(entry.fact(n, s, Plugin.Units.Value)); return; }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Dialogue fact: " + e.Message);
            }
        }

        private static string Hud(string name) => HudPanel.Colored(name);
        private static double K3(SizeStats s) => s.K * s.K * s.K;

        /// <summary>How tall she'd have to be to reach something at distance d (on tiptoe, arms up).</summary>
        private static string GrabFrom(string n, SizeStats s, WeightUnits u, double d, string what, string tail) =>
            $"To really grab {what}, {Hud(n)} would have to be {Fmt.Length(d / Reach, u)} tall – {Fmt.Num(d / Reach / s.Height)}× her size now. {tail}";

        /// <summary>Heart rate, and the blood it pumps compared with rivers (5 L/min at natural size, fantasy ×k³).</summary>
        private static string Heartbeat(string n, SizeStats s, WeightUnits u)
        {
            double flow = 5e-3 / 60 * K3(s);
            return $"{Hud(n)}'s heart beats {Fmt.Num(s.HeartRateReal)} times a minute (real) and pumps {Fmt.Num(flow)} m³/s (fantasy) – {River(flow)}.";
        }

        private static string River(double m3s) =>
            m3s < 0.5 ? $"like {Fmt.Num(m3s / 0.03)} fire hoses" : m3s < 5 ? "a mountain stream" : m3s < 100 ? "a small river"
            : m3s < 2_000 ? "a big river" : m3s < 5_000 ? "as much as Niagara Falls" : m3s < 50_000 ? "a giant river"
            : m3s < 400_000 ? "as much as the Amazon" : $"{Fmt.Num(m3s / 209_000)}× the Amazon";

        private static string Bust(string n, SizeStats s, WeightUnits u)
        {
            double kg = Plugin.BustOf(n) * K3(s);
            return $"Each of {Hud(n)}'s breasts would weigh {Fmt.Mass(kg, u)} – like {Fmt.LikeMass(kg)}.";
        }

        private static string CloudLayer(double m) =>
            m < 1_000 ? "below the clouds" : m < 2_500 ? "among fluffy cumulus clouds" : m < 6_000 ? "in the middle cloud layer"
            : m < 12_000 ? "among icy cirrus clouds" : "above all clouds";

        private static string BodyLevel(double fraction) =>
            fraction < 0.05 ? "ankles" : fraction < 0.28 ? "shins" : fraction < 0.5 ? "thighs" : fraction < 0.72 ? "waist"
            : fraction < 0.87 ? "chest" : fraction < 1 ? "chin" : "head – she'd be underwater";
    }
}
