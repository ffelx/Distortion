using System;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Distortion.Quest
{
    public enum QuestButtonStyle { Overlay, Quiet, Primary, Row, SelectedRow, Outlined }

    public sealed class QuestSkin : IDisposable
    {
        public static readonly Color Foreground = new Color32(237, 234, 226, 255);
        public static readonly Color Muted = new Color32(183, 181, 174, 255);
        public static readonly Color Focus = new Color32(240, 207, 158, 255);
        public static readonly Color Ink = new Color32(42, 35, 29, 255);
        public static readonly Color Surface = new Color32(25, 24, 23, 253);
        public static readonly Color Selected = new Color32(61, 57, 51, 255);
        public static readonly Color Primary = new Color32(203, 192, 171, 255);
        public static readonly Color TransparentHit = new Color32(0, 0, 0, 1);
        public Font Sans { get; }
        public Font Serif { get; }
        public Font Handwriting { get; }
        public static readonly Color PenInk = new Color32(31, 55, 96, 255);
        private readonly Action buttonSound;
        private Texture2D scrim, paper, edgeShade;

        public QuestSkin(Action buttonSound = null)
        {
            this.buttonSound = buttonSound;
            Sans = Resources.Load<Font>("QuestSans") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Serif = Resources.Load<Font>("QuestSerif") ?? Sans;
            Handwriting = Resources.Load<Font>("QuestHand") ?? Serif;
        }

        public static RectTransform Rect(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0, 1);
            r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        public static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero;
        }

        public static T AttachGraphic<T>(RectTransform r) where T : Graphic
        {
            if (!r.TryGetComponent<CanvasRenderer>(out _))
                r.gameObject.AddComponent<CanvasRenderer>();
            return r.gameObject.AddComponent<T>();
        }

        public static RectTransform Panel(RectTransform parent, string name, float x, float y, float w, float h, Color color, bool raycast = false)
        {
            var r = Rect(parent, name, x, y, w, h);
            var image = AttachGraphic<Image>(r);
            image.color = color;
            image.raycastTarget = raycast;
            return r;
        }

        public Text Label(RectTransform parent, string text, float x, float y, float w, float h, int size, Color color,
            bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft, Font customFont = null, bool shadow = false)
        {
            var r = Rect(parent, string.IsNullOrEmpty(text) ? "Text" : text, x, y, w, h);
            var label = AttachGraphic<Text>(r);
            label.font = customFont != null ? customFont : Sans;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color;
            label.alignment = alignment;
            label.lineSpacing = 1.13f;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = text;
            if (shadow) AddShadow(label);
            return label;
        }

        private static void AddShadow(Graphic graphic)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .75f);
            shadow.effectDistance = new Vector2(1, -1);
        }

        public QuestGlyph Glyph(RectTransform parent, QuestGlyphKind kind, float x, float y, float size, Color color, bool shadow = false)
        {
            var glyph = AttachGraphic<QuestGlyph>(Rect(parent, kind.ToString(), x, y, size, size));
            glyph.Kind = kind;
            glyph.color = color;
            glyph.raycastTarget = false;
            if (shadow) AddShadow(glyph);
            return glyph;
        }

        public RectTransform SoftBackground(RectTransform parent, float x, float y, float w, float h, float opacity)
        {
            var r = Rect(parent, "Soft background", x, y, w, h);
            var raw = AttachGraphic<RawImage>(r);
            raw.texture = scrim ??= BuildScrim();
            raw.color = new Color(0, 0, 0, opacity);
            raw.raycastTarget = false;
            return r;
        }

        public RectTransform TopShade(RectTransform parent, float w, float h, float opacity)
        {
            var r = Rect(parent, "Top edge shade", 0, 0, w, h);
            var raw = AttachGraphic<RawImage>(r);
            if (edgeShade == null)
            {
                edgeShade = new Texture2D(1, 64, TextureFormat.RGBA32, false);
                edgeShade.name = "UI | top edge";
                edgeShade.wrapMode = TextureWrapMode.Clamp;
                var pixels = new Color32[64];
                for (int y = 0; y < pixels.Length; y++)
                {
                    float t = y / 63f;
                    pixels[y] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(t * t * 255));
                }
                edgeShade.SetPixels32(pixels);
                edgeShade.Apply(false, true);
            }
            raw.texture = edgeShade;
            raw.color = new Color(0, 0, 0, opacity);
            raw.raycastTarget = false;
            return r;
        }

        public Button Button(RectTransform parent, string caption, float x, float y, float w, float h, Action action,
            QuestButtonStyle style = QuestButtonStyle.Quiet, QuestGlyphKind? icon = null,
            bool iconRight = false, int fontSize = 22, TextAnchor align = TextAnchor.MiddleCenter)
        {
            bool primary = style == QuestButtonStyle.Primary;
            bool selected = style == QuestButtonStyle.SelectedRow;
            bool overlay = style == QuestButtonStyle.Overlay;
            bool outlined = style == QuestButtonStyle.Outlined;
            var r = Panel(parent, string.IsNullOrEmpty(caption) ? "Button" : caption, x, y, w, h,
                primary ? Primary : selected ? Selected : outlined ? new Color32(104, 87, 67, 255) : TransparentHit, true);
            var image = r.GetComponent<Image>();
            if (outlined)
                Panel(r, "Face", 1.5f, 1.5f, w - 3, h - 3, new Color32(9, 14, 20, 255));
            float textLeft = 10;
            float textWidth = w - 20;
            if (icon.HasValue)
            {
                float iconSize = Mathf.Min(26, h - 12);
                float iconX = string.IsNullOrEmpty(caption) ? (w - iconSize) / 2 : iconRight ? w - 13 - iconSize : 12;
                Glyph(r, icon.Value, iconX, (h - iconSize) / 2, iconSize, primary ? Ink : Foreground, overlay);
                if (!iconRight) textLeft = 47;
                textWidth = w - 57;
            }
            Color tint = primary ? Ink : style == QuestButtonStyle.Quiet ? Muted : Foreground;
            var label = Label(r, caption, textLeft, 0, Mathf.Max(1, textWidth), h, fontSize, tint,
                false, align, shadow: overlay);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(17, fontSize - 3);
            label.resizeTextMaxSize = fontSize;
            var button = r.gameObject.AddComponent<Button>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = primary || selected || string.IsNullOrEmpty(caption) ? image : label;
            if (string.IsNullOrEmpty(caption) && icon.HasValue) button.targetGraphic = r.GetComponentInChildren<QuestGlyph>();
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = button.targetGraphic == image ? new Color(1.12f, 1.1f, 1.05f) : Focus;
            colors.pressedColor = new Color(.70f, .68f, .65f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(.55f, .55f, .55f, .75f);
            colors.fadeDuration = .09f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                buttonSound?.Invoke();
                action?.Invoke();
            });
            return button;
        }

        public Texture2D Paper => paper ??= BuildPaper();

        public RectTransform Document(RectTransform parent, string text, float x, float y, float w, float h, int fontSize, bool handwritten = false)
        {
            var root = Rect(parent, "Paper document", x, y, w, h);
            var shadow = AttachGraphic<RawImage>(Rect(root, "Paper shadow", 3, 6, w, h));
            shadow.texture = paper ??= BuildPaper();
            shadow.color = new Color(0, 0, 0, .45f);
            shadow.raycastTarget = false;
            var raw = AttachGraphic<RawImage>(Rect(root, "Sheet", 0, 0, w, h));
            raw.texture = paper;
            raw.raycastTarget = false;
            if (text.Length >= 2 && text[0] == '«' && text[text.Length - 1] == '»')
                text = text.Substring(1, text.Length - 2);
            if (handwritten)
            {
                // Keep both samples at the same scale in the two comparison slots.
                bool compact = w < 400;
                int size = compact ? 27 : fontSize + 10;
                float inset = compact ? 16 : 28;
                var writing = Label(root, text, inset, 16, w - inset * 2, h - 28, size, PenInk,
                    false, TextAnchor.MiddleCenter, Handwriting);
                writing.lineSpacing = .97f;
                writing.resizeTextForBestFit = true;
                writing.resizeTextMinSize = compact ? 19 : 28;
                writing.resizeTextMaxSize = size;
                return root;
            }
            var label = Label(root, text, 45, 31, w - 90, h - 58, fontSize, Ink, false,
                TextAnchor.MiddleCenter, Serif);
            label.fontStyle = FontStyle.Italic;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(18, fontSize - 8);
            label.resizeTextMaxSize = fontSize;
            label.lineSpacing = 1.28f;
            return root;
        }

        private static Texture2D BuildScrim()
        {
            const int width = 128, height = 64;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "UI | feathered backing";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float fx = Mathf.Min(x, width - 1 - x) / 16f;
                float fy = Mathf.Min(y, height - 1 - y) / 15f;
                float a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(fx)) * Mathf.SmoothStep(0, 1, Mathf.Clamp01(fy));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static Texture2D BuildPaper()
        {
            const int width = 512, height = 272;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "UI | aged scrap";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var rng = new System.Random(4107);
            float[] left = TornEdge(height, rng, 1.4f), right = TornEdge(height, rng, .7f);
            float[] bottom = TornEdge(width, rng, 1.15f), top = TornEdge(width, rng, 1.8f);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float edgeX = Mathf.Min(x - 2 - left[y], width - 3 - x - right[y]);
                float edgeY = Mathf.Min(y - 2 - bottom[x], height - 3 - y - top[x]);
                float alpha = Mathf.Clamp01(Mathf.Min(edgeX, edgeY) + .3f);
                if (x >= 16 && x < width - 15 && y > height - 20)
                {
                    float dx = Mathf.Abs((x - 16) % 19 - 9);
                    float dy = Mathf.Abs(y - (height - 10));
                    if (dx < 2.5f && dy < 3.5f)
                        alpha *= 1 - Mathf.Clamp01(Mathf.Min(2.5f - dx, 3.5f - dy));
                }
                float grain = ((float)rng.NextDouble() - .5f) * 9;
                float fibre = Mathf.Sin(x * .22f + Mathf.Sin(y * .07f)) * 1.3f;
                float crease = Mathf.Exp(-Mathf.Pow((y - height * .46f) / 1.6f, 2)) * 4;
                float edge = (1 - Mathf.Clamp01(Mathf.Min(edgeX, edgeY) / 20)) * 8;
                float value = grain + fibre - crease - edge;
                pixels[y * width + x] = new Color32((byte)Mathf.Clamp(229 + value, 0, 255),
                    (byte)Mathf.Clamp(217 + value, 0, 255), (byte)Mathf.Clamp(194 + value, 0, 255),
                    (byte)Mathf.RoundToInt(alpha * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static float[] TornEdge(int length, System.Random rng, float amplitude)
        {
            var values = new float[length];
            float from = 0, to = 0;
            const int samples = 13;
            for (int i = 0; i < length; i++)
            {
                if (i % samples == 0) { from = to; to = ((float)rng.NextDouble() * 2 - 1) * amplitude; }
                values[i] = Mathf.Lerp(from, to, (i % samples) / (float)samples);
            }
            return values;
        }

        public void Dispose()
        {
            if (scrim != null) Object.Destroy(scrim);
            if (paper != null) Object.Destroy(paper);
            if (edgeShade != null) Object.Destroy(edgeShade);
        }
    }
}
