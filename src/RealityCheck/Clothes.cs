using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// What she wears adds to her weight: outfit, skirt and shoes (estimates from real clothes, kg at natural
    /// size). Read from her current outfit choice every 2 s and added to her natural weight in Plugin.BodyOf.
    /// </summary>
    internal static class Clothes
    {
        private static readonly Dictionary<CharacterType, float> kg = new Dictionary<CharacterType, float>();
        private static float at = -10;

        internal static float Kg(CharacterType c)
        {
            if (Time.unscaledTime - at > 2f)
            {
                at = Time.unscaledTime;
                try { foreach (var g in PausePanel.Giantesses()) kg[Plugin.CharacterOf(g)] = Of(g); } catch { }
            }
            return kg.TryGetValue(c, out var v) ? v : 1f;
        }

        private static float Of(Giantess g)
        {
            var v = g.variation;
            if (v == null) return 1f;
            float k = 0;
            try
            {
                switch (v.currentOutfitVariation.outfitType)
                {
                    case OutfitType.Nightgown: k += 0.3f; break;   // a thin nightgown
                    case OutfitType.Underboob: k += 0.3f; break;   // a small top
                    case OutfitType.NoCoat:
                    case OutfitType.NoCoatAlt: k += 0.4f; break;   // top and blouse
                    default: k += 0.9f; break;                     // the full outfit with its coat or jacket
                }
            }
            catch { k += 0.6f; }
            try { k += v.currentSkirtVariation.skirtType == SkirtType.Short ? 0.2f : 0.35f; } catch { k += 0.3f; }
            k += 0.1f;   // underwear, ribbons, accessories
            try
            {
                switch (v.currentShoeVariation.shoeType)   // a pair
                {
                    case ShoeType.Bare: break;
                    case ShoeType.Socks: k += 0.05f; break;
                    case ShoeType.Slippers: k += 0.3f; break;
                    case ShoeType.Sandals: k += 0.4f; break;
                    case ShoeType.SchoolShoes: k += 0.8f; break;
                    case ShoeType.Boots: k += 1.4f; break;
                    case ShoeType.Pokkuri: k += 1.0f; break;
                    case ShoeType.Geta: k += 0.8f; break;
                    case ShoeType.HeelGeta: k += 0.9f; break;
                    case ShoeType.NightHeels: k += 0.7f; break;
                    case ShoeType.HeelTall: k += 0.8f; break;
                    default: k += 0.6f; break;   // heels
                }
            }
            catch { }
            return k;
        }
    }
}
