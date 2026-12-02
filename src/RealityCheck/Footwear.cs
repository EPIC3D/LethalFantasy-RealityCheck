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
            s.ShoeInsulation = f.insulation;
            s.ShoeSweat = f.sweat;
            s.ShoeName = f.name;
            return s;
        }
    }
}
