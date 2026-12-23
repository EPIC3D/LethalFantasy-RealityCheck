using System;

namespace RealityCheck
{
    /// <summary>Where her throw goes in the Solar System once it leaves the Earth.</summary>
    internal static class HoloSolar
    {
        internal static readonly (string en, double au)[] Planets =
        {
            ("Mercury", 0.387), ("Venus", 0.723), ("Earth", 1), ("Mars", 1.524), ("Jupiter", 5.203), ("Saturn", 9.537), ("Uranus", 19.19), ("Neptune", 30.07),
        };
        private const double EarthOrbit = 29_780;   // m/s, thrown forward along it

        /// <summary>The way of the ball around the Sun: one lap, or out past Neptune.</summary>
        /// <param name="speed">its speed at the ground (air already taken off), m/s, above the escape speed</param>
        /// <returns>the farthest it gets (AU, ∞ = it leaves for good) and the years it takes to Neptune's orbit (0 = never)</returns>
        internal static (double far, double yearsToNeptune) Fly(double speed)
        {
            double left = Math.Sqrt(Math.Max(0, speed * speed - SizeStats.EscapeSpeed * SizeStats.EscapeSpeed));   // what the Earth's pull leaves of it
            double v = (EarthOrbit + left) / EarthOrbit;   // in circular speeds at 1 AU
            const double mu = 4 * Math.PI * Math.PI;       // AU³/year²
            double axis = 1 / (2 - v * v), far = v * v >= 2 ? double.PositiveInfinity : 2 * axis - 1;
            double r = 1, vr = 0, spin = v * 2 * Math.PI, angle = 0, t = 0, neptune = 0;   // spin = r² · angular speed, constant
            for (int i = 0; i < 20000 && angle < 2 * Math.PI && r < 36; i++)
            {
                double dt = 0.0015 * Math.Pow(r, 1.5) / Math.Max(1, v / 1.5);
                vr += (spin * spin / (r * r * r) - mu / (r * r)) * dt;
                r += vr * dt; angle += spin / (r * r) * dt; t += dt;
                if (neptune == 0 && r >= 30.07) neptune = t;
            }
            return (far, neptune);
        }

        /// <summary>How far that is, by the orbits it reaches.</summary>
        internal static string Reach(double au)
        {
            if (double.IsInfinity(au)) return "leaves the Solar System";
            string last = null;
            foreach (var p in Planets) if (p.au > 1 && au >= p.au) last = p.en;
            return last == null ? "circles the Sun, not quite out to Mars" : $"circles the Sun, out past the orbit of {last}";
        }
    }
}
