using System;
using Atom.UI.Runtime.Components;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace NpcTalentSearch
{
    internal sealed class UiStyle
    {
        public TMP_FontAsset Font;
        public Material FontMaterial;

        public static readonly Color BarBg = new Color(0.08f, 0.09f, 0.12f, 0.92f);
        public static readonly Color PopupBg = new Color(0.09f, 0.10f, 0.14f, 0.98f);
        public static readonly Color ControlBg = new Color(0.15f, 0.17f, 0.22f, 0.96f);
        public static readonly Color ControlHover = new Color(0.22f, 0.25f, 0.32f, 1.0f);
        public static readonly Color ControlSelected = new Color(0.32f, 0.27f, 0.17f, 1.0f);
        public static readonly Color BorderGold = new Color(0.75f, 0.62f, 0.36f, 0.65f);
        public static readonly Color BorderSubtle = new Color(0.55f, 0.50f, 0.40f, 0.35f);
        public static readonly Color TextPrimary = new Color(0.95f, 0.92f, 0.85f, 1.0f);
        public static readonly Color TextMuted = new Color(0.70f, 0.68f, 0.63f, 0.95f);
        public static readonly Color TextGold = new Color(0.94f, 0.82f, 0.52f, 1.0f);
        public static readonly Color CheckBoxOn = new Color(0.84f, 0.68f, 0.36f, 1.0f);
        public static readonly Color CheckBoxOff = new Color(0.22f, 0.24f, 0.30f, 1.0f);

        public static UiStyle CaptureFrom(Transform root)
        {
            UiStyle style = new UiStyle();
            if (root == null) return style;

            try
            {
                Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppArrayBase<TMP_Text> texts =
                    root.GetComponentsInChildren<TMP_Text>(true);
                if (texts != null)
                {
                    for (int i = 0; i < texts.Length; i++)
                    {
                        TMP_Text t = texts[i];
                        if (t != null && t.font != null)
                        {
                            style.Font = t.font;
                            style.FontMaterial = t.fontSharedMaterial;
                            break;
                        }
                    }
                }
            }
            catch { }

            return style;
        }
    }

    internal static class UiFactory
    {
        internal static GameObject CreateRect(string name, Transform parent, int layer)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            RectTransform rt = go.AddComponent<RectTransform>();
            if (parent != null) rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            rt.localPosition = Vector3.zero;
            return go;
        }

        internal static void MarkIgnoreAtomLayout(GameObject go)
        {
            if (go == null) return;
            try
            {
                UILayoutElement ule = go.GetComponent<UILayoutElement>();
                if (ule == null) ule = go.AddComponent<UILayoutElement>();
                ule.IgnoreLayout = true;
            }
            catch { }
        }

        internal static Image AddBackground(GameObject go, Color color, bool raycastTarget)
        {
            Image img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return img;
        }

        internal static Outline AddBorder(GameObject go, Color color)
        {
            Outline outline = go.GetComponent<Outline>();
            if (outline == null) outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(1f, -1f);
            return outline;
        }

        internal static LayoutElement SetLayoutSize(GameObject go, float minW, float prefW, float minH, float prefH, float flexW)
        {
            LayoutElement le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            if (minW >= 0f) le.minWidth = minW;
            if (prefW >= 0f) le.preferredWidth = prefW;
            if (minH >= 0f) le.minHeight = minH;
            if (prefH >= 0f) le.preferredHeight = prefH;
            le.flexibleWidth = flexW;
            return le;
        }

        internal static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            UiStyle style,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            bool wordWrap)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject go = CreateRect(name, parent, layer);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (style != null)
            {
                if (style.Font != null) tmp.font = style.Font;
                if (style.FontMaterial != null) tmp.fontSharedMaterial = style.FontMaterial;
            }
            tmp.fontStyle = FontStyles.Normal;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.enableWordWrapping = wordWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.text = text != null ? text : string.Empty;
            return tmp;
        }

        internal static Button CreateButton(
            string name,
            Transform parent,
            UiStyle style,
            string label,
            float width,
            float height,
            float fontSize,
            Color bgColor,
            Color borderColor,
            Color textColor,
            Action onClick,
            out TextMeshProUGUI labelText)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject go = CreateRect(name, parent, layer);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            Image bg = AddBackground(go, bgColor, true);
            if (borderColor.a > 0.01f) AddBorder(go, borderColor);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.16f, 1.12f, 1f);
            cb.pressedColor = new Color(0.82f, 0.80f, 0.76f, 1f);
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.65f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (onClick != null)
            {
                btn.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>(onClick));
            }

            labelText = CreateText("Label", go.transform, style, label, fontSize, textColor, TextAlignmentOptions.Center, false);
            RectTransform lrt = labelText.GetComponent<RectTransform>();
            lrt.offsetMin = new Vector2(8f, 0f);
            lrt.offsetMax = new Vector2(-8f, 0f);

            if (width > 0f)
            {
                SetLayoutSize(go, width, width, height, height, 0f);
            }
            else
            {
                SetLayoutSize(go, -1f, -1f, height, height, 0f);
            }

            return btn;
        }

        internal static Button CreateCheckbox(
            string name,
            Transform parent,
            UiStyle style,
            string label,
            float width,
            float height,
            float fontSize,
            bool initialChecked,
            Action<bool> onChanged,
            out Image boxImage,
            out TextMeshProUGUI checkMark,
            out TextMeshProUGUI labelText)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject go = CreateRect(name, parent, layer);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            AddBackground(go, new Color(0f, 0f, 0f, 0.001f), true);

            HorizontalLayoutGroup hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.spacing = 6f;
            hlg.padding = new RectOffset(4, 4, 0, 0);
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            GameObject boxGo = CreateRect("Box", go.transform, layer);
            boxGo.GetComponent<RectTransform>().sizeDelta = new Vector2(18f, 18f);
            Image bImg = AddBackground(boxGo, initialChecked ? UiStyle.CheckBoxOn : UiStyle.CheckBoxOff, false);
            AddBorder(boxGo, UiStyle.BorderGold);

            // Inner solid square dot instead of Unicode checkmark so it never depends on font glyph coverage.
            GameObject innerGo = CreateRect("InnerMark", boxGo.transform, layer);
            RectTransform innerRt = innerGo.GetComponent<RectTransform>();
            innerRt.anchorMin = new Vector2(0.24f, 0.24f);
            innerRt.anchorMax = new Vector2(0.76f, 0.76f);
            innerRt.offsetMin = Vector2.zero;
            innerRt.offsetMax = Vector2.zero;
            AddBackground(innerGo, new Color(0.10f, 0.09f, 0.08f, 1f), false);
            innerGo.SetActive(initialChecked);

            GameObject lblGo = CreateRect("LabelHost", go.transform, layer);
            lblGo.GetComponent<RectTransform>().sizeDelta = new Vector2(Mathf.Max(40f, width - 30f), height);
            TextMeshProUGUI lbl = CreateText("Label", lblGo.transform, style, label, fontSize,
                UiStyle.TextPrimary, TextAlignmentOptions.MidlineLeft, false);

            boxImage = bImg;
            checkMark = null;
            labelText = lbl;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;

            CheckboxState state = new CheckboxState();
            state.Checked = initialChecked;
            state.Box = bImg;
            state.InnerMark = innerGo;
            state.Callback = onChanged;

            btn.onClick.AddListener(DelegateSupport.ConvertDelegate<UnityAction>((Action)(delegate
            {
                state.Checked = !state.Checked;
                UpdateCheckboxVisual(state.Box, state.InnerMark, state.Checked);
                if (state.Callback != null) state.Callback(state.Checked);
            })));

            SetLayoutSize(go, width, width, height, height, 0f);
            return btn;
        }

        internal static void UpdateCheckboxVisual(Image box, GameObject innerMark, bool isChecked)
        {
            if (box != null) box.color = isChecked ? UiStyle.CheckBoxOn : UiStyle.CheckBoxOff;
            if (innerMark != null) innerMark.SetActive(isChecked);
            else if (box != null)
            {
                Transform child = box.transform.Find("InnerMark");
                if (child != null) child.gameObject.SetActive(isChecked);
            }
        }

        internal static TMP_InputField CreateInputField(
            string name,
            Transform parent,
            UiStyle style,
            string placeholder,
            float width,
            float height,
            float fontSize,
            Action<string> onValueChanged)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject go = CreateRect(name, parent, layer);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            Image bg = AddBackground(go, UiStyle.ControlBg, true);
            AddBorder(go, UiStyle.BorderSubtle);

            GameObject areaGo = CreateRect("TextArea", go.transform, layer);
            RectTransform areaRt = areaGo.GetComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = Vector2.one;
            areaRt.offsetMin = new Vector2(10f, 3f);
            areaRt.offsetMax = new Vector2(-10f, -3f);
            areaGo.AddComponent<RectMask2D>();

            TextMeshProUGUI ph = CreateText("Placeholder", areaGo.transform, style, placeholder, fontSize,
                UiStyle.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            TextMeshProUGUI txt = CreateText("Text", areaGo.transform, style, string.Empty, fontSize,
                UiStyle.TextPrimary, TextAlignmentOptions.MidlineLeft, false);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.targetGraphic = bg;
            input.textViewport = areaRt;
            input.textComponent = txt;
            input.placeholder = ph;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            input.caretColor = UiStyle.TextGold;
            input.selectionColor = new Color(0.84f, 0.68f, 0.36f, 0.35f);
            input.characterLimit = 40;
            if (style != null && style.Font != null) input.fontAsset = style.Font;

            if (onValueChanged != null)
            {
                input.onValueChanged.AddListener(DelegateSupport.ConvertDelegate<UnityAction<string>>(onValueChanged));
            }

            if (width > 0f)
            {
                SetLayoutSize(go, width, width, height, height, 0f);
            }
            else
            {
                SetLayoutSize(go, 140f, 220f, height, height, 1f);
            }

            return input;
        }

        internal static ScrollRect CreateScrollView(
            string name,
            Transform parent,
            Color bgColor,
            out RectTransform contentRt)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject root = CreateRect(name, parent, layer);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            AddBackground(root, bgColor, true);

            GameObject viewport = CreateRect("Viewport", root.transform, layer);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(4f, 4f);
            vpRt.offsetMax = new Vector2(-16f, -4f);
            viewport.AddComponent<RectMask2D>();
            AddBackground(viewport, new Color(0f, 0f, 0f, 0.001f), true);

            GameObject content = CreateRect("Content", viewport.transform, layer);
            contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.spacing = 4f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Vertical Scrollbar (right edge, draggable gold thumb on dark track)
            GameObject sbGo = CreateRect("ScrollbarVertical", root.transform, layer);
            RectTransform sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-13f, 4f);
            sbRt.offsetMax = new Vector2(-3f, -4f);
            AddBackground(sbGo, new Color(0.14f, 0.15f, 0.20f, 0.90f), true);

            GameObject slideArea = CreateRect("SlidingArea", sbGo.transform, layer);
            RectTransform slideRt = slideArea.GetComponent<RectTransform>();
            slideRt.anchorMin = Vector2.zero;
            slideRt.anchorMax = Vector2.one;
            slideRt.offsetMin = new Vector2(1f, 2f);
            slideRt.offsetMax = new Vector2(-1f, -2f);

            GameObject handleGo = CreateRect("Handle", slideArea.transform, layer);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            Image handleImg = AddBackground(handleGo, new Color(0.76f, 0.63f, 0.36f, 0.90f), true);

            Scrollbar sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            ColorBlock scb = sb.colors;
            scb.normalColor = Color.white;
            scb.highlightedColor = new Color(1.18f, 1.15f, 1.08f, 1f);
            scb.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            scb.colorMultiplier = 1f;
            sb.colors = scb;

            ScrollRect sr = root.AddComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            sr.verticalScrollbarSpacing = 3f;
            return sr;
        }

        internal static ScrollRect CreateGridScrollView(
            string name,
            Transform parent,
            int columns,
            Vector2 cellSize,
            Vector2 spacing,
            out RectTransform contentRt,
            out GridLayoutGroup gridLayout)
        {
            int layer = parent != null ? parent.gameObject.layer : 5;
            GameObject root = CreateRect(name, parent, layer);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            GameObject viewport = CreateRect("Viewport", root.transform, layer);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(0f, 0f);
            vpRt.offsetMax = new Vector2(-16f, 0f);
            viewport.AddComponent<RectMask2D>();
            AddBackground(viewport, new Color(0f, 0f, 0f, 0.001f), true);

            GameObject content = CreateRect("Content", viewport.transform, layer);
            contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            gridLayout = content.AddComponent<GridLayoutGroup>();
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = columns;
            gridLayout.cellSize = cellSize;
            gridLayout.spacing = spacing;
            gridLayout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            gridLayout.startAxis = GridLayoutGroup.Axis.Horizontal;
            gridLayout.childAlignment = TextAnchor.UpperLeft;
            gridLayout.padding = new RectOffset(4, 4, 8, 12);

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Vertical Scrollbar (right edge, draggable gold thumb on dark track)
            GameObject sbGo = CreateRect("ScrollbarVertical", root.transform, layer);
            RectTransform sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-12f, 4f);
            sbRt.offsetMax = new Vector2(-2f, -4f);
            AddBackground(sbGo, new Color(0.14f, 0.15f, 0.20f, 0.75f), true);

            GameObject slideArea = CreateRect("SlidingArea", sbGo.transform, layer);
            RectTransform slideRt = slideArea.GetComponent<RectTransform>();
            slideRt.anchorMin = Vector2.zero;
            slideRt.anchorMax = Vector2.one;
            slideRt.offsetMin = new Vector2(1f, 2f);
            slideRt.offsetMax = new Vector2(-1f, -2f);

            GameObject handleGo = CreateRect("Handle", slideArea.transform, layer);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            Image handleImg = AddBackground(handleGo, new Color(0.76f, 0.63f, 0.36f, 0.90f), true);

            Scrollbar sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            ColorBlock scb = sb.colors;
            scb.normalColor = Color.white;
            scb.highlightedColor = new Color(1.18f, 1.15f, 1.08f, 1f);
            scb.pressedColor = new Color(0.85f, 0.80f, 0.72f, 1f);
            scb.colorMultiplier = 1f;
            sb.colors = scb;

            ScrollRect sr = root.AddComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 48f;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            sr.verticalScrollbarSpacing = 4f;
            return sr;
        }

        internal static Color ParseHexColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            Color parsed;
            if (ColorUtility.TryParseHtmlString(hex, out parsed))
                return parsed;
            return fallback;
        }

        internal static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != null)
                {
                    UnityEngine.Object.Destroy(child.gameObject);
                }
            }
        }

        private sealed class CheckboxState
        {
            public bool Checked;
            public Image Box;
            public GameObject InnerMark;
            public Action<bool> Callback;
        }
    }
}
