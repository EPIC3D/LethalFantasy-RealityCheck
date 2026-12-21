using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LFModMenu
{
    /// <summary>
    /// Clones the first settings tab (button + page), empties the page and fills it with
    /// rows built from the game's own header/toggle/slider/dropdown prefabs, so the tab
    /// looks exactly like the built-in ones.
    /// </summary>
    [HarmonyPatch(typeof(global::Settings), "Start")]
    internal static class ModsTab
    {
        private const string Marker = "LFModMenu_Tab";

        [HarmonyPostfix]
        private static void Postfix(global::Settings __instance)
        {
            try
            {
                Build(__instance);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not build the MODS tab: " + e);
            }
        }

        private static void Build(global::Settings s)
        {
            var tabs = s.tabs;
            if (tabs == null || tabs.Length == 0) return;
            if (tabs.Any(t => t.tabGameObject != null && t.tabGameObject.name == Marker)) return;

            var src = tabs[0];
            var last = tabs[tabs.Length - 1];

            // --- Tab button -------------------------------------------------------------
            var srcButtonGo = src.button.gameObject;
            var buttonGo = UnityEngine.Object.Instantiate(srcButtonGo, srcButtonGo.transform.parent);
            buttonGo.name = Marker + "_Button";
            buttonGo.transform.SetAsLastSibling();
            PlaceAfter(buttonGo, tabs);
            SetLabel(buttonGo, Plugin.TabTitle.Value);

            var button = buttonGo.GetComponentInChildren<UIPointerPulseButton>(true);
            if (button == null)
            {
                UnityEngine.Object.Destroy(buttonGo);
                throw new Exception("tab button component not found");
            }
            var background = Corresponding(srcButtonGo.transform, buttonGo.transform, src.backgroundImage)
                             ?? buttonGo.GetComponentInChildren<Image>(true);

            // --- Page ---------------------------------------------------------------
            var srcPage = src.tabGameObject;
            var page = UnityEngine.Object.Instantiate(srcPage, srcPage.transform.parent);
            page.name = Marker;
            var content = Corresponding(srcPage.transform, page.transform, src.contentTransform);
            if (content == null) throw new Exception("content transform not found in the cloned page");
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }

            var tab = new global::Settings.Tab
            {
                button = button,
                backgroundImage = background,
                tabGameObject = page,
                contentTransform = content,
            };
            s.tabs = tabs.Concat(new[] { tab }).ToArray();
            tab.Setup();
            tab.SetTabState(false);

            new RowBuilder(s, content).BuildAll();
            Plugin.Log.LogDebug("MODS tab added to the settings window");
        }

        /// <summary>Put the new tab button one "step" right of the last one, unless a layout group does it.</summary>
        private static void PlaceAfter(GameObject buttonGo, global::Settings.Tab[] tabs)
        {
            var parent = buttonGo.transform.parent;
            if (parent != null && parent.GetComponent<HorizontalOrVerticalLayoutGroup>() != null) return;
            if (tabs.Length < 2) return;
            var rt = buttonGo.GetComponent<RectTransform>();
            var a = tabs[tabs.Length - 2].button.GetComponent<RectTransform>();
            var b = tabs[tabs.Length - 1].button.GetComponent<RectTransform>();
            if (rt == null || a == null || b == null) return;
            rt.anchoredPosition = b.anchoredPosition + (b.anchoredPosition - a.anchoredPosition);
        }

        /// <summary>Finds the clone's counterpart of <paramref name="part"/> (a component under <paramref name="srcRoot"/>).</summary>
        private static T Corresponding<T>(Transform srcRoot, Transform cloneRoot, T part) where T : Component
        {
            if (part == null) return null;
            var path = new List<int>();
            var t = part.transform;
            while (t != null && t != srcRoot)
            {
                path.Add(t.GetSiblingIndex());
                t = t.parent;
            }
            if (t == null) return null; // not under srcRoot
            var c = cloneRoot;
            for (int i = path.Count - 1; i >= 0; i--) c = c.GetChild(path[i]);
            return c.GetComponent<T>();
        }

        /// <summary>Replace a localized label with a fixed text.</summary>
        internal static void SetLabel(GameObject go, string text)
        {
            var injector = go.GetComponentInChildren<LocalizationTextInjector>(true);
            TMP_Text label = injector != null ? injector.GetComponent<TMP_Text>() : go.GetComponentInChildren<TMP_Text>(true);
            if (injector != null) UnityEngine.Object.DestroyImmediate(injector);
            if (label != null) label.text = text;
        }

        internal static string Pretty(string key)
        {
            // "HudWeightUnits" -> "HUD WEIGHT UNITS"
            var sb = new StringBuilder();
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (c == '_' || c == '.') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && (char.IsLower(key[i - 1]) ||
                    (i + 1 < key.Length && char.IsLower(key[i + 1]) && char.IsUpper(key[i - 1]))))
                    sb.Append(' ');
                sb.Append(char.ToUpperInvariant(c));
            }
            return sb.ToString();
        }
    }

    internal sealed class RowBuilder
    {
        private readonly global::Settings s;
        private readonly Transform content;

        public RowBuilder(global::Settings settings, Transform content)
        {
            s = settings;
            this.content = content;
        }

        private GameObject Copy(GameObject prefab)
        {
            var go = UnityEngine.Object.Instantiate(prefab, content);
            go.SetActive(true);
            go.transform.SetAsLastSibling();
            rows?.Add((go, curSearch));
            // Tooltips read localization keys – we have none, so drop the (i) icon.
            foreach (var hover in go.GetComponentsInChildren<SimpleHoverRenderer>(true))
                UnityEngine.Object.Destroy(hover.gameObject);
            return go;
        }

        // Every mod is a fold: its name is a button that opens or closes its settings. Closed by default,
        // so many mods fit on one screen; the open ones are remembered (LF Mod Menu "OpenMods").
        // A search box on top shows only the matching settings of every mod while it has text.
        private sealed class Mod
        {
            public GameObject header; public string guid, name; public int count; public bool open;
            public readonly List<(GameObject go, string search)> rows = new List<(GameObject, string)>();
        }
        private readonly List<Mod> mods = new List<Mod>();
        private List<(GameObject go, string search)> rows;
        private string curSearch;   // what the next row is found by (null: a sub-heading)
        private string query = "";
        private HashSet<string> openSet;

        public void BuildAll()
        {
            int shown = 0;
            openSet = new HashSet<string>(Plugin.OpenMods.Value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
            try { SearchBox(); } catch (Exception ex) { Plugin.Log.LogWarning("MODS search box: " + ex.Message); }
            foreach (var info in Plugin.VisiblePlugins())
            {
                var entries = info.Instance.Config
                    .Select(kv => kv.Value)
                    .Concat(ExtraEntries(info.Instance))
                    .Distinct()
                    .Where(IsSupported)
                    .GroupBy(e => e.Definition.Section)
                    .ToList();
                if (entries.Count == 0) continue;
                var m = new Mod { guid = info.Metadata.GUID, name = info.Metadata.Name.ToUpperInvariant() };
                m.open = openSet.Contains(m.guid);
                m.header = Header("");
                // a long mod name stays on one line: it shrinks instead of wrapping over its neighbours
                if (m.header != null)
                    foreach (var t in m.header.GetComponentsInChildren<TMP_Text>(true))
                    {
                        float max = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
                        t.enableWordWrapping = false;
                        t.enableAutoSizing = true;
                        t.fontSizeMax = max * 0.8f;
                        t.fontSizeMin = Mathf.Min(18f, max * 0.4f);
                        t.overflowMode = TextOverflowModes.Ellipsis;
                    }
                rows = m.rows;
                // The mod's sections as smaller sub-headings (only if it has several).
                foreach (var section in entries)
                {
                    curSearch = null;
                    if (entries.Count > 1) Header(ModsTab.Pretty(section.Key), 0.6f);
                    foreach (var e in section)
                    {
                        curSearch = (ModsTab.Pretty(e.Definition.Key) + " " + ModsTab.Pretty(section.Key) + " " + e.Description?.Description).ToUpperInvariant();
                        try { Row(e); shown++; m.count++; }
                        catch (Exception ex) { Plugin.Log.LogWarning($"MODS row {e.Definition.Key}: {ex.Message}"); }
                    }
                }
                rows = null; curSearch = null;
                mods.Add(m);
                if (m.header != null)
                {
                    var btn = m.header.AddComponent<Button>();
                    var img = m.header.GetComponent<Graphic>() ?? m.header.GetComponentInChildren<Graphic>(true);
                    if (img != null) { img.raycastTarget = true; btn.targetGraphic = img; }
                    var mm = m;
                    btn.onClick.AddListener(() =>
                    {
                        if (query.Length > 0) return;   // while searching the folds stay as the search shows them
                        mm.open = !mm.open;
                        if (mm.open) openSet.Add(mm.guid); else openSet.Remove(mm.guid);
                        Plugin.OpenMods.Value = string.Join(",", openSet);
                        Apply();
                    });
                }
            }
            Apply();
            if (shown == 0) Header("NO MOD SETTINGS");
        }

        private void Apply()
        {
            string q = query.Trim().ToUpperInvariant();
            foreach (var m in mods)
            {
                if (q.Length == 0)
                {
                    foreach (var (go, _) in m.rows) if (go != null) go.SetActive(m.open);
                    if (m.header != null) { m.header.SetActive(true); ModsTab.SetLabel(m.header, (m.open ? "- " : "+ ") + m.name + (m.open ? "" : $"  ({m.count})")); }
                    continue;
                }
                bool modHit = m.name.Contains(q);
                int hits = 0;
                foreach (var (go, search) in m.rows)
                {
                    if (go == null) continue;
                    bool show = search != null && (modHit || search.Contains(q));   // sub-headings hide while searching
                    go.SetActive(show);
                    if (show) hits++;
                }
                if (m.header != null) { m.header.SetActive(hits > 0); ModsTab.SetLabel(m.header, $"{m.name}  ({hits})"); }
            }
            if (content is RectTransform crt) LayoutRebuilder.ForceRebuildLayoutImmediate(crt);
        }

        /// <summary>A text box at the top of the tab, in the game's font: typing filters every mod's settings.</summary>
        private void SearchBox()
        {
            TMP_Text fontSrc = s.headerPrefab != null ? s.headerPrefab.GetComponentInChildren<TMP_Text>(true) : null;
            var root = new GameObject("LFModMenu_Search", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            root.transform.SetParent(content, false);
            root.transform.SetAsLastSibling();
            root.GetComponent<LayoutElement>().preferredHeight = 64;
            root.GetComponent<LayoutElement>().minHeight = 64;
            var bg = root.GetComponent<Image>();
            bg.color = new Color(1f, 1f, 1f, 0.12f);

            var area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            var art = (RectTransform)area.transform;
            art.SetParent(root.transform, false);
            art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
            art.offsetMin = new Vector2(16, 6); art.offsetMax = new Vector2(-16, -6);

            TextMeshProUGUI Txt(string name, string text, Color c)
            {
                var go = new GameObject(name, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(art, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var t = go.AddComponent<TextMeshProUGUI>();
                if (fontSrc != null) { t.font = fontSrc.font; t.fontSharedMaterial = fontSrc.fontSharedMaterial; }
                t.fontSize = 34; t.color = c; t.text = text;
                t.alignment = TextAlignmentOptions.MidlineLeft;
                t.enableWordWrapping = false;
                return t;
            }
            var placeholder = Txt("Placeholder", "SEARCH SETTINGS...", new Color(1f, 1f, 1f, 0.45f));
            var input = Txt("Text", "", Color.white);

            var field = root.AddComponent<TMP_InputField>();
            field.textViewport = art;
            field.textComponent = input;
            field.placeholder = placeholder;
            field.targetGraphic = bg;
            field.fontAsset = input.font;
            field.pointSize = 34;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.onValueChanged.AddListener(v => { query = v ?? ""; Apply(); });
        }

        /// <summary>A plugin with its own config file (not its BepInEx Config) can still show settings here:
        /// a static property or field "ModMenuEntries" (IEnumerable of ConfigEntryBase) on its plugin class.</summary>
        private static IEnumerable<ConfigEntryBase> ExtraEntries(BepInEx.BaseUnityPlugin plugin)
        {
            try
            {
                var t = plugin.GetType();
                const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                object v = t.GetProperty("ModMenuEntries", F)?.GetValue(null) ?? t.GetField("ModMenuEntries", F)?.GetValue(null);
                if (v is IEnumerable<ConfigEntryBase> list) return list.Where(e => e != null).ToList();
            }
            catch (Exception ex) { Plugin.Log.LogWarning("MODS extra entries: " + ex.Message); }
            return Enumerable.Empty<ConfigEntryBase>();
        }

        private static bool IsSupported(ConfigEntryBase e)
        {
            var t = e.SettingType;
            if (t == typeof(bool) || t.IsEnum) return true;
            return IsNumber(t) && e.Description?.AcceptableValues is AcceptableValueBase av && Range(av, out _, out _);
        }

        private static bool IsNumber(Type t) => t == typeof(float) || t == typeof(int) || t == typeof(double);

        private static bool Range(AcceptableValueBase av, out double min, out double max)
        {
            min = max = 0;
            var type = av.GetType();
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(AcceptableValueRange<>)) return false;
            min = Convert.ToDouble(type.GetProperty("MinValue").GetValue(av));
            max = Convert.ToDouble(type.GetProperty("MaxValue").GetValue(av));
            return true;
        }

        private GameObject Header(string text, float scale = 1f)
        {
            if (s.headerPrefab == null) return null;
            var go = Copy(s.headerPrefab);
            ModsTab.SetLabel(go, text);
            if (scale != 1f)
            {
                foreach (var t in go.GetComponentsInChildren<TMP_Text>(true))
                {
                    t.enableAutoSizing = false;
                    t.fontSize *= scale;
                }
                var rt = go.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(rt.sizeDelta.x, rt.sizeDelta.y * scale);
                var le = go.GetComponent<LayoutElement>();
                if (le != null && le.preferredHeight > 0) le.preferredHeight *= scale;
            }
            return go;
        }

        private void Row(ConfigEntryBase e)
        {
            var t = e.SettingType;
            string label = ModsTab.Pretty(e.Definition.Key);
            if (t == typeof(bool)) Toggle(e, label);
            else if (t.IsEnum) Dropdown(e, label);
            else Slider(e, label);
        }

        private void Toggle(ConfigEntryBase e, string label)
        {
            var go = Copy(s.togglePrefab);
            ModsTab.SetLabel(go, label);
            var toggle = go.GetComponentInChildren<Toggle>(true) ?? throw new Exception("no toggle");
            toggle.onValueChanged.RemoveAllListeners();
            toggle.isOn = (bool)e.BoxedValue;
            toggle.onValueChanged.AddListener(v => e.BoxedValue = v);
        }

        private void Dropdown(ConfigEntryBase e, string label)
        {
            var go = Copy(s.dropdownPrefab);
            ModsTab.SetLabel(go, label);
            var dd = go.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("no dropdown");
            var names = Enum.GetNames(e.SettingType);
            dd.onValueChanged.RemoveAllListeners();
            dd.options = names.Select(n => new TMP_Dropdown.OptionData(ModsTab.Pretty(n))).ToList();
            dd.value = Math.Max(0, Array.IndexOf(names, e.BoxedValue.ToString()));
            dd.RefreshShownValue();
            dd.onValueChanged.AddListener(i => e.BoxedValue = Enum.Parse(e.SettingType, names[i]));
        }

        private void Slider(ConfigEntryBase e, string label)
        {
            Range(e.Description.AcceptableValues, out double min, out double max);
            var go = Copy(s.sliderPrefab);
            ModsTab.SetLabel(go, label);
            var slider = go.GetComponentInChildren<Slider>(true) ?? throw new Exception("no slider");
            var tr = go.transform;
            var valueText = tr.GetChild(tr.childCount - 1).GetComponentInChildren<TextMeshProUGUI>(true);
            bool whole = e.SettingType == typeof(int);
            slider.onValueChanged.RemoveAllListeners();
            slider.wholeNumbers = whole;
            slider.minValue = (float)min;
            slider.maxValue = (float)max;
            slider.value = Convert.ToSingle(e.BoxedValue);
            void Show(float v)
            {
                if (valueText != null)
                    valueText.text = whole ? ((int)v).ToString(CultureInfo.InvariantCulture)
                        : v.ToString(max - min >= 100 ? "0" : max - min >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture);
            }
            Show(slider.value);
            slider.onValueChanged.AddListener(v =>
            {
                if (!whole && max - min < 10) v = Mathf.Round(v * 100f) / 100f;
                var nv = Convert.ChangeType(v, e.SettingType, CultureInfo.InvariantCulture);
                if (!nv.Equals(e.BoxedValue)) e.BoxedValue = nv;   // save only real changes while dragging
                Show(v);
            });
        }
    }
}
