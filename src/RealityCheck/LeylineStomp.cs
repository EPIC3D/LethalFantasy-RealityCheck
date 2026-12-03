using HarmonyLib;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Her stomp on a leyline (the hold-down "attack" stomp): when the foot comes down and holds, the crushed
    /// ground under that sole gets the stomp's heat, like any other angry stomp.
    /// </summary>
    [HarmonyPatch(typeof(GiantessBehaviourStompLeyline), nameof(GiantessBehaviourStompLeyline.BehaviourUpdate))]
    internal static class LeylineStomp
    {
        private static void Prefix(GiantessBehaviourStompLeyline __instance, out GiantessBehaviourStompLeyline.BehaviourState __state)
            => __state = __instance.state;

        private static void Postfix(GiantessBehaviourStompLeyline __instance, GiantessAI giantessAI, GiantessBehaviourStompLeyline.BehaviourState __state)
        {
            try
            {
                if (__state == __instance.state || __instance.state != GiantessBehaviourStompLeyline.BehaviourState.HoldStomp) return;
                var g = giantessAI != null ? giantessAI.giantess : null;
                if (g == null || g.animator == null) return;
                var lf = g.animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                var rf = g.animator.GetBoneTransform(HumanBodyBones.RightFoot);
                if (lf == null || rf == null) return;
                var lay = Traverse.Create(__instance).Field("layline").GetValue<Component>();
                Vector3 target = lay != null ? lay.transform.position : g.transform.position;
                Vector3 foot = (lf.position - target).sqrMagnitude < (rf.position - target).sqrMagnitude ? lf.position : rf.position;
                FeelPanel.AddStep(g, foot, stomp: true);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[Leyline] " + e.Message); }
        }
    }
}
