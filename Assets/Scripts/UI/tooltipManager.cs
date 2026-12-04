
using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class tooltipManager : MonoBehaviour
{
    [Header("Tooltip References")]
    [SerializeField] private TMP_Text tooltipText;
    [SerializeField] private GameObject tooltipObject;
    [SerializeField] private RectTransform tooltipBackground;
    [SerializeField] private RectTransform tooltipBackground2;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Tooltip Background Padding")]
    [SerializeField] private float backgroundPaddingY = 20f;

    [Header("Tooltip Background Width")]
    [SerializeField] private float backgroundWidth = 320f;

    [Header("Exponential Background Scaling")]
    [SerializeField] private float backgroundSizeMultiplier = 1.05f;
    [SerializeField] private float textLengthFactor = 1f;

    [Header("Debug")]
    [SerializeField] private bool debugMode = false;

    [Header("Tooltip Position")]
    [SerializeField]
    private Vector2 mouseOffset = new Vector2(15f, -15f);

    [Header("Animation")]
    [SerializeField] private float fadeSpeed = 10f;
    [SerializeField] private float popInScale = 1f;

    private RectTransform tooltipRect;
    private Canvas canvas;
    private bool isShowing;

    private void Awake()
    {
        if (tooltipObject != null)
            tooltipRect = tooltipObject.GetComponent<RectTransform>();

        if (canvasGroup == null && tooltipObject != null)
            canvasGroup = tooltipObject.GetComponent<CanvasGroup>();

        if (canvasGroup == null && tooltipObject != null)
            canvasGroup = tooltipObject.AddComponent<CanvasGroup>();

        canvas = GetComponentInParent<Canvas>();

        if (canvas == null)
            canvas = FindFirstObjectByType<Canvas>();

        HideTooltipImmediate();
    }

    private void Update()
    {
        if (!isShowing)
            return;

        FollowMouse();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = Mathf.MoveTowards(
                canvasGroup.alpha,
                1f,
                fadeSpeed * Time.unscaledDeltaTime
            );
        }

        if (tooltipRect != null)
        {
            tooltipRect.localScale = Vector3.Lerp(
                tooltipRect.localScale,
                Vector3.one * popInScale,
                fadeSpeed * Time.unscaledDeltaTime
            );
        }
    }

    // =========================================================
    // STATUS TOOLTIP
    // =========================================================

    public void ShowStatusTooltip(
        string statusId,
        float stunChance = 0f,
        int stunDuration = 1,
        float critDamageBonus = 0f
    )
    {
        if (tooltipText == null)
            return;

        ShowTooltipObject();

        switch (statusId.ToLower())
        {
            case "stun":
                tooltipText.text =
                    "<b>STUN</b>\n" +
                    "Cannot move or attack.\n" +
                    $"Chance: {stunChance:0}%\n" +
                    $"Duration: {stunDuration} turn" +
                    (stunDuration == 1 ? "" : "s");
                break;

            case "crit":
                tooltipText.text =
                    $"Bonus Damage: +{critDamageBonus:0.#}%";
                break;

            case "burn":
                tooltipText.text =
                    "<b>BURN</b>\n" +
                    "Takes damage over time.\n" +
                    "Duration: 2 turns";
                break;

            case "slow":
                tooltipText.text =
                    "<b>SLOW</b>\n" +
                    "Movement range is reduced.";
                break;

            case "poison":
                tooltipText.text =
                    "<b>POISON</b>\n" +
                    "Takes damage over time.";
                break;

            case "water":
                tooltipText.text =
                    "<b>ON WATER</b>\n" +
                    "This unit is currently standing on water.";
                break;

            default:
                tooltipText.text = "";
                break;
        }

        PrepareTooltip();
    }

    // =========================================================
    // DAMAGE TYPE TOOLTIP
    // =========================================================

    public void ShowDamageTypeTooltip(AbilitySO.DamageType damageType)
    {
        if (tooltipText == null)
            return;

        ShowTooltipObject();

        switch (damageType)
        {
            case AbilitySO.DamageType.Physical:
                tooltipText.text =
                    "Physical" 
                    ;
                break;

            case AbilitySO.DamageType.Magical:
                tooltipText.text =
                     "Magical"
                    ;
                break;

            case AbilitySO.DamageType.Special:
                tooltipText.text =
                     "Special"
                    ;
                break;

            default:
                tooltipText.text =
                    "<b>DAMAGE</b>\n" +
                    "Unknown damage type.";
                break;
        }

        PrepareTooltip();

        if (debugMode)
        {
            Debug.Log(
                $"[Tooltip] Showing damage type: {damageType}",
                this
            );
        }
    }

    // =========================================================
    // ARTIFACT TOOLTIP
    // =========================================================

    public void ShowArtifactTooltip(string artifactName)
    {
        if (tooltipText == null)
            return;

        ShowTooltipObject();

        tooltipText.text = $"<b>{artifactName}</b>";

        PrepareTooltip();
    }

    // =========================================================
    // SHOW TOOLTIP OBJECT AND BACKGROUNDS
    // =========================================================

    private void ShowTooltipObject()
    {
        if (tooltipObject != null)
            tooltipObject.SetActive(true);

        if (tooltipBackground != null)
            tooltipBackground.gameObject.SetActive(true);

        if (tooltipBackground2 != null)
            tooltipBackground2.gameObject.SetActive(true);

        isShowing = true;
    }

    // =========================================================
    // PREPARE TOOLTIP
    // =========================================================

    private void PrepareTooltip()
    {
        if (tooltipText == null)
            return;

        tooltipText.ForceMeshUpdate();

        Canvas.ForceUpdateCanvases();

        UpdateTooltipSize();

        Canvas.ForceUpdateCanvases();

        FollowMouse();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipRect != null)
            tooltipRect.localScale = Vector3.zero;
    }

    // =========================================================
    // HIDE TOOLTIP
    // =========================================================

    public void HideTooltip()
    {
        if (!isShowing)
            return;

        isShowing = false;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipObject != null)
            tooltipObject.SetActive(false);

        if (debugMode)
        {
            Debug.Log(
                "[Tooltip] Hidden.\n" +
                $"Previous Text: {tooltipText.text}\n" +
                $"Frame: {Time.frameCount}",
                this
            );
        }
    }

    private void HideTooltipImmediate()
    {
        isShowing = false;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipRect != null)
            tooltipRect.localScale = Vector3.zero;

        if (tooltipObject != null)
            tooltipObject.SetActive(false);
    }

    // =========================================================
    // UPDATE BACKGROUND SIZE
    // =========================================================

    private void UpdateTooltipSize()
    {
        if (tooltipText == null)
            return;

        tooltipText.ForceMeshUpdate();

        Vector2 preferredSize = tooltipText.GetPreferredValues(
            tooltipText.text,
            backgroundWidth,
            1000f
        );

        float width = backgroundWidth;

        float baseHeight = preferredSize.y + backgroundPaddingY;

        float textFactor = tooltipText.text.Length / 50f;

        float exponentialMultiplier = Mathf.Pow(
            Mathf.Max(0.01f, backgroundSizeMultiplier),
            textFactor * textLengthFactor
        );

        float height = baseHeight * exponentialMultiplier;

        Vector2 newSize = new Vector2(width, height);

        if (tooltipBackground != null)
            tooltipBackground.sizeDelta = newSize;

        if (tooltipBackground2 != null)
            tooltipBackground2.sizeDelta = newSize;

        if (debugMode)
        {
            Debug.Log(
                "[Tooltip Size Debug]\n" +
                "--------------------------------\n" +
                $"Text: {tooltipText.text}\n" +
                $"Character Count: {tooltipText.text.Length}\n" +
                $"Preferred Width: {preferredSize.x:F2}\n" +
                $"Preferred Height: {preferredSize.y:F2}\n" +
                $"Inspector Background Width: {backgroundWidth:F2}\n" +
                $"Base Height: {baseHeight:F2}\n" +
                $"Text Factor: {textFactor:F2}\n" +
                $"Background Multiplier: {backgroundSizeMultiplier:F2}\n" +
                $"Text Length Factor: {textLengthFactor:F2}\n" +
                $"Exponential Multiplier: {exponentialMultiplier:F3}\n" +
                $"FINAL WIDTH: {width:F2}\n" +
                $"FINAL HEIGHT: {height:F2}\n" +
                $"Background 1 Assigned: {tooltipBackground != null}\n" +
                $"Background 2 Assigned: {tooltipBackground2 != null}\n" +
                "--------------------------------",
                this
            );
        }
    }

    // =========================================================
    // FOLLOW MOUSE
    // =========================================================

    private void FollowMouse()
    {
        if (tooltipRect == null)
            return;

        Vector2 mousePosition =
            Mouse.current != null
                ? Mouse.current.position.ReadValue()
                : Vector2.zero;

        if (canvas == null)
        {
            tooltipRect.position = mousePosition + mouseOffset;
            return;
        }

        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            tooltipRect.position = mousePosition + mouseOffset;
            return;
        }

        Camera canvasCamera = canvas.worldCamera;

        if (canvasCamera == null)
            canvasCamera = Camera.main;

        RectTransform canvasRect =
            canvas.transform as RectTransform;

        if (canvasRect == null)
            return;

        Vector2 localPoint;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            mousePosition,
            canvasCamera,
            out localPoint))
        {
            tooltipRect.localPosition = localPoint + mouseOffset;
        }
    }
}
