using System;

namespace RealityCheck
{
    /// <summary>
    /// How deep she stands in real ground, and how deep she would float in a liquid. Standing still, both feet down.
    /// Soil: Terzaghi/Vesic bearing capacity with shape factors. Rock: Carter-Kulhawy lower bound with the Hoek-Brown
    /// strength of jointed rock; it grows with the weight of the ground around, so every hole has a bottom.
    /// The sources are in docs/SCIENCE.md. Pure C#, no Unity dependency.
    /// </summary>
    public sealed partial class SizeStats
    {
        public sealed class Layer
        {
            public double depth;                    // bottom, m
            public string en;
            public double weight;                   // N/m³
            public double c, tan, nc, nq, ng;       // soil: cohesion (Pa), tan φ, bearing factors
            public double most = double.MaxValue;   // Pa: the grains themselves are crushed above this
            public double strength, mb, s, a;       // rock: strength of a sound piece (Pa), Hoek-Brown constants of the jointed mass
            public double stiff, squeeze;           // Pa, and the share of its thickness it can lose at most
        }

        private static Layer Soil(double depth, string en, double weight, double c, double phi, double nc, double nq, double ng, double stiff, double squeeze) =>
            new Layer { depth = depth, en = en, weight = weight, c = c, tan = Math.Tan(phi * Math.PI / 180), nc = nc, nq = nq, ng = ng, stiff = stiff, squeeze = squeeze };

        /// <param name="gsi">Geological Strength Index: 100 = no joints, ~30 = broken up</param>
        private static Layer Rock(double depth, string en, double weight, double strength, double gsi, double mi, double stiff, double squeeze) =>
            new Layer
            {
                depth = depth, en = en, weight = weight, strength = strength, stiff = stiff, squeeze = squeeze,
                mb = mi * Math.Exp((gsi - 100) / 28), s = Math.Exp((gsi - 100) / 9),
                a = 0.5 + (Math.Exp(-gsi / 15) - Math.Exp(-20 / 3.0)) / 6,
            };

        /// <summary>A typical ground, from the surface down (depth = bottom of the layer, m).</summary>
        public static readonly Layer[] Ground = MakeGround();
        private static Layer[] MakeGround()
        {
            var gravel = Soil(20, "dense gravel", 21e3, 0, 38, 61.4, 48.9, 78, 150e6, 0.2);
            gravel.most = 50e6;
            return new[]
            {
                Soil(0.3, "topsoil", 17e3, 5e3, 25, 20.7, 10.7, 10.9, 5e6, 0.4),
                Soil(3, "firm clay", 19e3, 50e3, 0, 5.14, 1, 0, 10e6, 0.3),
                gravel,
                Rock(60, "weathered rock", 24e3, 25e6, 30, 32, 1.5e9, 0.05),
                Rock(double.PositiveInfinity, "granite bedrock", 26.5e3, 150e6, 75, 32, 45e9, 0.02),
            };
        }

        private const double FootShape = 0.38;   // width / length, for the shape factors

        /// <summary>What one layer can carry (Pa) under a sole of this width, with this much ground weighing on it (Pa).</summary>
        private static double Bearing(Layer l, double above, double width, double z)
        {
            if (l.strength > 0)
            {
                double held = above + l.strength * Math.Pow(l.mb * above / l.strength + l.s, l.a);   // squeezed from the sides by the rock next to the sole
                return held + l.strength * Math.Pow(l.mb * held / l.strength + l.s, l.a);
            }
            double q = l.c * l.nc * (1 + FootShape * l.nq / l.nc) * (1 + 0.4 * Math.Atan(z / width)) + above * l.nq * (1 + FootShape * l.tan) + 0.5 * l.weight * width * l.ng * (1 - 0.4 * FootShape);
            return Math.Min(l.most, q);
        }

        /// <summary>What the ground carries (Pa) under a sole at depth z. The ground gives way about one sole width deep:
        /// the layers in that zone count by their thickness, the weak ones the most (harmonic mean).</summary>
        public static double BearingAt(double z, double width)
        {
            double above = 0, top = 0, give = 0, end = z + width;
            foreach (var l in Ground)
            {
                double from = Math.Max(top, z), to = Math.Min(l.depth, end);
                if (to > from) give += (to - from) / width / Bearing(l, above + (from - top) * l.weight, width, z);
                if (l.depth >= end) break;
                above += (l.depth - top) * l.weight;
                top = l.depth;
            }
            return 1 / give;
        }

        /// <summary>How much the ground under the sole is pressed together (m): the pressure spreads out 2:1 with depth.</summary>
        private static double Squeezed(double z, double pressure, double width)
        {
            double sum = 0, top = 0;
            foreach (var l in Ground)
            {
                double from = Math.Max(top, z), to = Math.Min(l.depth, z + 3 * width);
                const int parts = 6;
                for (int i = 0; i < parts && to > from; i++)
                {
                    double d = (to - from) / parts, x = from + (i + 0.5) * d - z;
                    double p = pressure / ((1 + x / width) * (1 + x * FootShape / width));
                    sum += d * l.squeeze * p / (p + l.stiff * l.squeeze);
                }
                top = l.depth;
                if (top >= z + 3 * width) break;
            }
            return sum;
        }

        /// <summary>How deep a sole of this width and pressure ends up, and the layer it rests in.</summary>
        /// <param name="share">the share of the sole that touches flat ground (thin heels: little)</param>
        /// <param name="lift">m: this deep in the ground the whole sole carries, the heel has gone in</param>
        /// <param name="step">the rest of the sole comes down at once (the board of a geta), not bit by bit (the arch of a heeled shoe)</param>
        public static (double depth, int layer) SinkDepth(double pressurePa, double footWidth, double share = 1, double lift = 0, bool step = false)
        {
            double Touch(double z) => share >= 1 || lift <= 0 ? 1 : z >= lift ? 1 / share : step ? 1 : 1 + (1 / share - 1) * z / lift;   // × the area on flat ground
            double Width(double z) => footWidth * Math.Sqrt(Math.Min(1, share * Touch(z)));
            bool Holds(double z) => BearingAt(z, Width(z)) * Touch(z) >= pressurePa;
            double lo = 0, hi = 0;
            if (!Holds(0))
            {
                for (hi = 0.001; !Holds(hi) && hi < 1e5; hi *= 1.15) lo = hi;
                for (int i = 0; i < 25; i++) { double mid = (lo + hi) / 2; if (Holds(mid)) hi = mid; else lo = mid; }
            }
            double depth = hi + Squeezed(hi, pressurePa / Touch(hi), Width(hi));
            int layer = 0;
            while (layer < Ground.Length - 1 && depth >= Ground[layer].depth) layer++;
            return (depth, layer);
        }

        public (double depth, int layer) SinkDepth() => SinkDepth(GroundPressurePa, FootWidth, ShoeArea, ShoeLift, ShoeStep);

        // --- Liquids: Archimedes. She sinks until the liquid she pushes away weighs as much as she does. ---
        public const double LavaDensity = 2600;        // kg/m³, molten basalt
        public const double QuicksandDensity = 1900;   // sand and water, shaken loose

        // share of her volume below each height (de Leva 1996, women; arms hanging, heights as measured on the game's models)
        private static readonly (double height, double share)[] Below = { (0, 0), (0.039, 0.026), (0.335, 0.122), (0.565, 0.418), (0.82, 0.933), (1, 1) };

        /// <summary>How deep she floats upright, as a share of her height: the same at any size.</summary>
        public static double FloatShare(double density)
        {
            double part = Math.Min(1, BodyDensity / density);
            for (int i = 1; i < Below.Length; i++)
                if (part <= Below[i].share)
                    return Below[i - 1].height + (Below[i].height - Below[i - 1].height) * (part - Below[i - 1].share) / (Below[i].share - Below[i - 1].share);
            return 1;
        }
    }
}
