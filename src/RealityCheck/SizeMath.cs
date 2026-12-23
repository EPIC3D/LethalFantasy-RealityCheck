using System;

namespace RealityCheck
{
    /// <summary>
    /// Square–cube law estimates for a uniformly scaled human body.
    /// k = current height / natural height. Lengths scale with k, areas with k², volume and
    /// mass with k³. All values are rough, order-of-magnitude figures for fun – not science.
    /// Pure C#, no Unity dependency.
    /// </summary>
    public sealed partial class SizeStats
    {
        // --- Constants ---------------------------------------------------------------
        public const double G = 9.81;
        public const double BodyDensity = 985;        // kg/m³ (human body, lungs included)
        public const double BloodDensity = 1060;      // kg/m³
        public const double MmHg = 133.322;           // Pa
        public const double EarthRadius = 6_371_000; // m

        // Reference values at natural size (k = 1).
        public const double FootLengthRatio = 0.152;  // foot length / height: an average person (the game models have smaller feet, see Plugin.BodyOf)
        public const double FootWidthRatio = 0.38;    // foot width / foot length
        public const double SoleFill = 0.72;          // footprint area / (length × width)
        public const double HeartToBrainRatio = 0.19; // vertical heart–brain distance / height
        public const double BaseDiastolicDriveMmHg = 90; // pressure the brain needs on top of the column
        public const double ActiveHeatFluxWm2 = 130;  // walking heat output per skin area
        public const double MaxCoolingWm2 = 700;      // best case sweating/evaporation
        public const double WalkingBoneStressMPa = 25;// peak femur stress while walking
        public const double BoneStrengthMPa = 170;    // cortical bone, compression
        public const double SoilBearingKPa = 200;     // firm soil before the foot sinks in
        public const double GraniteStrengthMPa = 150; // rock is crushed above this
        public const double NerveSpeed = 60;          // m/s, fast motor/sensory fibres
        public const double VoiceF0Hz = 210;          // average adult female voice
        public const double BaseLiftKg = 40;          // what she can lift at natural size
        public const double FingerWidthRatio = 0.0105;// index finger width / height
        public const double DeathZoneM = 8000;
        public const double ThrowSpeed = 18;          // m/s, average woman throwing a baseball
        public const double PlayerThrowSpeed = 25;    // m/s, average adult throwing a baseball
        public const double PlayerLiftKg = 60;        // what you can lift
        public const double SpeedOfSound = 343;
        public const double BallDiameter = 0.074;     // m, baseball
        public const double BallMass = 0.145;         // kg
        public const double TntJoulePerTon = 4.184e9;

        // --- Inputs --------------------------------------------------------------------
        public double BaseHeight, BaseMass, Height;

        // --- Results -----------------------------------------------------------------------
        public double K, Mass, Volume, SurfaceArea;
        public double FootRatio, FootWidthShare;
        public double FootLength, FootWidth, SoleArea, FingerWidth, StepLength, EyeHeight;
        public double GroundPressurePa;
        public double ShoeInsulation, ShoeSweat = 1;   // set by Footwear.Apply
        public double ShoeArea = 1, ShoeLift;          // share of the sole on flat ground; how high the heel or the teeth hold the rest, m
        public bool ShoeStep;
        public string ShoeName = "bare feet";
        public double LiftRealKg, LiftFantasyKg;
        public double WalkSpeedReal, WalkSpeedFantasy, SlowMotion;
        public double BloodPressureMmHg, HeatFluxWm2, HeatFluxKleiberWm2, BoneStressMPa;
        public double NerveDelay, VoiceHz, HeadAirPressure, HorizonKm;
        public double BallSize, BallKg, ImpactRealTnt, ImpactFantasyTnt;
        public double ThrowSpeedReal, ThrowSpeedFantasy;

        /// <param name="footRatio">her foot length / height (measured on the models: Akipo 0.129, the twins 0.120)</param>
        /// <param name="footWidth">her foot width / foot length (Akipo 0.38, the twins 0.41)</param>
        public static SizeStats Compute(double baseHeight, double baseMass, double height, double footRatio = FootLengthRatio, double footWidth = FootWidthRatio)
        {
            var s = new SizeStats { BaseHeight = baseHeight, BaseMass = baseMass, Height = height, FootRatio = footRatio, FootWidthShare = footWidth };
            double k = s.K = height / baseHeight;
            double k2 = k * k, k3 = k2 * k;

            s.Mass = baseMass * k3;
            s.Volume = s.Mass / BodyDensity;
            // Mosteller body surface area at natural size, scaled by k².
            s.SurfaceArea = Math.Sqrt(baseHeight * 100 * baseMass / 3600) * k2;

            s.FootLength = footRatio * height;
            s.FootWidth = footWidth * s.FootLength;
            s.SoleArea = SoleFill * s.FootLength * s.FootWidth;
            s.FingerWidth = FingerWidthRatio * height;
            s.StepLength = 0.413 * height;
            s.EyeHeight = 0.935 * height;
            s.GroundPressurePa = s.Mass * G / (2 * s.SoleArea);

            s.LiftRealKg = BaseLiftKg * k2;      // muscle force ∝ cross-section
            s.LiftFantasyKg = BaseLiftKg * k3;   // "everything scales" fantasy

            // Walking speed from the Froude number (Fr ≈ 0.25, leg ≈ 0.565 h): v ∝ √k.
            s.WalkSpeedReal = Math.Sqrt(0.25 * G * 0.565 * height);
            double baseWalk = Math.Sqrt(0.25 * G * 0.565 * baseHeight);
            s.WalkSpeedFantasy = baseWalk * k;
            s.SlowMotion = Math.Sqrt(k);         // pendulum time ∝ √length

            double column = BloodDensity * G * HeartToBrainRatio * height / MmHg;
            s.BloodPressureMmHg = BaseDiastolicDriveMmHg + column;

            s.HeatFluxWm2 = ActiveHeatFluxWm2 * k;               // human cells: heat ∝ k³, skin ∝ k²
            s.HeatFluxKleiberWm2 = ActiveHeatFluxWm2 * Math.Pow(k, 0.25); // heat ∝ M^0.75
            s.BoneStressMPa = WalkingBoneStressMPa * k;

            s.NerveDelay = 0.9 * height / NerveSpeed;
            s.VoiceHz = VoiceF0Hz / k;
            s.HeadAirPressure = PressureRatio(height);
            s.HorizonKm = Math.Sqrt(2 * EarthRadius * s.EyeHeight) / 1000;
            // Baseball throw. Real: muscle work ∝ mass, so the hand is as fast as ours at any size (Borelli, like the jump). Fantasy: ∝ k.
            s.ThrowSpeedReal = ThrowSpeed;
            s.ThrowSpeedFantasy = ThrowSpeed * k;
            // Her ball grows with her (×k size, ×k³ mass).
            s.BallSize = BallDiameter * k;
            s.BallKg = BallMass * k3;
            s.ImpactRealTnt = 0.5 * s.BallKg * s.ThrowSpeedReal * s.ThrowSpeedReal / TntJoulePerTon;
            s.ImpactFantasyTnt = 0.5 * s.BallKg * s.ThrowSpeedFantasy * s.ThrowSpeedFantasy / TntJoulePerTon;
            return s;
        }

        public const double Hairs = 100_000, HairLength = 0.6;   // on her head; back-length, m
        public double AllHair => Hairs * HairLength * K;         // end to end

        public const double EarthRound = 2 * Math.PI * EarthRadius;
        public double StepsRoundEarth => EarthRound / StepLength;

        /// <summary>Average depth (m) beyond the shelf, where the sea floor drops: all oceans 3 690 m, less the ~9% that is shelf, ~130 m deep.</summary>
        public const double OpenOcean = 4_000;

        /// <summary>How high the water piles up against her legs as she wades at her real walking speed (v²/2g).</summary>
        public double WakeHeight => WalkSpeedReal * WalkSpeedReal / (2 * G);

        public const double BrainW = 20;            // resting power of a human brain
        public const double BrainLength = 0.15;     // m, front to back
        public const double ThinkTime = 0.2;        // s, the chemistry between the cells and the muscle: the same at any size
        public double BrainRealW => BrainW * Math.Pow(K, 2.25);
        public double BrainFantasyW => BrainW * K * K * K;
        public double BrainCrossing => BrainLength * K / NerveSpeed;
        /// <summary>From seeing something to her foot stopping: about three times through the brain (see, decide, move), then down to the foot.</summary>
        public double ReactionTime => ThinkTime + 3 * BrainCrossing + NerveDelay;
        public double StepTimeReal => StepLength / WalkSpeedReal;

        public static double PlayerThrowRange => PlayerThrowSpeed * PlayerThrowSpeed / G;

        public double AnkleHeight => 0.039 * Height;
        public double KneeHeight => 0.335 * Height;   // (measured on the game's models, 2026-12-03)

        /// <summary>Height (k) at which a quantity that grows linearly with k reaches a limit.</summary>
        public double HeightWhere(double valueAtK1, double limit) => BaseHeight * limit / valueAtK1;
    }
}
