using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Her step's ground shake reaches you after the time a ground wave needs to travel the real distance
    /// (like thunder after lightning: you see the step first, then the ground moves under you).
    /// Only the far shake of her footstep is delayed; being stepped on still shakes at once.
    /// </summary>
    [HarmonyPatch(typeof(Armature), nameof(Armature.PlayFootstepScreenShake))]
    internal static class QuakeDelay
    {
        private static bool replaying;

        private static bool Prefix(Armature __instance, float audioMultiplier, float volumeModifier, float playerDistance, float scale)
        {
            if (replaying || !Plugin.QuakeDelayOn.Value || __instance == null) return true;
            double metres = playerDistance * FeelPanel.lastMpu;
            float delay = (float)(metres / Plugin.QuakeWaveSpeed.Value);
            if (delay < 0.05f) return true;   // close by: no noticeable delay
            __instance.StartCoroutine(Later(__instance, delay, audioMultiplier, volumeModifier, playerDistance, scale));
            return false;
        }

        private static IEnumerator Later(Armature a, float delay, float audioMultiplier, float volumeModifier, float playerDistance, float scale)
        {
            yield return new WaitForSeconds(delay);
            if (a == null) yield break;
            replaying = true;
            try { a.PlayFootstepScreenShake(audioMultiplier, volumeModifier, playerDistance, scale); }
            catch (System.Exception e) { Plugin.Log.LogWarning("[QuakeDelay] " + e.Message); }
            finally { replaying = false; }
        }
    }

    /// <summary>
    /// Her step's sound travels at the speed of sound (343 m/s): far away you see the step, feel the ground
    /// and only then hear it. Only the sound waits; the push on nearby objects happens at once, as in the game.
    /// </summary>
    [HarmonyPatch(typeof(Armature), nameof(Armature.PlayFootstepImpactSound))]
    internal static class StepSoundDelay
    {
        private static readonly AccessTools.FieldRef<Armature, SoundType> StepSound = AccessTools.FieldRefAccess<Armature, SoundType>("stepSoundType");

        [HarmonyPrefix]
        private static bool Prefix(Armature __instance, (GameObject prefab, float audioMultiplier, ArmatureCollider.CapsuleProperties capsuleProperties) stepValues,
            GiantessSFX sfx, float playerDistance, float scale)
        {
            if (!Plugin.QuakeDelayOn.Value || __instance == null || sfx == null) return true;
            float delay = (float)(playerDistance * FeelPanel.lastMpu / SizeStats.SpeedOfSound);
            if (delay < 0.05f) return true;
            try
            {
                // the game's own step, without the sound (that comes later)
                float nerf = Giantess.FOOTSTEP_SHOCKWAVE_NERF ? 0.5f : 1f;
                var item = stepValues.capsuleProperties;
                item.farScale *= __instance.giantess.footStats.Shockwave_Object_Radius;
                item.farForce *= __instance.giantess.footStats.Shockwave_Object_Launch;
                item.closeScale *= nerf;
                item.farScale *= nerf;
                __instance.footType.ApplyStepForceToObjects(item);
                sfx.SetDesiredMovementVolume(0f);
                __instance.StartCoroutine(Later(__instance, sfx, StepSound(__instance), stepValues.audioMultiplier, playerDistance, scale, delay));
                return false;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[StepSoundDelay] " + e.Message); return true; }
        }

        private static IEnumerator Later(Armature a, GiantessSFX sfx, SoundType type, float mult, float playerDistance, float scale, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (a == null || sfx == null) yield break;
            try
            {
                sfx.ApplySoundModifiers(a.CalculateFootstepFrequency(playerDistance, scale));
                sfx.PlaySFX(type, mult);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[StepSoundDelay] " + e.Message); }
        }
    }
}
