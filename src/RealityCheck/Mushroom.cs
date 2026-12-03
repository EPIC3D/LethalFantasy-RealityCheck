using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// The mushrooms lying around the map can be eaten: hold one and press Use, like a potion: for a while the world shimmers in
    /// rainbow colours and the cold does not touch you (your body feels warm whatever the air).
    /// </summary>
    internal class Mushroom : MonoBehaviour
    {
        private const float Duration = 90f, FadeIn = 3f, FadeOut = 6f;
        private static float eatenAt = -1000;
        /// <summary>0..1: how strongly the mushroom works right now (fades in and out).</summary>
        internal static float Strength
        {
            get
            {
                float t = Time.time - eatenAt;
                if (t < 0 || t > Duration) return 0;
                return Mathf.Min(Mathf.Clamp01(t / FadeIn), Mathf.Clamp01((Duration - t) / FadeOut));
            }
        }
        internal static bool Active => Strength > 0.3f;

        private GrabbableItem lastHeld;
        private float warnAt;
        private GameObject overlay;
        private UnityEngine.UI.RawImage rainbow;

        /// <summary>The game's own pickable mushrooms (no class of their own: known by name).</summary>
        internal static bool IsMushroom(GrabbableItem it)
        {
            if (it == null) return false;
            string n = it.gameObject.name.ToLowerInvariant();
            if (n.Contains("mushroom") || n.Contains("shroom") || n.Contains("fungus")) return true;
            var d = it as DescriptionItem;
            string k = d != null && d.properties != null ? (d.properties.displayName + " " + d.properties.descriptionText).ToLowerInvariant() : "";
            return k.Contains("mushroom") || k.Contains("shroom");
        }

        private void Update()
        {
            try
            {
                Rainbow();
                if (!Plugin.Mushrooms.Value) return;
                var me = PlayerDriver.LocalPlayer;
                var held = me != null && me.inventoryDriver != null ? me.inventoryDriver.heldItem : null;
                if (held != lastHeld)
                {
                    lastHeld = held;
                    if (held != null) Plugin.Log.LogInfo("[Mushroom] holding '" + held.gameObject.name + "'" + (IsMushroom(held) ? " - edible (Use key)" : ""));
                }
                // held like a potion: the Use key eats it (unless the game already has a use for it)
                var input = KiriInputManager.Instance;
                if (input != null && IsMushroom(held) && !held.CanUseInteract(me) && input.GetKeyDown(KiriKey.Use))
                {
                    Eat();
                    held.Drop(me.inventoryDriver);
                    held.DestroyInteractable();
                    lastHeld = null;
                }
            }
            catch (System.Exception e) { if (Time.time > warnAt) { warnAt = Time.time + 30f; Plugin.Log.LogWarning("[Mushroom] " + e.Message); } }
        }

        internal static void Eat()
        {
            eatenAt = Time.time;
            Plugin.Log.LogInfo("[Mushroom] eaten: rainbow and no cold for " + Duration + " s");
        }

        // The rainbow: a see-through band of all colours across the screen, slowly drifting and pulsing.
        private void Rainbow()
        {
            float k = Strength;
            if (k <= 0.001f) { if (overlay != null && overlay.activeSelf) overlay.SetActive(false); return; }
            if (overlay == null)
            {
                overlay = new GameObject("RealityCheck_Rainbow");
                DontDestroyOnLoad(overlay);
                var canvas = overlay.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -4;   // under the game's HUD
                var go = new GameObject("Rainbow", typeof(RectTransform));
                go.transform.SetParent(overlay.transform, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                rainbow = go.AddComponent<UnityEngine.UI.RawImage>();
                rainbow.raycastTarget = false;
                rainbow.material = new Material(Shader.Find("UI/Default"));
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        tex.SetPixel(x, y, Color.HSVToRGB(((x + y) / 128f) % 1f, 0.8f, 1f));   // diagonal bands
                tex.Apply();
                rainbow.texture = tex;
            }
            if (!overlay.activeSelf) overlay.SetActive(true);
            float t = Time.time;
            rainbow.uvRect = new Rect(t * 0.05f, t * 0.03f, 1.5f + 0.2f * Mathf.Sin(t * 0.7f), 1.5f + 0.2f * Mathf.Cos(t * 0.5f));
            rainbow.color = new Color(1, 1, 1, k * (0.22f + 0.06f * Mathf.Sin(t * 2.1f)));
        }
    }

}

namespace RealityCheck
{
    /// <summary>The game's mushroom is a rare loot item and stays rare; logs the loot table (TestBoost makes it common for tests).</summary>
    [HarmonyLib.HarmonyPatch(typeof(ItemSpawnList), nameof(ItemSpawnList.CreateItemTable))]
    internal static class MushroomSpawn
    {
        private const bool TestBoost = false;
        private static void Prefix(ItemSpawnList __instance)
        {
            try
            {
                if (!Plugin.Mushrooms.Value || __instance.spawnList == null) return;
                var l = __instance.spawnList;
                float sum = 0; int n = 0, at = -1;
                var names = new System.Text.StringBuilder();
                for (int i = 0; i < l.Count; i++)
                {
                    var it = l[i].item;
                    if (it == null) continue;
                    string nm = it.name + "/" + it.displayName;
                    names.Append(nm).Append('=').Append(l[i].weight.ToString("0.##")).Append(", ");
                    if (nm.ToLowerInvariant().Contains("mushroom")) at = i;
                    else if (l[i].weight > 0) { sum += l[i].weight; n++; }
                }
                Plugin.Log.LogInfo("[Mushroom] loot table: " + names);
                if (at < 0) { Plugin.Log.LogInfo("[Mushroom] no mushroom in this loot table"); return; }
                var e = l[at];
                float want = n > 0 ? sum / n : 1f;
                // test only (makes it as common as average food): left off, the mushroom stays rare as the game has it (user)
                if (TestBoost && e.weight < want) { e.weight = want; l[at] = e; Plugin.Log.LogInfo("[Mushroom] spawn weight raised to " + want.ToString("0.##")); }
            }
            catch (System.Exception ex) { Plugin.Log.LogWarning("[Mushroom] spawn: " + ex.Message); }
        }
    }
}
