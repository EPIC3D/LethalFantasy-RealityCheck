using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Small public API for other mods (LetItSnow): readings of the temperature model, and an external
    /// temperature offset they may set (e.g. a cold winter while snow is on). Read-only otherwise.
    /// </summary>
    public static class Api
    {
        /// <summary>Extra shift of the outdoor air temperature (°C), added to the map's base and the user's offset.</summary>
        public static double ExternalOffsetC { get; set; }

        /// <summary>Outdoor air temperature at ground level (°C), without her heat.</summary>
        public static double OutdoorC => Climate.Current().tempC;

        /// <summary>Air temperature where you are (°C), at your height; the air she has warmed is in Warmth.</summary>
        public static double AirAtYouC => FeelPanel.AirC;

        /// <summary>Precipitation at you (mm/h) and whether it falls as snow.</summary>
        public static double PrecipMmPerHour => Precip.MmPerHour;
        public static bool PrecipIsSnow => Precip.Snow;

        /// <summary>The everyday breeze (m/s) set in RealityCheck.</summary>
        public static double BreezeMps => Plugin.BaseWind.Value;

        /// <summary>Metres per world unit (from her body), for converting her radii.</summary>
        public static double MetresPerUnit => FeelPanel.lastMpu;

        /// <summary>
        /// The air each giantess has warmed around her: centre, radius (world units) and the warming at her (°C);
        /// it falls off as 1 / (1 + (d / r)²).
        /// </summary>
        public static IReadOnlyList<(Vector3 pos, float radiusUnits, float warmC)> Warmth => FeelPanel.WarmSpots;

        /// <summary>Warm places on the map (the anvil forge, the cauldron fire): position and felt heat at 1 m (W/m²).</summary>
        public static IEnumerable<(Vector3 pos, float wattsPerM2At1m)> HeatSources => Hearth.Spots();

        /// <summary>
        /// Each giantess: the sweat dripping off her (kg/s, 0 unless she overheats), her height (m) and the area of
        /// one sole (m²) - for water that collects on the map (LetItSnow's flood).
        /// </summary>
        public static IEnumerable<(Giantess g, double dripKgPerS, double heightM, double soleAreaM2)> Sweat
        {
            get
            {
                foreach (var g in PausePanel.Giantesses())
                {
                    if (g == null) continue;
                    var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                    double h = Plugin.HeightOf(g);
                    FeelPanel.HerDrip.TryGetValue(body.name, out double drip);
                    var st = SizeStats.Compute(body.height, body.mass, h, body.footL, body.footW);
                    yield return (g, drip, h, st.SoleArea);
                }
            }
        }

        /// <summary>Her fresh footprints still warmer than the ground: centre, radius (world units), excess heat (°C).</summary>
        public static IEnumerable<(Vector3 pos, float radiusUnits, float heatC)> HotPrints
        {
            get
            {
                double mpu = System.Math.Max(1e-6, FeelPanel.lastMpu);
                foreach (var (p, heat, _) in FeelPanel.HotPrints()) yield return (p.pos, (float)(p.radius / mpu), (float)heat);
            }
        }
    }
}
