
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class tooltipManager : MonoBehaviour
{
    [Header("Tooltip 1 References")]
    [SerializeField] private TMP_Text tooltipText;
    [SerializeField] private GameObject tooltipObject;
    [SerializeField] private RectTransform tooltipBackground;
    [SerializeField] private RectTransform tooltipBackground2;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Tooltip 1 Background Settings")]
    [SerializeField] private float backgroundPaddingY = 20f;
    [SerializeField] private float backgroundWidth = 320f;
    [SerializeField] private float backgroundSizeMultiplier = 1.05f;
    [SerializeField] private float textLengthFactor = 1f;
    [SerializeField] private float extraOffsetPerLine = 10f;
    [SerializeField] private float maxExtraOffset = 200f;
    [SerializeField] private int referenceLineCount = 2;

    [Header("Tooltip 1 Position")]
    [SerializeField] private Vector2 mouseOffset = new Vector2(15f, -50f);

    [Header("Tooltip 2 References")]
    [SerializeField] private TMP_Text tooltipText2;
    [SerializeField] private GameObject tooltipObject2;
    [SerializeField] private RectTransform tooltipBackground3;
    [SerializeField] private RectTransform tooltipBackground4;
    [SerializeField] private CanvasGroup canvasGroup2;

    [Header("Tooltip 2 Background Settings")]
    [SerializeField] private float backgroundPaddingY2 = 20f;
    [SerializeField] private float backgroundWidth2 = 320f;
    [SerializeField] private float backgroundSizeMultiplier2 = 1.05f;
    [SerializeField] private float textLengthFactor2 = 1f;
    [SerializeField] private float extraOffsetPerLine2 = 10f;
    [SerializeField] private float maxExtraOffset2 = 200f;
    [SerializeField] private int referenceLineCount2 = 2;

    [Header("Tooltip 2 Position")]
    [SerializeField] private Vector2 mouseOffset2 = new Vector2(15f, -220f);

    [Header("Animation")]
    [SerializeField] private float fadeSpeed = 10f;
    [SerializeField] private float popInScale = 1f;

    [Header("Debug")]
    [SerializeField] private bool debugMode;

    private RectTransform tooltipRect;
    private RectTransform tooltipRect2;
    private Canvas canvas;

    private bool isShowing;
    private bool isShowing2;

    // Prevents Tooltip 1 from following the mouse while
    // the pointer moves from PERKS into Tooltip 1.
    private bool freezeTooltip1Movement;

    // True only while Tooltip 1 displays the passive-name list.
    // The passive list does not need the extra dynamic Y offset.
    private bool isShowingPassiveList;

    private float currentDynamicYOffset;
    private float currentDynamicYOffset2;

    private List<PassiveSO> displayedPassives = new List<PassiveSO>();

    // Shown by ShowBehavioursTooltip: an ability's behaviour names.
    private List<AbilityBehaviour> displayedBehaviours = new List<AbilityBehaviour>();

    private int lastPassiveLinkIndex = -1;

    private void Awake()
    {
        if (tooltipObject != null)
        {
            tooltipRect = tooltipObject.GetComponent<RectTransform>();

            if (canvasGroup == null)
                canvasGroup = tooltipObject.GetComponent<CanvasGroup>();

            if (canvasGroup == null)
                canvasGroup = tooltipObject.AddComponent<CanvasGroup>();
        }

        if (tooltipObject2 != null)
        {
            tooltipRect2 = tooltipObject2.GetComponent<RectTransform>();

            if (canvasGroup2 == null)
                canvasGroup2 = tooltipObject2.GetComponent<CanvasGroup>();

            if (canvasGroup2 == null)
                canvasGroup2 = tooltipObject2.AddComponent<CanvasGroup>();
        }

        canvas = GetComponentInParent<Canvas>();

        if (canvas == null)
            canvas = FindFirstObjectByType<Canvas>();

        HideTooltipImmediate();
        HideSecondTooltipImmediate();
    }

    private void Update()
    {
        if (isShowing)
        {
            if (!freezeTooltip1Movement)
                FollowMouse();

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.MoveTowards(
                    canvasGroup.alpha,
                    1f,
                    fadeSpeed * Time.unscaledDeltaTime);
            }

            if (tooltipRect != null)
            {
                tooltipRect.localScale = Vector3.Lerp(
                    tooltipRect.localScale,
                    Vector3.one * popInScale,
                    fadeSpeed * Time.unscaledDeltaTime);
            }

            CheckPassiveLinks();
        }

        // Tooltip 2 always follows the mouse independently.
        if (isShowing2)
        {
            FollowMouse2();

            if (canvasGroup2 != null)
            {
                canvasGroup2.alpha = Mathf.MoveTowards(
                    canvasGroup2.alpha,
                    1f,
                    fadeSpeed * Time.unscaledDeltaTime);
            }

            if (tooltipRect2 != null)
            {
                tooltipRect2.localScale = Vector3.Lerp(
                    tooltipRect2.localScale,
                    Vector3.one * popInScale,
                    fadeSpeed * Time.unscaledDeltaTime);
            }
        }
    }

    // ---------------------------------------------------------
    // TOOLTIP 1 MOVEMENT CONTROL
    // ---------------------------------------------------------

    public void SetTooltip1MovementFrozen(bool frozen)
    {
        freezeTooltip1Movement = frozen;

        if (debugMode)
            Debug.Log("[Tooltip 1] Movement frozen: " + frozen, this);
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: PASSIVE LIST LINK DETECTION
    // ---------------------------------------------------------

    private void CheckPassiveLinks()
    {
        if (!isShowing ||
            tooltipText == null ||
            displayedPassives == null ||
            Mouse.current == null)
            return;

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(
            tooltipText,
            Mouse.current.position.ReadValue(),
            GetEventCamera());

        if (linkIndex < 0 ||
            linkIndex >= tooltipText.textInfo.linkCount)
        {
            lastPassiveLinkIndex = -1;
            HideSecondTooltip();
            return;
        }

        string linkId =
            tooltipText.textInfo.linkInfo[linkIndex].GetLinkID();

        // A behaviour name: show what it does and its numbers.
        if (linkId.StartsWith("behaviour"))
        {
            if (linkIndex == lastPassiveLinkIndex)
                return;

            lastPassiveLinkIndex = linkIndex;

            if (int.TryParse(
                    linkId.Substring("behaviour".Length),
                    out int behaviourIndex) &&
                behaviourIndex >= 0 &&
                behaviourIndex < displayedBehaviours.Count &&
                displayedBehaviours[behaviourIndex] != null)
            {
                ShowSecondTooltip(
                    displayedBehaviours[behaviourIndex].BuildTooltip());
            }
            else
            {
                HideSecondTooltip();
            }

            return;
        }

        if (!linkId.StartsWith("passive"))
        {
            lastPassiveLinkIndex = -1;
            HideSecondTooltip();
            return;
        }

        if (linkIndex == lastPassiveLinkIndex)
            return;

        lastPassiveLinkIndex = linkIndex;

        if (!int.TryParse(
            linkId.Substring("passive".Length),
            out int index))
        {
            HideSecondTooltip();
            return;
        }

        if (index < 0 || index >= displayedPassives.Count)
        {
            HideSecondTooltip();
            return;
        }

        PassiveSO passive = displayedPassives[index];

        if (passive == null)
        {
            HideSecondTooltip();
            return;
        }

        ShowSecondTooltip(BuildPassiveDescription(passive));
    }

    private string BuildPassiveDescription(PassiveSO passive)
    {
        StringBuilder builder = new StringBuilder();

        builder.AppendLine($"<b>{passive.GetPassiveName()}</b>");

        string description = passive.GetDescription();

        if (!string.IsNullOrEmpty(description))
        {
            builder.AppendLine();
            builder.AppendLine(description);
        }

        string details = passive.GetTooltipDetails();

        if (!string.IsNullOrEmpty(details))
        {
            builder.AppendLine();
            builder.AppendLine(details);
        }

        return builder.ToString();
    }

    // ---------------------------------------------------------
    // POINTER DETECTION
    // ---------------------------------------------------------

    // ---------------------------------------------------------
    // POINTER DETECTION - PERK LIST ONLY
    // ---------------------------------------------------------

    public bool IsPointerOverPerkListTooltip()
    {
        // Never freeze for status, damage, artifact, or other tooltips.
        if (!isShowing ||
            !isShowingPassiveList ||
            tooltipObject == null ||
            !tooltipObject.activeInHierarchy ||
            Mouse.current == null)
        {
            return false;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Camera eventCamera = GetEventCamera();

        // Check the first visible background.
        bool overBackground1 =
            IsPointerInsideBackground(tooltipBackground, mousePosition, eventCamera);

        // Check the second visible background too, if assigned.
        bool overBackground2 =
            IsPointerInsideBackground(tooltipBackground2, mousePosition, eventCamera);

        return overBackground1 || overBackground2;
    }

    private bool IsPointerInsideBackground(
        RectTransform background,
        Vector2 mousePosition,
        Camera eventCamera)
    {
        if (background == null ||
            !background.gameObject.activeInHierarchy)
        {
            return false;
        }

        return RectTransformUtility.RectangleContainsScreenPoint(
            background,
            mousePosition,
            eventCamera);
    }
    private Camera GetEventCamera()
    {
        if (canvas == null)
            return null;

        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        return canvas.worldCamera != null
            ? canvas.worldCamera
            : Camera.main;
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: STATUS
    // ---------------------------------------------------------

    public void ShowStatusTooltip(
        string statusId,
        float stunChance = 0f,
        int stunDuration = 1,
        float critDamageBonus = 0f)
    {
        if (tooltipText == null ||
            string.IsNullOrEmpty(statusId))
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();
        ShowTooltipObject();

        switch (statusId.ToLowerInvariant())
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
                    "<b>BURN</b>\nTakes damage over time.\nDuration: 2 turns";
                break;

            case "slow":
                tooltipText.text =
                    "<b>SLOW</b>\nMovement range is reduced.";
                break;

            case "poison":
                tooltipText.text =
                    "<b>POISON</b>\nTakes damage over time.";
                break;

            case "water":
                tooltipText.text =
                    "<b>ON WATER</b>\nThis unit is currently standing on water.";
                break;

            default:
                tooltipText.text = "";
                break;
        }

        PrepareTooltip();
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: DAY / NIGHT
    // ---------------------------------------------------------

    public void ShowDayNightTooltip(AttackUnit unit)
    {
        if (tooltipText == null || unit == null)
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();
        ShowTooltipObject();

        AttackUnit.DayNightType type = unit.GetDayNightType();

        int damageBonus = unit.GetCurrentDayNightDamageBonus();
        int moveBonus = unit.GetCurrentDayNightMoveRangeBonus();

        StringBuilder builder = new StringBuilder();

        builder.AppendLine("<b>Day/Night Bonus</b>");

        if (type == AttackUnit.DayNightType.DayType ||
            type == AttackUnit.DayNightType.NightType)
        {
            builder.AppendLine();
            builder.AppendLine(
                $"Damage Bonus: {(damageBonus >= 0 ? "+" : "")}{damageBonus}");
            builder.AppendLine(
                $"Movement Bonus: {(moveBonus >= 0 ? "+" : "")}{moveBonus}");
        }

        tooltipText.text = builder.ToString();
        PrepareTooltip();
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: DAMAGE TYPE
    // ---------------------------------------------------------

    public void ShowDamageTypeTooltip(
        AbilitySO.DamageType damageType)
    {
        if (tooltipText == null)
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();
        ShowTooltipObject();

        switch (damageType)
        {
            case AbilitySO.DamageType.Physical:
                tooltipText.text = "Physical";
                break;

            case AbilitySO.DamageType.Magical:
                tooltipText.text = "Magical";
                break;

            case AbilitySO.DamageType.Special:
                tooltipText.text = "Special";
                break;

            default:
                tooltipText.text =
                    "<b>DAMAGE</b>\nUnknown damage type.";
                break;
        }

        PrepareTooltip();

        if (debugMode)
            Debug.Log(
                $"[Tooltip 1] Damage type: {damageType}",
                this);
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: PASSIVE NAMES ONLY
    // ---------------------------------------------------------

    public void ShowPassivesTooltip(List<PassiveSO> passives)
    {
        if (tooltipText == null)
            return;

        // Identify this as the passive-list tooltip.
        isShowingPassiveList = true;

        ShowTooltipObject();
        HideSecondTooltip();

        displayedPassives = passives != null
            ? new List<PassiveSO>(passives)
            : new List<PassiveSO>();

        displayedBehaviours.Clear();

        lastPassiveLinkIndex = -1;

        StringBuilder builder = new StringBuilder();

        bool hasPassives = false;

        for (int i = 0; i < displayedPassives.Count; i++)
        {
            PassiveSO passive = displayedPassives[i];

            if (passive == null)
                continue;

            hasPassives = true;

            // No heading, colour tags or underline.
            // The link ID is internal and has no visible formatting.
            builder.AppendLine(
                $"<link=\"passive{i}\">{passive.GetPassiveName()}</link>");
        }

        if (!hasPassives)
            builder.Append("No perks equipped.");

        tooltipText.text = builder.ToString();

        PrepareTooltip();
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: BEHAVIOUR NAMES
    //
    // Works like the passive list: hovering a name shows what it
    // does and its numbers in Tooltip 2.
    // ---------------------------------------------------------

    public void ShowBehavioursTooltip(List<AbilityBehaviour> behaviours)
    {
        if (tooltipText == null)
            return;

        // Same freeze-and-hover handling as the passive list.
        isShowingPassiveList = true;

        ShowTooltipObject();
        HideSecondTooltip();

        displayedPassives.Clear();

        displayedBehaviours = behaviours != null
            ? new List<AbilityBehaviour>(behaviours)
            : new List<AbilityBehaviour>();

        lastPassiveLinkIndex = -1;

        StringBuilder builder = new StringBuilder();

        for (int i = 0; i < displayedBehaviours.Count; i++)
        {
            AbilityBehaviour behaviour = displayedBehaviours[i];

            if (behaviour == null)
                continue;

            builder.AppendLine(
                $"<link=\"behaviour{i}\">{behaviour.name}</link>");
        }

        if (builder.Length == 0)
            builder.Append("No behaviours.");

        tooltipText.text = builder.ToString();

        PrepareTooltip();
    }

    // Kept for compatibility with other scripts.
    public void ShowSinglePassiveTooltip(PassiveSO passive)
    {
        if (passive == null)
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();

        ShowTooltipObject();

        tooltipText.text = BuildPassiveDescription(passive);

        PrepareTooltip();
    }

    // ---------------------------------------------------------
    // TOOLTIP 1: ARTIFACT
    // ---------------------------------------------------------

    public void ShowArtifactTooltip(string artifactName)
    {
        if (tooltipText == null)
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();
        ShowTooltipObject();

        tooltipText.text = $"<b>{artifactName}</b>";

        PrepareTooltip();
    }

    // Name, numbers and run stats of an upgrade, such as tiles
    // jumped or HP healed (see UpgradeSO.BuildTooltip). Used by the
    // collected upgrade icons in the top-left corner.
    public void ShowUpgradeTooltip(
        UpgradeSO upgrade,
        bool includeDescription = false)
    {
        if (tooltipText == null || upgrade == null)
            return;

        displayedPassives.Clear();
        isShowingPassiveList = false;
        SetTooltip1MovementFrozen(false);
        HideSecondTooltip();
        ShowTooltipObject();

        tooltipText.text = upgrade.BuildTooltip(includeDescription);

        PrepareTooltip();
    }

    // ---------------------------------------------------------
    // TOOLTIP 2: GENERAL
    // ---------------------------------------------------------

    public void ShowSecondTooltip(string text)
    {
        if (tooltipText2 == null)
            return;

        ShowSecondTooltipObject();

        tooltipText2.text = text ?? "";

        PrepareSecondTooltip();

        if (debugMode)
            Debug.Log("[Tooltip 2] Showing: " + text, this);
    }

    public void ShowSecondStatusTooltip(
        string statusId,
        float stunChance = 0f,
        int stunDuration = 1,
        float critDamageBonus = 0f)
    {
        if (string.IsNullOrEmpty(statusId))
            return;

        string text;

        switch (statusId.ToLowerInvariant())
        {
            case "stun":
                text =
                    "<b>STUN</b>\nCannot move or attack.\n" +
                    $"Chance: {stunChance:0}%\n" +
                    $"Duration: {stunDuration} turn" +
                    (stunDuration == 1 ? "" : "s");
                break;

            case "crit":
                text = $"Bonus Damage: +{critDamageBonus:0.#}%";
                break;

            case "burn":
                text =
                    "<b>BURN</b>\nTakes damage over time.\nDuration: 2 turns";
                break;

            case "slow":
                text =
                    "<b>SLOW</b>\nMovement range is reduced.";
                break;

            case "poison":
                text =
                    "<b>POISON</b>\nTakes damage over time.";
                break;

            case "water":
                text =
                    "<b>ON WATER</b>\nThis unit is currently standing on water.";
                break;

            default:
                text = "";
                break;
        }

        ShowSecondTooltip(text);
    }

    public void ShowSecondDamageTypeTooltip(
        AbilitySO.DamageType damageType)
    {
        string text;

        switch (damageType)
        {
            case AbilitySO.DamageType.Physical:
                text = "Physical";
                break;

            case AbilitySO.DamageType.Magical:
                text = "Magical";
                break;

            case AbilitySO.DamageType.Special:
                text = "Special";
                break;

            default:
                text = "<b>DAMAGE</b>\nUnknown damage type.";
                break;
        }

        ShowSecondTooltip(text);
    }

    public void ShowSecondArtifactTooltip(string artifactName)
    {
        ShowSecondTooltip($"<b>{artifactName}</b>");
    }

    // ---------------------------------------------------------
    // SHOW OBJECTS
    // ---------------------------------------------------------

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

    private void ShowSecondTooltipObject()
    {
        if (tooltipObject2 != null)
            tooltipObject2.SetActive(true);

        if (tooltipBackground3 != null)
            tooltipBackground3.gameObject.SetActive(true);

        if (tooltipBackground4 != null)
            tooltipBackground4.gameObject.SetActive(true);

        isShowing2 = true;
    }

    // ---------------------------------------------------------
    // PREPARE / SIZE TOOLTIP 1
    // ---------------------------------------------------------

    private void PrepareTooltip()
    {
        if (tooltipText == null)
            return;

        tooltipText.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();

        UpdateTooltipSize();
        UpdateDynamicVerticalOffset();

        Canvas.ForceUpdateCanvases();

        if (!freezeTooltip1Movement)
            FollowMouse();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipRect != null)
            tooltipRect.localScale = Vector3.zero;
    }

    private void UpdateDynamicVerticalOffset()
    {
        if (tooltipText == null)
            return;

        tooltipText.ForceMeshUpdate();

        int extraLines = Mathf.Max(
            0,
            tooltipText.textInfo.lineCount - referenceLineCount);

        currentDynamicYOffset = Mathf.Min(
            extraLines * extraOffsetPerLine,
            maxExtraOffset);
    }

    private void UpdateTooltipSize()
    {
        if (tooltipText == null)
            return;

        tooltipText.ForceMeshUpdate();

        Vector2 preferredSize = tooltipText.GetPreferredValues(
            tooltipText.text,
            backgroundWidth,
            1000f);

        float textFactor = tooltipText.text.Length / 50f;

        float multiplier = Mathf.Pow(
            Mathf.Max(0.01f, backgroundSizeMultiplier),
            textFactor * textLengthFactor);

        Vector2 newSize = new Vector2(
            backgroundWidth,
            (preferredSize.y + backgroundPaddingY) * multiplier);

        if (tooltipBackground != null)
            tooltipBackground.sizeDelta = newSize;

        if (tooltipBackground2 != null)
            tooltipBackground2.sizeDelta = newSize;
    }

    // ---------------------------------------------------------
    // PREPARE / SIZE TOOLTIP 2
    // ---------------------------------------------------------

    private void PrepareSecondTooltip()
    {
        if (tooltipText2 == null)
            return;

        tooltipText2.ForceMeshUpdate();
        Canvas.ForceUpdateCanvases();

        UpdateSecondTooltipSize();
        UpdateSecondDynamicVerticalOffset();

        Canvas.ForceUpdateCanvases();

        FollowMouse2();

        if (canvasGroup2 != null)
            canvasGroup2.alpha = 0f;

        if (tooltipRect2 != null)
            tooltipRect2.localScale = Vector3.zero;
    }

    private void UpdateSecondDynamicVerticalOffset()
    {
        if (tooltipText2 == null)
            return;

        tooltipText2.ForceMeshUpdate();

        int extraLines = Mathf.Max(
            0,
            tooltipText2.textInfo.lineCount - referenceLineCount2);

        currentDynamicYOffset2 = Mathf.Min(
            extraLines * extraOffsetPerLine2,
            maxExtraOffset2);
    }

    private void UpdateSecondTooltipSize()
    {
        if (tooltipText2 == null)
            return;

        tooltipText2.ForceMeshUpdate();

        Vector2 preferredSize = tooltipText2.GetPreferredValues(
            tooltipText2.text,
            backgroundWidth2,
            1000f);

        float textFactor = tooltipText2.text.Length / 50f;

        float multiplier = Mathf.Pow(
            Mathf.Max(0.01f, backgroundSizeMultiplier2),
            textFactor * textLengthFactor2);

        Vector2 newSize = new Vector2(
            backgroundWidth2,
            (preferredSize.y + backgroundPaddingY2) * multiplier);

        if (tooltipBackground3 != null)
            tooltipBackground3.sizeDelta = newSize;

        if (tooltipBackground4 != null)
            tooltipBackground4.sizeDelta = newSize;
    }

    // ---------------------------------------------------------
    // HIDE
    // ---------------------------------------------------------

    public void HideTooltip()
    {
        if (!isShowing)
        {
            isShowingPassiveList = false;
            SetTooltip1MovementFrozen(false);
            return;
        }

        isShowing = false;

        displayedPassives.Clear();
        lastPassiveLinkIndex = -1;
        isShowingPassiveList = false;

        SetTooltip1MovementFrozen(false);

        HideSecondTooltip();

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipObject != null)
            tooltipObject.SetActive(false);

        if (debugMode)
            Debug.Log("[Tooltip 1] Hidden.", this);
    }

    public void HideSecondTooltip()
    {
        if (!isShowing2)
            return;

        isShowing2 = false;

        if (canvasGroup2 != null)
            canvasGroup2.alpha = 0f;

        if (tooltipObject2 != null)
            tooltipObject2.SetActive(false);

        if (debugMode)
            Debug.Log("[Tooltip 2] Hidden.", this);
    }

    public void HideAllTooltips()
    {
        HideTooltip();
        HideSecondTooltip();
        SetTooltip1MovementFrozen(false);
    }

    private void HideTooltipImmediate()
    {
        isShowing = false;
        freezeTooltip1Movement = false;
        isShowingPassiveList = false;

        if (canvasGroup != null)
            canvasGroup.alpha = 0f;

        if (tooltipRect != null)
            tooltipRect.localScale = Vector3.zero;

        if (tooltipObject != null)
            tooltipObject.SetActive(false);
    }

    private void HideSecondTooltipImmediate()
    {
        isShowing2 = false;

        if (canvasGroup2 != null)
            canvasGroup2.alpha = 0f;

        if (tooltipRect2 != null)
            tooltipRect2.localScale = Vector3.zero;

        if (tooltipObject2 != null)
            tooltipObject2.SetActive(false);
    }

    // ---------------------------------------------------------
    // MOUSE FOLLOW
    // ---------------------------------------------------------

    private void FollowMouse()
    {
        // Passive-list Tooltip 1 ignores the dynamic Y offset.
        // Other Tooltip 1 types retain their original behaviour.
        float yOffset = isShowingPassiveList
            ? 0f
            : currentDynamicYOffset;

        FollowMouseInternal(
            tooltipRect,
            mouseOffset,
            yOffset);
    }

    private void FollowMouse2()
    {
        FollowMouseInternal(
            tooltipRect2,
            mouseOffset2,
            currentDynamicYOffset2);
    }

    private void FollowMouseInternal(
        RectTransform targetRect,
        Vector2 offset,
        float dynamicYOffset)
    {
        if (targetRect == null)
            return;

        Vector2 mousePosition = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : Vector2.zero;

        Vector2 adjustedOffset = new Vector2(
            offset.x,
            -Mathf.Abs(offset.y) - dynamicYOffset);

        if (canvas == null ||
            canvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            targetRect.position = mousePosition + adjustedOffset;
            return;
        }

        RectTransform canvasRect =
            canvas.transform as RectTransform;

        if (canvasRect == null)
            return;

        Camera cameraToUse = GetEventCamera();

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            mousePosition,
            cameraToUse,
            out Vector2 localPoint))
        {
            targetRect.localPosition =
                localPoint + adjustedOffset;
        }
    }
}
