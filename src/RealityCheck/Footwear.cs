namespace RealityCheck
{
    /// <summary>
    /// What she wears on her feet changes how she meets the ground. Estimates from real shoes:
    /// area = share of the bare sole that touches the ground. In heels only the ball of the foot (narrowed by
    /// the shoe) and the heel tip touch: the higher and thinner the heel, the less – a stiletto ~20%.
    /// insulation = share of her sole's warmth the shoe holds back, sweat = share of her sole's sweat
    /// that reaches the ground.
    /// </summary>
    internal static class Footwear
    {
        /// <summary>How much her footwear lifts her, in metres at her natural size. Measured on the models (2026-12-21):
        /// the twins have own heel skeletons (hips 7 cm higher), Akipo is lifted by the shoe's yOffset (~8.8 cm a unit).</summary>
        /// <summary>Short note for a height that includes the lift ("with heels"), or null when she stands flat.</summary>
        internal static string LiftNote(Giantess g)
        {
            if (LiftM(g) < 0.02) return null;
            ShoeType t;
            try { t = g.variation.currentShoeVariation.shoeType; } catch { return null; }
            switch (t)
            {
                case ShoeType.Geta: case ShoeType.HeelGeta: return "with geta";
                case ShoeType.Pokkuri: return "with pokkuri";
                case ShoeType.Boots: return "with boots";
                default: return "with heels";
            }
        }

        internal static double LiftM(Giantess g)
        {
            ShoeType t;
            try { t = g.variation.currentShoeVariation.shoeType; } catch { return 0; }
            bool akipo = Plugin.CharacterOf(g) == CharacterType.Akipo;
            switch (t)
            {
                case ShoeType.NightHeels: return 0.100;
                case ShoeType.HeelTall: return akipo ? 0.096 : 0.116;
                case ShoeType.HeelGeta: return 0.084;
                case ShoeType.Geta: return 0.062;
                case ShoeType.Pokkuri: return 0.044;
                case ShoeType.SchoolShoes: return 0.009;
                case ShoeType.NormalHeel: case ShoeType.CuteHeels: case ShoeType.Boots: return 0.070;
                default: return 0;
            }
        }

        internal static (double area, double insulation, double sweat, string name) Of(Giantess g)
        {
            ShoeType t;
            try { t = g.variation.currentShoeVariation.shoeType; }
            catch { return (1, 0, 1, "bare feet"); }
            switch (t)
            {
                case ShoeType.Bare: return (1.0, 0.0, 1.0, "bare feet");
                case ShoeType.Socks: return (1.0, 0.3, 0.4, "socks");
                case ShoeType.Slippers: return (0.95, 0.6, 0.0, "slippers");
                case ShoeType.Sandals: return (0.9, 0.5, 0.1, "sandals");
                case ShoeType.SchoolShoes: return (0.85, 0.8, 0.0, "school shoes");
                case ShoeType.Boots: return (0.9, 0.85, 0.0, "boots");
                case ShoeType.Pokkuri: return (0.6, 0.9, 0.0, "pokkuri");
                case ShoeType.Geta: return (0.35, 0.85, 0.0, "geta");
                case ShoeType.HeelGeta: return (0.25, 0.85, 0.0, "heeled geta");
                case ShoeType.NormalHeel:
                case ShoeType.CuteHeels: return (0.3, 0.8, 0.0, "heels");
                case ShoeType.NightHeels: return (0.25, 0.8, 0.0, "high heels");
                case ShoeType.HeelTall: return (0.2, 0.8, 0.0, "tall heels");
                default: return (1.0, 0.0, 1.0, "bare feet");
            }
        }

        /// <summary>Her stats with her footwear: smaller contact area → more ground pressure.</summary>
        internal static SizeStats Apply(SizeStats s, Giantess g)
        {
            if (s == null || g == null) return s;
            var f = Of(g);
            s.SoleArea *= f.area;
            s.GroundPressurePa /= f.area;
            s.ShoeArea = f.area;
            s.ShoeLift = LiftM(g) * s.K;
            s.ShoeStep = f.name == "geta";
            s.ShoeInsulation = f.insulation;
            s.ShoeSweat = f.sweat;
            s.ShoeName = f.name;
            return s;
        }
    }
}
