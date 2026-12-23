namespace RealityCheck
{
    internal enum SizeShown { Game, GameAndReal, Real }

    /// <summary>
    /// The game's size number (scale × meterPerScale, 30) runs about 1.6× larger than its own world, which is
    /// built in true metres (house doors 2.08 units, your eyes 1.58 units up). Her real height is her model's
    /// standing height in units, crown to soles.
    /// </summary>
    internal static class TrueScale
    {
        internal static bool Skip(string n)
        {
            n = n.ToLowerInvariant();
            return n.Contains("shoe") || n.Contains("heel") || n.Contains("sock") || n.Contains("boot") || n.Contains("sandal")
                || n.Contains("slipper") || n.Contains("geta") || n.Contains("pokkuri") || n.Contains("hat") || n.Contains("cap")
                || n.Contains("helmet") || n.Contains("hood") || n.Contains("crown");
        }

        /// <summary>
        /// Her standing height in units for scale 1. Fixed numbers, measured on the whole barefoot models with F9 (beta 1.0.3, docs/SCALE_SURVEY.md):
        /// measuring in the game depended on her footwear: with heels the legs or feet belong to the shoe and were left out (11.5 instead of 19.35).
        /// </summary>
        internal static float UnitsPerScale(Giantess g)
        {
            switch (Plugin.CharacterOf(g))
            {
                case CharacterType.RedTwin: return 18.3f;
                case CharacterType.BlueTwin: return 18.35f;
                default: return 19.35f;
            }
        }

        internal static float GameMetresPerScale() => LootZoneManager.Instance != null ? LootZoneManager.Instance.meterPerScale : 30f;

        /// <summary>Real metres per game metre for her (about 0.62).</summary>
        internal static double Ratio(Giantess g)
        {
            float mps = GameMetresPerScale();
            return mps > 0 ? UnitsPerScale(g) / mps : 1;
        }
    }
}
