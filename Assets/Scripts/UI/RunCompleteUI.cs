using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Full-screen "run complete" overlay.
//
// It builds its own canvas at runtime, so it needs nothing in the scene.
// To restyle it, replace the body of Build() or swap this for a prefab.
public class RunCompleteUI : MonoBehaviour
{
    private static RunCompleteUI current;

    private Action onButtonPressed;
    private Button button;

    public static void Show(
        string title,
        string body,
        string buttonLabel,
        Action onButton)
    {
        if (current != null)
            return;

        GameObject root = new GameObject("RunCompleteCanvas");

        current = root.AddComponent<RunCompleteUI>();
        current.onButtonPressed = onButton;
        current.Build(title, body, buttonLabel);
    }

    private void Build(string title, string body, string buttonLabel)
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // Above every other canvas in the game scene.
        canvas.sortingOrder = 5000;

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        gameObject.AddComponent<GraphicRaycaster>();

        // Dark backdrop. It also blocks clicks on the game behind it.
        RectTransform backdrop = CreateRect("Backdrop", transform);
        Stretch(backdrop);

        Image backdropImage = backdrop.gameObject.AddComponent<Image>();
        backdropImage.color = new Color(0f, 0f, 0f, 0.85f);

        CreateText(
            "Title",
            backdrop,
            title,
            96f,
            new Vector2(0f, 140f),
            new Vector2(1400f, 160f)
        );

        CreateText(
            "Body",
            backdrop,
            body,
            40f,
            new Vector2(0f, 20f),
            new Vector2(1400f, 100f)
        );

        RectTransform buttonRect = CreateRect("Button", backdrop);
        buttonRect.sizeDelta = new Vector2(380f, 96f);
        buttonRect.anchoredPosition = new Vector2(0f, -150f);

        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = new Color(1f, 0.72f, 0.1f, 1f);

        button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(HandleButtonPressed);

        TextMeshProUGUI label = CreateText(
            "Label",
            buttonRect,
            buttonLabel,
            40f,
            Vector2.zero,
            buttonRect.sizeDelta
        );

        label.color = Color.black;

        // Only the button should receive the click.
        label.raycastTarget = false;
    }

    private void HandleButtonPressed()
    {
        // One press only: the menu transition takes a moment.
        if (button != null)
            button.interactable = false;

        Action callback = onButtonPressed;
        onButtonPressed = null;

        callback?.Invoke();
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);

        return (RectTransform)child.transform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        string content,
        float fontSize,
        Vector2 position,
        Vector2 size)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        TextMeshProUGUI text =
            rect.gameObject.AddComponent<TextMeshProUGUI>();

        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;

        return text;
    }
}
