using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace KnownIssues.UI
{
    /// <summary>
    /// The retro desktop look, shared by every P3 widget: grey bevelled windows, coloured title bars,
    /// recessed tracks. Colours match P1's Settings menu so the whole game reads as one operating system.
    /// Everything is built from plain Images, so no sprite assets are needed.
    /// </summary>
    public static class Retro
    {
        public static readonly Color WindowBg = new Color(0.76f, 0.76f, 0.75f, 0.98f);
        public static readonly Color BevelLight = new Color(0.97f, 0.97f, 0.97f, 1f);
        public static readonly Color BevelDark = new Color(0.24f, 0.24f, 0.25f, 1f);
        public static readonly Color Recessed = new Color(0.64f, 0.65f, 0.65f, 1f);
        public static readonly Color TitleBar = new Color(0.11f, 0.36f, 0.48f, 1f);
        public static readonly Color DangerTitleBar = new Color(0.58f, 0.16f, 0.16f, 1f);
        public static readonly Color Track = new Color(0.25f, 0.26f, 0.27f, 1f);
        public static readonly Color Text = new Color(0.06f, 0.06f, 0.07f, 1f);
        public static readonly Color MutedText = new Color(0.28f, 0.28f, 0.30f, 1f);
        public static readonly Color Healthy = new Color(0.18f, 0.72f, 0.3f, 1f);
        public static readonly Color Danger = new Color(0.86f, 0.18f, 0.16f, 1f);
        public static readonly Color Desktop = new Color(0.05f, 0.33f, 0.38f, 1f);

        public const int UILayer = 5;

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UILayer };
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Stretches a rect over its parent, with an optional inset in pixels.</summary>
        public static RectTransform Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            return rect;
        }

        /// <summary>Anchors a rect at one point of its parent with a fixed size.</summary>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static Image Panel(string name, Transform parent, Color color, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static TextMeshProUGUI Label(string name, Transform parent, string text, float size, Color color,
            FontStyles style = FontStyles.Normal, TextAlignmentOptions align = TextAlignmentOptions.Left)
        {
            RectTransform rect = Rect(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.fontStyle = style;
            label.alignment = align;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal;
            return label;
        }

        /// <summary>Light top-left and dark bottom-right edges; inset swaps them for a pressed look.</summary>
        public static void Bevel(RectTransform target, float thickness = 2f, bool inset = false)
        {
            Color topLeft = inset ? BevelDark : BevelLight;
            Color bottomRight = inset ? BevelLight : BevelDark;
            Edge("BevelTop", target, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero, topLeft);
            Edge("BevelLeft", target, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f), topLeft);
            Edge("BevelBottom", target, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness), bottomRight);
            Edge("BevelRight", target, new Vector2(1f, 0f), Vector2.one, new Vector2(-thickness, 0f), Vector2.zero, bottomRight);
        }

        static void Edge(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            Image edge = Panel(name, parent, color);
            RectTransform rect = edge.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        /// <summary>
        /// A bevelled window with a title bar. Returns the window; <paramref name="body"/> is the area under
        /// the title bar where content goes.
        /// </summary>
        public static RectTransform Window(string name, Transform parent, string title, Color titleColor,
            out RectTransform body, out TextMeshProUGUI titleText, float titleHeight = 34f)
        {
            Image window = Panel(name, parent, WindowBg, true);
            RectTransform rect = window.rectTransform;
            Bevel(rect, 3f);

            Image bar = Panel("TitleBar", rect, titleColor);
            RectTransform barRect = bar.rectTransform;
            barRect.anchorMin = new Vector2(0f, 1f);
            barRect.anchorMax = Vector2.one;
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.offsetMin = new Vector2(5f, -titleHeight - 5f);
            barRect.offsetMax = new Vector2(-5f, -5f);

            titleText = Label("Title", barRect, title, titleHeight * 0.55f, Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            Stretch(titleText.rectTransform, 0f).offsetMin = new Vector2(10f, 0f);
            titleText.textWrappingMode = TextWrappingModes.NoWrap;

            Image close = Panel("CloseBox", barRect, WindowBg);
            Place(close.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(titleHeight - 10f, titleHeight - 10f));
            Bevel(close.rectTransform, 1.5f);
            TextMeshProUGUI x = Label("X", close.rectTransform, "x", titleHeight * 0.5f, Text, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(x.rectTransform);

            body = Rect("Body", rect);
            body.anchorMin = Vector2.zero;
            body.anchorMax = Vector2.one;
            body.offsetMin = new Vector2(12f, 12f);
            body.offsetMax = new Vector2(-12f, -titleHeight - 14f);
            return rect;
        }

        public static Button Button(string name, Transform parent, string text, float fontSize = 24f)
        {
            Image bg = Panel(name, parent, WindowBg, true);
            Bevel(bg.rectTransform, 2f);
            Button button = bg.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.9f, 0.95f, 1f, 1f);
            colors.selectedColor = new Color(0.75f, 0.88f, 1f, 1f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.colorMultiplier = 1f;
            button.colors = colors;

            TextMeshProUGUI label = Label("Text", bg.rectTransform, text, fontSize, Text, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        /// <summary>A screen-space overlay canvas scaled for 1920x1080.</summary>
        public static Canvas Canvas(string name, Transform parent, int sortingOrder, bool raycasts)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UILayer };
            go.transform.SetParent(parent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            if (raycasts)
            {
                go.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }

        public static CanvasGroup Group(GameObject go, float alpha)
        {
            CanvasGroup group = go.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = go.AddComponent<CanvasGroup>();
            }

            group.alpha = alpha;
            return group;
        }
    }
}
