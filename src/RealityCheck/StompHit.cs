using HarmonyLib;

namespace RealityCheck
{
    /// <summary>A giantess hurts you (step, stomp, heel): a burst of heat from her foot.</summary>
    [HarmonyPatch(typeof(PlayerDriver), nameof(PlayerDriver.DamagePlayer))]
    internal static class StompHit
    {
        [HarmonyPrefix]
        private static void Prefix(PlayerDriver __instance, DamageTags tags)
        {
            try
            {
                if (__instance != PlayerDriver.LocalPlayer) return;
                if ((tags & (DamageTags.Giantess | DamageTags.GiantessDirect | DamageTags.GiantessHeel)) != 0)
                {
                    Stare.Hit();
                    FeelPanel.StompHeat();
                }
            }
            catch { /* never break the game's damage */ }
        }
    }
}
