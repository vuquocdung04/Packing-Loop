using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Bộ dựng UI bằng code cho GameTool (không cần prefab / art của game → chép sang project khác chạy luôn).
/// Kích thước theo canvas tham chiếu 1080x1920.
/// "Binder" = hàm cập nhật giá trị động, GameTool gọi lại mỗi 0.25s khi tab đang mở.
/// </summary>
public static class GameToolUi
{
    public enum Style { Normal, Primary, Danger }

    public static readonly Color Panel = Hex(0x14171F);
    public static readonly Color Card = Hex(0x1E222C);
    public static readonly Color Chip = Hex(0x262B37);
    public static readonly Color ChipOff = Hex(0x0F1218);
    public static readonly Color Fg = Hex(0xD9E0EB);
    public static readonly Color Muted = Hex(0x8B94A5);
    public static readonly Color White = Color.white;
    public static readonly Color Accent = Hex(0x3385F2);
    public static readonly Color AccentSoft = Hex(0x5C9DF5);
    public static readonly Color Danger = Hex(0xE6544A);
    public static readonly Color Good = Hex(0x3DDC84);
    public static readonly Color Bad = Hex(0xFF5A5A);
    public static readonly Color Warn = Hex(0xF5C04A);
    public static readonly Color On = Hex(0x2A8A55);

    public const int SizeTitle = 46;
    public const int SizeSub = 26;
    public const int SizeTab = 28;
    public const int SizeSection = 30;
    public const int SizeRow = 29;
    public const int SizeButton = 30;
    public const int SizeHint = 24;
    public const float ButtonHeight = 100f;

    private static Font font;
    private static Sprite round;

    /// <summary>Binder của trang đang dựng (GameTool gán trước khi gọi tab.Build).</summary>
    public static List<Action> Binders;

    /// <summary>Font hệ thống (LegacyRuntime = Arial động, fallback font OS → có tiếng Việt).</summary>
    public static Font Font
    {
        get
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
        set => font = value;
    }

    public static Sprite Round
    {
        get
        {
            if (round == null) round = CreateRound(64, 22);
            return round;
        }
    }

    private static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

    private static Sprite CreateRound(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        float b = radius + 2;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }

    // ========== KHỐI CƠ BẢN ==========

    public static RectTransform Node(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    public static Image Bg(RectTransform rt, Color color, float roundness = 1f)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;

        if (roundness > 0f)
        {
            img.sprite = Round;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / roundness;
        }

        return img;
    }

    public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
    {
        var rt = Node("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.fontSize = size;
        t.color = color;
        t.alignment = anchor;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.supportRichText = true;
        return t;
    }

    public static LayoutElement Layout(Component c, float minHeight = -1f, float flexWidth = -1f, float prefWidth = -1f, float prefHeight = -1f)
    {
        var le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();

        le.minHeight = minHeight;
        le.flexibleWidth = flexWidth;
        le.preferredWidth = prefWidth;
        le.preferredHeight = prefHeight;
        return le;
    }

    public static VerticalLayoutGroup VBox(RectTransform rt, float spacing, RectOffset padding = null)
    {
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = padding ?? new RectOffset();
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    public static HorizontalLayoutGroup HBox(RectTransform rt, float spacing, RectOffset padding = null)
    {
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = padding ?? new RectOffset();
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.MiddleLeft;
        return h;
    }

    public static void Bind(Action a)
    {
        a();
        Binders?.Add(a);
    }

    // ========== THÀNH PHẦN ==========

    public static void Section(Transform parent, string title)
    {
        var t = Label(parent, title.ToUpperInvariant(), SizeSection, AccentSoft);
        Layout(t, 64f).preferredHeight = 64f;
        t.alignment = TextAnchor.LowerLeft;
    }

    public static RectTransform CardBox(Transform parent)
    {
        var rt = Node("Card", parent);
        Bg(rt, Card, 1.4f);
        VBox(rt, 0f, new RectOffset(30, 30, 8, 8));
        return rt;
    }

    public static void Hint(Transform parent, string text)
    {
        var t = Label(parent, text, SizeHint, Muted);
        Layout(t, 40f);
    }

    public static Text Row(Transform parent, string label, Func<string> value, Func<Color> color = null)
    {
        var rt = Node("Row", parent);
        HBox(rt, 20f, new RectOffset(0, 0, 14, 14)).childAlignment = TextAnchor.MiddleLeft;
        Layout(rt, 74f);

        var k = Label(rt, label, SizeRow, Muted);
        Layout(k, -1f, 1f);

        var v = Label(rt, "", SizeRow, White, TextAnchor.MiddleRight);
        v.fontStyle = FontStyle.Bold;
        Layout(v, -1f, 1.3f);

        Bind(() =>
        {
            v.text = value != null ? value() : "";
            v.color = color != null ? color() : White;
        });

        return v;
    }

    public static Text RowState(Transform parent, string label, Func<bool> ok, string okText, string badText)
    {
        return Row(parent, label, () => ok() ? okText : badText, () => ok() ? Good : Bad);
    }

    public static Button Button(Transform parent, string text, Style style, UnityAction onClick, Func<string> dynamicText = null)
    {
        var rt = Node("Btn", parent);
        var img = Bg(rt, style == Style.Primary ? Accent : style == Style.Danger ? Danger : Chip, 1.2f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        var colors = b.colors;
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        b.colors = colors;
        b.onClick.AddListener(onClick);
        Layout(rt, ButtonHeight, 1f).preferredHeight = ButtonHeight;

        var t = Label(rt, text, SizeButton, White, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform, 10f, 10f, 4f, 4f);

        if (dynamicText != null) Bind(() => t.text = dynamicText());

        return b;
    }

    public static RectTransform Buttons(Transform parent, params (string text, Style style, UnityAction action)[] items)
    {
        var rt = Node("Buttons", parent);
        var h = HBox(rt, 12f);
        h.childForceExpandWidth = true;
        Layout(rt, ButtonHeight);

        foreach (var item in items) Button(rt, item.text, item.style, item.action);

        return rt;
    }

    public static Button Pill(Transform parent, Func<bool> isOn, UnityAction onClick, Func<string> text = null)
    {
        var rt = Node("Pill", parent);
        var img = Bg(rt, ChipOff, 2.2f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        Layout(rt, 84f, -1f, 190f, 84f);

        var t = Label(rt, "", SizeButton - 2, Muted, TextAnchor.MiddleCenter);
        Stretch(t.rectTransform);

        Bind(() =>
        {
            bool on = isOn();
            img.color = on ? On : ChipOff;
            t.color = on ? White : Muted;
            t.text = text != null ? text() : on ? "BẬT" : "TẮT";
        });

        return b;
    }

    public static void Toggle(Transform parent, string label, Func<bool> isOn, Action<bool> set)
    {
        var rt = Node("Toggle", parent);
        HBox(rt, 16f, new RectOffset(6, 0, 8, 8));
        Layout(rt, 96f);

        var k = Label(rt, label, SizeRow + 1, White);
        Layout(k, -1f, 1f);

        Pill(rt, isOn, () => set(!isOn()));
    }

    public static InputField Input(Transform parent, string initial, float width, InputField.ContentType type = InputField.ContentType.Standard, string placeholder = "")
    {
        var rt = Node("Input", parent);
        var img = Bg(rt, ChipOff, 1.2f);
        var input = rt.gameObject.AddComponent<InputField>();
        input.targetGraphic = img;
        Layout(rt, 92f, width < 0f ? 1f : -1f, width, 92f);

        var ph = Label(rt, placeholder, SizeRow, Muted);
        ph.fontStyle = FontStyle.Italic;
        Stretch(ph.rectTransform, 24f, 16f, 4f, 4f);

        var t = Label(rt, "", SizeRow, White);
        t.supportRichText = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        Stretch(t.rectTransform, 24f, 16f, 4f, 4f);

        input.textComponent = t;
        input.placeholder = ph;
        input.contentType = type;
        input.lineType = InputField.LineType.SingleLine;
        input.text = initial;
        return input;
    }

    public static InputField InputLine(Transform parent, string label, string initial, string button, Action<string> onSubmit, InputField.ContentType type = InputField.ContentType.IntegerNumber)
    {
        var rt = Node("InputLine", parent);
        HBox(rt, 14f, new RectOffset(6, 0, 8, 8));
        Layout(rt, 100f);

        var k = Label(rt, label, SizeRow + 1, White);
        Layout(k, -1f, 1f);

        var input = Input(rt, initial, 240f, type);
        var b = Button(rt, button, Style.Primary, () => onSubmit(input.text));
        Layout(b, ButtonHeight, -1f, 170f, ButtonHeight);
        return input;
    }

    public static ScrollRect Scroll(RectTransform rt, out RectTransform content)
    {
        var scroll = rt.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        var viewport = Node("Viewport", rt);
        Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);

        content = Node("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        VBox(content, 10f, new RectOffset(0, 0, 0, 30));
        var fit = content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        return scroll;
    }
}
