using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Small helpers for UI that is built in code instead of in a scene
// (options menu, tutorial box). Plain coloured rectangles and the
// default TextMeshPro font: simple on purpose, easy to restyle later
// or to replace with a prefab.
public static class RuntimeUI
{
    public static readonly Color PanelColor =
        new Color(0.09f, 0.09f, 0.12f, 0.97f);

    public static readonly Color ControlColor =
        new Color(0.22f, 0.22f, 0.28f, 1f);

    public static readonly Color AccentColor =
        new Color(1f, 0.72f, 0.1f, 1f);

    // ============================================================
    // CANVAS
    // ============================================================

    // Adds a full-screen overlay canvas to "root".
    public static Canvas CreateCanvas(GameObject root, int sortingOrder)
    {
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        return canvas;
    }

    // ============================================================
    // RECTS
    // ============================================================

    public static RectTransform CreateRect(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);

        RectTransform rect = (RectTransform)child.transform;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        return rect;
    }

    public static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // Pins a rect to a point of its parent (0,0 = bottom left,
    // 1,1 = top right) and uses the same point as its pivot.
    public static void Anchor(RectTransform rect, Vector2 corner)
    {
        Vector2 position = rect.anchoredPosition;

        rect.anchorMin = corner;
        rect.anchorMax = corner;
        rect.pivot = corner;
        rect.anchoredPosition = position;
    }

    public static Image CreatePanel(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size,
        Color color)
    {
        RectTransform rect = CreateRect(name, parent, position, size);

        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;

        return image;
    }

    // ============================================================
    // TEXT
    // ============================================================

    public static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        float fontSize,
        Vector2 position,
        Vector2 size,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        RectTransform rect = CreateRect(name, parent, position, size);

        TextMeshProUGUI text =
            rect.gameObject.AddComponent<TextMeshProUGUI>();

        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;

        return text;
    }

    // ============================================================
    // BUTTON
    // ============================================================

    public static Button CreateButton(
        string name,
        Transform parent,
        string label,
        Vector2 position,
        Vector2 size,
        Color color,
        Color labelColor)
    {
        Image image = CreatePanel(name, parent, position, size, color);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TextMeshProUGUI text = CreateText(
            "Label",
            image.transform,
            label,
            Mathf.Min(34f, size.y * 0.5f),
            Vector2.zero,
            size);

        text.color = labelColor;

        return button;
    }

    // ============================================================
    // SLIDER (0 - 1)
    // ============================================================

    public static Slider CreateSlider(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size)
    {
        RectTransform root = CreateRect(name, parent, position, size);

        // Track.
        RectTransform track = CreateRect(
            "Background", root, Vector2.zero, Vector2.zero);

        track.anchorMin = new Vector2(0f, 0.3f);
        track.anchorMax = new Vector2(1f, 0.7f);
        track.offsetMin = Vector2.zero;
        track.offsetMax = Vector2.zero;

        track.gameObject.AddComponent<Image>().color = ControlColor;

        // Filled part.
        RectTransform fillArea = CreateRect(
            "Fill Area", root, Vector2.zero, Vector2.zero);

        fillArea.anchorMin = new Vector2(0f, 0.3f);
        fillArea.anchorMax = new Vector2(1f, 0.7f);
        fillArea.offsetMin = Vector2.zero;
        fillArea.offsetMax = Vector2.zero;

        RectTransform fill = CreateRect(
            "Fill", fillArea, Vector2.zero, Vector2.zero);

        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        Image fillImage = fill.gameObject.AddComponent<Image>();
        fillImage.color = AccentColor;
        fillImage.raycastTarget = false;

        // Handle.
        float handleWidth = Mathf.Max(16f, size.y * 0.6f);

        RectTransform handleArea = CreateRect(
            "Handle Slide Area", root, Vector2.zero, Vector2.zero);

        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(handleWidth * 0.5f, 0f);
        handleArea.offsetMax = new Vector2(-handleWidth * 0.5f, 0f);

        RectTransform handle = CreateRect(
            "Handle", handleArea, Vector2.zero, Vector2.zero);

        handle.anchorMin = new Vector2(0f, 0f);
        handle.anchorMax = new Vector2(0f, 1f);
        handle.sizeDelta = new Vector2(handleWidth, 0f);

        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = Color.white;

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;

        return slider;
    }

    // ============================================================
    // TOGGLE (checkbox with a label)
    // ============================================================

    public static Toggle CreateToggle(
        string name,
        Transform parent,
        string label,
        Vector2 position,
        Vector2 size,
        float fontSize = 30f)
    {
        RectTransform root = CreateRect(name, parent, position, size);

        float boxSize = Mathf.Min(size.y, 44f);

        RectTransform box = CreateRect(
            "Box",
            root,
            new Vector2(boxSize * 0.5f, 0f),
            new Vector2(boxSize, boxSize));

        box.anchorMin = new Vector2(0f, 0.5f);
        box.anchorMax = new Vector2(0f, 0.5f);

        Image boxImage = box.gameObject.AddComponent<Image>();
        boxImage.color = ControlColor;

        RectTransform check = CreateRect(
            "Checkmark",
            box,
            Vector2.zero,
            new Vector2(boxSize * 0.6f, boxSize * 0.6f));

        Image checkImage = check.gameObject.AddComponent<Image>();
        checkImage.color = AccentColor;
        checkImage.raycastTarget = false;

        TextMeshProUGUI text = CreateText(
            "Label",
            root,
            label,
            fontSize,
            Vector2.zero,
            Vector2.zero,
            TextAlignmentOptions.Left);

        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(boxSize + 16f, 0f);
        textRect.offsetMax = Vector2.zero;

        // Clicking the label also toggles.
        text.raycastTarget = true;

        Toggle toggle = root.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = boxImage;
        toggle.graphic = checkImage;

        return toggle;
    }
}
