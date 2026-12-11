using HarmonyLib;

namespace RealityCheck
{
    /// <summary>Her footstep lands (the game plays its impact sound once per step): leave a warm print.</summary>
    [HarmonyPatch(typeof(Armature), nameof(Armature.PlayFootstepImpactSound))]
    internal static class StepHook
    {
        private static int logs;
        [HarmonyPostfix]
        private static void Postfix(Armature __instance)
        {
            try
            {
                var b = __instance.humanBodyBones;   // feet only (hands and knees have impacts too)
                if (b != UnityEngine.HumanBodyBones.LeftFoot && b != UnityEngine.HumanBodyBones.RightFoot &&
                    b != UnityEngine.HumanBodyBones.LeftToes && b != UnityEngine.HumanBodyBones.RightToes) return;
                LevelReport.Step(__instance.giantess, __instance.stepFootEvent == Armature.StepEvent.Stomp);
                FeelPanel.AddStep(__instance.giantess, __instance.transform.position, __instance.stepFootEvent == Armature.StepEvent.Stomp);
            }
            catch (System.Exception e) { if (logs < 12) { logs++; Plugin.Log.LogWarning("[Step] " + e); } }   // never break her step
        }
    }
}
