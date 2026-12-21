using HarmonyLib;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Optional: your camera at the eye height of your configured height. The game's player is 1.70 m with the
    /// camera 1.58 m up. The game's own camera-height stat is capped at ×1 (it can only lower the view), so this
    /// scales the camera target directly; only the view moves, your body and collisions stay the game's.
    /// </summary>
    [HarmonyPatch(typeof(PlayerDriver), nameof(PlayerDriver.GetCameraLocalPositionTarget), MethodType.Getter)]
    internal static class EyeHeight
    {
        private const float GamePlayer = 1.70f;

        [HarmonyPostfix]
        private static void Postfix(PlayerDriver __instance, ref Vector3 __result)
        {
            if (!Plugin.CameraFollowsHeight.Value || __instance.footGrabbed || __instance.altCamState != PlayerDriver.CameraState.None) return;   // held, seated, carried: the game's hand-placed views stay as made
            if (__instance != PlayerDriver.LocalPlayer) return;
            __result.y *= Mathf.Clamp(Plugin.PlayerHeight.Value / GamePlayer, 0.5f, 1.5f);
        }
    }
}
