using TMPro;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// The staring line of the pause panel, as its own small label: above the quick view (top left), or
    /// across the top of the screen when the big view is open.
    /// </summary>
    internal static class StareLabel
    {
        private static GameObject root;
        private static TextMeshProUGUI text;

        public static void Attach(Canvas canvas, TMP_Text font)
        {
            if (root != null) return;
            (root, text) = Ui.CreatePanel(canvas, font, new Vector2(0.03f, 0.84f), new Vector2(0.29f, 0.88f),
                "RealityCheck_StareLabel", 20, background: false);
            text.enableAutoSizing = false;
            text.fontSize = 20;
            text.enableWordWrapping = false;
            root.SetActive(false);
        }

        public static void Show(string line, bool expanded)
        {
            if (root == null || text == null) return;
            text.text = line;
            var rt = (RectTransform)root.transform;
            Vector2 size = text.GetPreferredValues(line);
            // Quick view: just above the panel's top-left corner. Big view: above the panel, centred.
            rt.anchorMin = rt.anchorMax = expanded ? new Vector2(0.5f, 0.955f) : new Vector2(0.03f, 0.835f);
            rt.pivot = expanded ? new Vector2(0.5f, 0f) : new Vector2(0f, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size.x + 32, size.y + 16);
            var bg = root.GetComponent<UnityEngine.UI.Image>();
            if (bg != null) bg.color = new Color(0f, 0.035f, 0.07f, 0.75f);
            rt.SetAsLastSibling();
            root.SetActive(true);
        }

        public static void Hide()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
        }
    }
}
