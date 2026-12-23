using System;
using HarmonyLib;

namespace RealityCheck
{
    /// <summary>
    /// The size bar text ("90m") comes from Giantess.GetSizeUIParameters(sizeValue), called every
    /// frame with the bar's smoothed height in metres. Append the matching weight.
    /// </summary>
    [HarmonyPatch(typeof(Giantess), nameof(Giantess.GetSizeUIParameters))]
    internal static class HudPatch
    {
        private static bool failed;
        private static readonly System.Collections.Generic.Dictionary<int, (float next, string text, string real)> cache =
            new System.Collections.Generic.Dictionary<int, (float, string, string)>();

        internal static void Clear() => cache.Clear();

        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]   // after Manabound, which rewrites the text below 24 m
        private static void Postfix(Giantess __instance, float sizeValue, ref ValueTuple<string, float, float> __result)
        {
            if (failed || sizeValue <= 0f) return;
            var mode = Plugin.SizeDisplay.Value;
            if (!Plugin.HudWeight.Value && mode == SizeShown.Game) return;
            try
            {
                // The game asks every frame; the weight text is rebuilt at most once a second per giantess.
                int id = __instance.GetInstanceID();
                float now = UnityEngine.Time.unscaledTime;
                if (!cache.TryGetValue(id, out var c) || now >= c.next)
                {
                    if (cache.Count > 32) cache.Clear();   // old giantesses from earlier scenes
                    var body = Plugin.BodyOf(Plugin.CharacterOf(__instance));
                    double ratio = TrueScale.Ratio(__instance), bare = sizeValue * ratio;
                    double k = (mode == SizeShown.Real ? bare : sizeValue) / body.height;   // weight: from her bare body
                    double real = bare * (1 + Footwear.LiftM(__instance) / body.height);   // shown: standing in her shoes
                    double kg = body.mass * k * k * k;
                    string t = "";
                    string note = Footwear.LiftNote(__instance);
                    string shown = Fmt.Length(real, Plugin.Units.Value) + (note != null ? " <size=75%>" + note + "</size>" : "");
                    if (mode == SizeShown.GameAndReal && ratio != 1) t += "  <size=75%>(real " + Fmt.Length(real, Plugin.Units.Value) + (note != null ? " " + note : "") + ")</size>";
                    if (Plugin.HudWeight.Value) t += "  <size=75%>" + Fmt.Mass(kg, Plugin.Units.Value) + "</size>";
                    c = (now + 0.25f, t, mode == SizeShown.Real && ratio != 1 ? shown : null);   // 4 Hz: the bar's number moves smoothly
                    cache[id] = c;
                }
                if (c.real != null) __result.Item1 = c.real;   // the real number in the game's place
                __result.Item1 += c.text;
            }
            catch (Exception e)
            {
                failed = true; // never break the game's HUD
                Plugin.Log.LogError("HUD weight disabled: " + e);
            }
        }
    }
}
