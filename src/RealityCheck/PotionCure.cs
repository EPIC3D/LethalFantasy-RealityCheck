using HarmonyLib;

namespace RealityCheck
{
    /// <summary>Drinking a potion brings your body temperature back to normal (ends hypothermia or overheating).</summary>
    [HarmonyPatch(typeof(PotionItem), nameof(PotionItem.OnUseInteract))]
    internal static class PotionCure
    {
        [HarmonyPostfix]
        private static void Postfix(PlayerDriver player)
        {
            try { if (player == PlayerDriver.LocalPlayer && Plugin.HeatGameplay.Value) FeelPanel.Cure(); }
            catch { /* never break the game's potion */ }
        }
    }
}
