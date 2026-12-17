
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UpgradeChoiceUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UpdateManager updateManager;

    [Header("UI")]
    [SerializeField] private GameObject upgradeCanvas;
    [SerializeField] private Transform cardContainer;
    [SerializeField] private UpgradeCardUI upgradeCardPrefab;

    [Header("Reroll")]
    [SerializeField] private Button rerollButton;
    [SerializeField] private TMP_Text rerollButtonText;
    [SerializeField] private GameObject rerollBackground;
    [SerializeField] private int rerollsPerSelection = 1;

    [Header("Dynamic Description Position")]
    [SerializeField] private float descriptionExtraSpacing = 5f;
    [SerializeField] private bool enableNameDebugLogs = true;

    [Header("Rarity Colors")]
    [SerializeField] private Color normalColor = new Color(0.85f, 0.85f, 0.85f);
    [SerializeField] private Color epicColor = new Color(0.65f, 0.25f, 1f);
    [SerializeField] private Color artifactColor = new Color(1f, 0.72f, 0.1f);

    [Header("Card Spacing")]
    [SerializeField] private float additionalCardSpacing = 80f;

    [Header("Card Throw Animation")]
    [SerializeField] private float throwDuration = 0.65f;
    [SerializeField] private float throwStagger = 0.18f;
    [SerializeField] private float throwOvershoot = 1.12f;
    [SerializeField] private float landingBounce = 0.08f;
    [SerializeField] private float throwRotation = 35f;

    [Header("Throw Direction")]
    [SerializeField] private Vector2 throwDirection = new Vector2(0f, -1f);

    [Header("Offscreen Spawn")]
    [SerializeField] private float offscreenPadding = 250f;

    [Header("Landing Rotation")]
    [SerializeField] private float leftCardLandingRotation = -4f;
    [SerializeField] private float middleCardLandingRotation = 2f;
    [SerializeField] private float rightCardLandingRotation = -3f;

    [Header("Hover Animation")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float hoverSpeed = 12f;

    [Header("Hover Brightness")]
    [Range(0f, 1f)]
    [SerializeField] private float normalBrightness = 0.55f;

    [Range(0f, 1f)]
    [SerializeField] private float hoverBrightness = 1f;

    [SerializeField] private float brightnessSpeed = 12f;

    [Header("Intro Timing")]
    [SerializeField] private bool waitForTransition = true;
    [SerializeField, Min(0f)] private float maxTransitionWait = 3f;

    private const int CHOICE_COUNT = 3;
    private const int BASE_SORTING_ORDER = 100;

    private UpgradeCardUI[] cardInstances = new UpgradeCardUI[CHOICE_COUNT];

    private Transform[] upgradeCardParents = new Transform[CHOICE_COUNT];
    private Button[] upgradeButtons = new Button[CHOICE_COUNT];
    private TMP_Text[] upgradeTexts = new TMP_Text[CHOICE_COUNT];
    private Image[] upgradeIcons = new Image[CHOICE_COUNT];
    private TMP_Text[] upgradeDescriptions = new TMP_Text[CHOICE_COUNT];
    private TMP_Text[] upgradeRarities = new TMP_Text[CHOICE_COUNT];
    private Image[] backgrounds = new Image[CHOICE_COUNT];

    private Canvas[] cardCanvases = new Canvas[CHOICE_COUNT];

    private UpgradeSO[] currentChoices = new UpgradeSO[CHOICE_COUNT];

    private Vector3[] originalScales = new Vector3[CHOICE_COUNT];
    private Quaternion[] originalRotations = new Quaternion[CHOICE_COUNT];
    private Vector3[] originalPositions = new Vector3[CHOICE_COUNT];

    private Quaternion[] landingRotations = new Quaternion[CHOICE_COUNT];

    private Vector2[] originalDescriptionPositions = new Vector2[CHOICE_COUNT];

    private Color[] originalBackgroundColors = new Color[CHOICE_COUNT];
    private Color[] originalIconColors = new Color[CHOICE_COUNT];

    private bool[] isHovering = new bool[CHOICE_COUNT];

    private Action onUpgradeSelected;

    private Coroutine animationCoroutine;
    private Coroutine descriptionCoroutine;
    private Coroutine[] cardThrowCoroutines = new Coroutine[CHOICE_COUNT];

    private bool selectionInProgress;
    private bool entranceAnimationFinished;

    private int remainingRerolls;
    private int currentlyHoveredCard = -1;

    private readonly List<UpgradeSO> excludedUpgrades = new List<UpgradeSO>();

    private UpgradeSO.Rarity currentRarity;
    private bool currentRingsOnly;

    // =====================================================
    // UNITY
    // =====================================================

    private void Awake()
    {
        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        if (upgradeCanvas != null)
            upgradeCanvas.SetActive(false);

        if (!ValidatePrefabReferences())
            return;

        CreateUpgradeCards();

        if (!ValidateCreatedCards())
            return;

        InitializeCards();

        if (rerollButton != null)
        {
            rerollButton.onClick.RemoveAllListeners();
            rerollButton.onClick.AddListener(RerollChoices);
            rerollButton.interactable = false;
        }
    }

    private void Update()
    {
        if (!selectionInProgress || !entranceAnimationFinished)
            return;

        // Frame-rate-independent interpolation.
        float scaleBlend =
            1f - Mathf.Exp(-hoverSpeed * Time.unscaledDeltaTime);

        float brightnessBlend =
            1f - Mathf.Exp(-brightnessSpeed * Time.unscaledDeltaTime);

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (upgradeCardParents[i] == null ||
                currentChoices[i] == null)
                continue;

            float targetScale = isHovering[i] ? hoverScale : 1f;

            Vector3 desiredScale =
                originalScales[i] * targetScale;

            upgradeCardParents[i].localScale = Vector3.Lerp(
                upgradeCardParents[i].localScale,
                desiredScale,
                scaleBlend
            );

            float brightness = isHovering[i]
                ? hoverBrightness
                : normalBrightness;

            UpdateCardBrightness(i, brightnessBlend, brightness);
        }
    }

    // =====================================================
    // BRIGHTNESS
    // =====================================================

    private void UpdateCardBrightness(
        int index,
        float blend,
        float targetBrightness)
    {
        if (backgrounds[index] != null)
        {
            Color targetColor =
                originalBackgroundColors[index] * targetBrightness;

            targetColor.a = originalBackgroundColors[index].a;

            backgrounds[index].color = Color.Lerp(
                backgrounds[index].color,
                targetColor,
                blend
            );
        }

        if (upgradeIcons[index] != null)
        {
            Color targetColor =
                originalIconColors[index] * targetBrightness;

            targetColor.a = originalIconColors[index].a;

            upgradeIcons[index].color = Color.Lerp(
                upgradeIcons[index].color,
                targetColor,
                blend
            );
        }
    }

    private void SetCardBrightnessInstant(int index, float brightness)
    {
        if (backgrounds[index] != null)
        {
            Color color = originalBackgroundColors[index] * brightness;
            color.a = originalBackgroundColors[index].a;
            backgrounds[index].color = color;
        }

        if (upgradeIcons[index] != null)
        {
            Color color = originalIconColors[index] * brightness;
            color.a = originalIconColors[index].a;
            upgradeIcons[index].color = color;
        }
    }

    // =====================================================
    // PREFAB VALIDATION
    // =====================================================

    private bool ValidatePrefabReferences()
    {
        bool valid = true;

        if (upgradeCanvas == null)
        {
            Debug.LogError("[UpgradeChoiceUI] Upgrade Canvas is missing!");
            valid = false;
        }

        if (cardContainer == null)
        {
            Debug.LogError("[UpgradeChoiceUI] Card Container is missing!");
            valid = false;
        }

        if (upgradeCardPrefab == null)
        {
            Debug.LogError("[UpgradeChoiceUI] Upgrade Card Prefab is missing!");
            valid = false;
        }

        if (upgradeCardPrefab != null &&
            !upgradeCardPrefab.Validate())
        {
            valid = false;
        }

        return valid;
    }

    // =====================================================
    // CREATE CARDS
    // =====================================================

    private void CreateUpgradeCards()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            UpgradeCardUI card = Instantiate(
                upgradeCardPrefab,
                cardContainer,
                false
            );

            if (card == null)
            {
                Debug.LogError(
                    $"[UpgradeChoiceUI] Failed to instantiate card {i + 1}."
                );
                continue;
            }

            cardInstances[i] = card;
            card.gameObject.SetActive(false);

            upgradeCardParents[i] = card.transform;
            upgradeButtons[i] = card.CardButton;
            upgradeTexts[i] = card.NameText;
            upgradeIcons[i] = card.IconImage;
            upgradeDescriptions[i] = card.DescriptionText;
            upgradeRarities[i] = card.RarityText;
            backgrounds[i] = card.BackgroundImage;
        }

        Debug.Log("[UpgradeChoiceUI] Created 3 upgrade card instances.");
    }

    // =====================================================
    // VALIDATE CREATED CARDS
    // =====================================================

    private bool ValidateCreatedCards()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (cardInstances[i] == null ||
                upgradeCardParents[i] == null ||
                upgradeButtons[i] == null ||
                upgradeTexts[i] == null ||
                upgradeIcons[i] == null ||
                upgradeDescriptions[i] == null ||
                upgradeRarities[i] == null)
            {
                Debug.LogError(
                    $"[UpgradeChoiceUI] Invalid prefab references on card {i + 1}."
                );

                return false;
            }
        }

        return true;
    }

    // =====================================================
    // CARD CANVAS SORTING
    // =====================================================

    private void SetupCardCanvases()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (upgradeCardParents[i] == null)
                continue;

            Canvas parentCanvas = upgradeCardParents[i].parent != null
                ? upgradeCardParents[i].parent.GetComponentInParent<Canvas>()
                : null;

            Canvas cardCanvas =
                upgradeCardParents[i].GetComponent<Canvas>();

            if (cardCanvas == null)
            {
                cardCanvas =
                    upgradeCardParents[i].gameObject.AddComponent<Canvas>();
            }

            cardCanvas.overrideSorting = true;

            if (parentCanvas != null)
            {
                cardCanvas.sortingLayerID = parentCanvas.sortingLayerID;
                cardCanvas.worldCamera = parentCanvas.worldCamera;
            }

            cardCanvas.sortingOrder = BASE_SORTING_ORDER + i;

            GraphicRaycaster raycaster =
                upgradeCardParents[i].GetComponent<GraphicRaycaster>();

            if (raycaster == null)
            {
                upgradeCardParents[i].gameObject
                    .AddComponent<GraphicRaycaster>();
            }

            cardCanvases[i] = cardCanvas;
        }
    }

    private void RestoreCardSorting()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (cardCanvases[i] != null)
                cardCanvases[i].sortingOrder = BASE_SORTING_ORDER + i;
        }
    }

    // =====================================================
    // INITIALIZE CARDS
    // =====================================================

    private void InitializeCards()
    {
        SetupCardCanvases();

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            int index = i;

            RectTransform cardRect =
                upgradeCardParents[i] as RectTransform;

            if (cardRect == null)
            {
                Debug.LogError(
                    $"[UpgradeChoiceUI] Card {i + 1} needs a RectTransform."
                );
                continue;
            }

            originalScales[i] = cardRect.localScale;
            originalRotations[i] = cardRect.localRotation;

            Vector3 spacingOffset = new Vector3(
                (i - 1) * additionalCardSpacing,
                0f,
                0f
            );

            originalPositions[i] =
                cardRect.localPosition + spacingOffset;

            cardRect.localPosition = originalPositions[i];

            landingRotations[i] = originalRotations[i];

            originalBackgroundColors[i] = backgrounds[i].color;
            originalIconColors[i] = upgradeIcons[i].color;

            UpgradeCardHoverHandler hover =
                cardRect.GetComponent<UpgradeCardHoverHandler>();

            if (hover == null)
            {
                hover = cardRect.gameObject
                    .AddComponent<UpgradeCardHoverHandler>();
            }

            hover.Initialize(this, index);

            originalDescriptionPositions[i] =
                upgradeDescriptions[i].rectTransform.anchoredPosition;

            upgradeButtons[i].onClick.RemoveAllListeners();

            upgradeButtons[i].onClick.AddListener(
                () => SelectUpgrade(index)
            );
        }
    }

    // =====================================================
    // HOVER
    // =====================================================

    public void OnCardHoverEnter(int index)
    {
        if (!selectionInProgress ||
            !entranceAnimationFinished ||
            index < 0 ||
            index >= CHOICE_COUNT ||
            currentChoices[index] == null)
            return;

        if (currentlyHoveredCard == index)
            return;

        currentlyHoveredCard = index;

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            isHovering[i] = i == index;

            if (upgradeCardParents[i] == null)
                continue;

            if (cardCanvases[i] != null)
            {
                cardCanvases[i].sortingOrder =
                    i == index
                        ? BASE_SORTING_ORDER + CHOICE_COUNT + 1
                        : BASE_SORTING_ORDER + i;
            }
        }
    }

    public void OnCardHoverExit(int index)
    {
        if (index < 0 || index >= CHOICE_COUNT)
            return;

        if (currentlyHoveredCard != index)
            return;

        currentlyHoveredCard = -1;

        isHovering[index] = false;

        RestoreCardSorting();
    }

    private void ResetHoverStates()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
            isHovering[i] = false;

        currentlyHoveredCard = -1;

        RestoreCardSorting();
    }

    // =====================================================
    // STARTING UPGRADE
    // =====================================================

    public void ShowStartingUpgradeChoice(Action onSelected = null)
    {
        ShowStartingArtifactChoice(onSelected);
    }

    public void ShowStartingArtifactChoice(Action onSelected = null)
    {
        ShowArtifactSelection(() =>
        {
            ShowStartingRingChoice(onSelected);
        });
    }

    // =====================================================
    // STARTING RING
    // =====================================================

    public void ShowStartingRingChoice(Action onSelected = null)
    {
        if (!GetUpdateManager())
        {
            onSelected?.Invoke();
            return;
        }

        ShowChoices(
            GetAvailableUpgrades(default, true),
            onSelected,
            default,
            true
        );
    }

    // =====================================================
    // BOSS ARTIFACT REWARD
    // =====================================================

    public void ShowArtifactChoices(Action onSelected = null)
    {
        ShowArtifactSelection(onSelected);
    }

    private void ShowArtifactSelection(Action onSelected)
    {
        if (!GetUpdateManager())
        {
            onSelected?.Invoke();
            return;
        }

        ShowChoices(
            GetAvailableUpgrades(UpgradeSO.Rarity.Artifact, false),
            onSelected,
            UpgradeSO.Rarity.Artifact,
            false
        );
    }

    // =====================================================
    // NORMAL / ELITE RING REWARD
    // =====================================================

    public void ShowRingChoices(Action onSelected = null)
    {
        if (!GetUpdateManager())
        {
            onSelected?.Invoke();
            return;
        }

        ShowChoices(
            GetAvailableUpgrades(default, true),
            onSelected,
            default,
            true
        );
    }

    // =====================================================
    // UPDATE MANAGER
    // =====================================================

    private bool GetUpdateManager()
    {
        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        if (updateManager == null)
        {
            Debug.LogError("[UpgradeChoiceUI] UpdateManager missing!");
            return false;
        }

        return true;
    }

    // =====================================================
    // GET AVAILABLE UPGRADES
    // =====================================================

    private List<UpgradeSO> GetAvailableUpgrades(
        UpgradeSO.Rarity rarity,
        bool ringsOnly)
    {
        List<UpgradeSO> result = new List<UpgradeSO>();

        if (updateManager == null)
            return result;

        List<UpgradeSO> available =
            updateManager.GetCurrentCharacterUpgrades();

        if (available == null)
        {
            Debug.LogWarning(
                "[UpgradeChoiceUI] Available upgrades list is null."
            );
            return result;
        }

        foreach (UpgradeSO upgrade in available)
        {
            if (upgrade == null)
                continue;

            if (ringsOnly)
            {
                if (!upgrade.CountsAsRing)
                    continue;
            }
            else
            {
                if (upgrade.GetRarity() != rarity)
                    continue;
            }

            result.Add(upgrade);
        }

        Debug.Log(
            $"[UpgradeChoiceUI] Found {result.Count} upgrades. " +
            $"Rings only: {ringsOnly} | Rarity: {rarity}"
        );

        return result;
    }

    private List<UpgradeSO> GetAvailableUpgradesForCurrentSelection()
    {
        return GetAvailableUpgrades(currentRarity, currentRingsOnly);
    }

    // =====================================================
    // SHOW CHOICES
    // =====================================================

    private void ShowChoices(
        List<UpgradeSO> availableUpgrades,
        Action onSelected,
        UpgradeSO.Rarity rarity,
        bool ringsOnly)
    {
        if (selectionInProgress)
        {
            Debug.LogWarning(
                "[UpgradeChoiceUI] Selection already in progress."
            );
            return;
        }

        if (!ValidateCreatedCards())
        {
            onSelected?.Invoke();
            return;
        }

        selectionInProgress = true;
        entranceAnimationFinished = false;
        onUpgradeSelected = onSelected;
        IconBehav.SetInteractionBlocked(true);

        currentRarity = rarity;
        currentRingsOnly = ringsOnly;

        remainingRerolls = Mathf.Max(0, rerollsPerSelection);
        excludedUpgrades.Clear();

        ResetHoverStates();
        ClearCurrentChoices();

        if (availableUpgrades == null || availableUpgrades.Count == 0)
        {
            Debug.LogWarning("[UpgradeChoiceUI] No available upgrades.");
            CompleteSelection();
            return;
        }

        List<UpgradeSO> shuffled = new List<UpgradeSO>(availableUpgrades);

        ShuffleUpgrades(shuffled);

        int count = Mathf.Min(CHOICE_COUNT, shuffled.Count);

        for (int i = 0; i < count; i++)
            currentChoices[i] = shuffled[i];

        SetupButtons();

        if (upgradeCanvas != null)
        {
            upgradeCanvas.SetActive(true);

            UpdateRerollButton();

            if (descriptionCoroutine != null)
                StopCoroutine(descriptionCoroutine);

            descriptionCoroutine =
                StartCoroutine(AdjustDescriptionsAfterLayout());

            PlayChoiceAnimation();
        }
        else
        {
            Debug.LogError("[UpgradeChoiceUI] Upgrade Canvas is missing!");
            CompleteSelection();
        }
    }

    // =====================================================
    // SHUFFLE
    // =====================================================

    private void ShuffleUpgrades(List<UpgradeSO> upgrades)
    {
        for (int i = upgrades.Count - 1; i > 0; i--)
        {
            int randomIndex = UnityEngine.Random.Range(0, i + 1);

            UpgradeSO temp = upgrades[i];
            upgrades[i] = upgrades[randomIndex];
            upgrades[randomIndex] = temp;
        }
    }

    // =====================================================
    // REROLL
    // =====================================================

    private void RerollChoices()
    {
        if (!selectionInProgress || !entranceAnimationFinished)
            return;

        if (remainingRerolls <= 0 || !CanReroll())
            return;

        List<UpgradeSO> availableUpgrades =
            GetAvailableUpgradesForCurrentSelection();

        if (availableUpgrades == null)
            return;

        foreach (UpgradeSO upgrade in currentChoices)
        {
            if (upgrade != null && !excludedUpgrades.Contains(upgrade))
                excludedUpgrades.Add(upgrade);
        }

        availableUpgrades.RemoveAll(
            upgrade => upgrade == null ||
                       excludedUpgrades.Contains(upgrade)
        );

        if (availableUpgrades.Count == 0)
        {
            Debug.LogWarning(
                "[UpgradeChoiceUI] No new upgrades available for reroll."
            );

            UpdateRerollButton();
            return;
        }

        remainingRerolls--;

        ShuffleUpgrades(availableUpgrades);

        ClearCurrentChoices();

        int count = Mathf.Min(CHOICE_COUNT, availableUpgrades.Count);

        for (int i = 0; i < count; i++)
            currentChoices[i] = availableUpgrades[i];

        ResetHoverStates();

        SetupButtons();

        entranceAnimationFinished = false;

        UpdateRerollButton();

        if (descriptionCoroutine != null)
            StopCoroutine(descriptionCoroutine);

        descriptionCoroutine =
            StartCoroutine(AdjustDescriptionsAfterLayout());

        PlayChoiceAnimation();

        Debug.Log(
            $"[UpgradeChoiceUI] Rerolled successfully! " +
            $"Remaining rerolls: {remainingRerolls}"
        );
    }

    // =====================================================
    // REROLL AVAILABILITY
    // =====================================================

    private bool CanReroll()
    {
        return currentRingsOnly ||
               currentRarity != UpgradeSO.Rarity.Artifact;
    }

    private void UpdateRerollButton()
    {
        bool canReroll = CanReroll();

        if (rerollButton != null)
        {
            rerollButton.gameObject.SetActive(canReroll);

            rerollButton.interactable =
                canReroll &&
                selectionInProgress &&
                entranceAnimationFinished &&
                remainingRerolls > 0;
        }

        if (rerollBackground != null)
            rerollBackground.SetActive(canReroll);

        if (rerollButtonText != null)
            rerollButtonText.text = $"REROLL ({remainingRerolls})";
    }

    // =====================================================
    // CLEAR CHOICES
    // =====================================================

    private void ClearCurrentChoices()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
            currentChoices[i] = null;
    }

    // =====================================================
    // SETUP BUTTONS
    // =====================================================

    private void SetupButtons()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            UpgradeSO upgrade = currentChoices[i];

            isHovering[i] = false;

            if (upgrade == null)
            {
                upgradeCardParents[i].gameObject.SetActive(false);
                upgradeButtons[i].interactable = false;
                continue;
            }

            upgradeCardParents[i].gameObject.SetActive(true);
            upgradeButtons[i].interactable = true;

            upgradeTexts[i].text = upgrade.UpgradeName;

            upgradeIcons[i].sprite = upgrade.Icon;
            upgradeIcons[i].enabled = upgrade.Icon != null;

            upgradeDescriptions[i].text = upgrade.Description;

            UpgradeSO.Rarity rarity = upgrade.GetRarity();

            upgradeRarities[i].text = rarity.ToString();
            upgradeRarities[i].color = GetRarityColor(rarity);

            upgradeDescriptions[i].rectTransform.anchoredPosition =
                originalDescriptionPositions[i];

            // Always start cards at their original scale.
            upgradeCardParents[i].localScale = originalScales[i];

            SetCardBrightnessInstant(i, normalBrightness);
        }

        RestoreCardSorting();
    }

    // =====================================================
    // DYNAMIC DESCRIPTION POSITION
    // =====================================================

    private IEnumerator AdjustDescriptionsAfterLayout()
    {
        yield return null;
        yield return new WaitForEndOfFrame();

        Canvas.ForceUpdateCanvases();

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (currentChoices[i] == null)
                continue;

            AdjustDescriptionPosition(i);
        }

        Canvas.ForceUpdateCanvases();

        descriptionCoroutine = null;
    }

    private void AdjustDescriptionPosition(int index)
    {
        TMP_Text nameText = upgradeTexts[index];
        TMP_Text descriptionText = upgradeDescriptions[index];

        if (nameText == null || descriptionText == null)
            return;

        RectTransform nameRect = nameText.rectTransform;
        RectTransform descriptionRect = descriptionText.rectTransform;

        descriptionRect.anchoredPosition =
            originalDescriptionPositions[index];

        Canvas.ForceUpdateCanvases();

        nameText.ForceMeshUpdate(true, true);

        float availableWidth = nameRect.rect.width;

        if (availableWidth <= 0f)
            return;

        Vector2 preferredSize = nameText.GetPreferredValues(
            nameText.text,
            availableWidth,
            0f
        );

        int lineCount = nameText.textInfo.lineCount;

        float renderedHeight = 0f;

        if (lineCount > 0)
        {
            TMP_LineInfo firstLine = nameText.textInfo.lineInfo[0];
            TMP_LineInfo lastLine = nameText.textInfo.lineInfo[lineCount - 1];

            renderedHeight = Mathf.Abs(
                firstLine.ascender - lastLine.descender
            );
        }

        if (lineCount <= 0)
        {
            float estimatedLineHeight = Mathf.Max(1f, nameText.fontSize);

            lineCount = Mathf.Max(
                1,
                Mathf.CeilToInt(preferredSize.y / estimatedLineHeight)
            );

            renderedHeight = preferredSize.y;
        }

        float singleLineHeight = nameText.fontSize;

        if (nameText.textInfo.lineCount > 0)
        {
            TMP_LineInfo firstLine = nameText.textInfo.lineInfo[0];

            singleLineHeight = Mathf.Abs(
                firstLine.ascender - firstLine.descender
            );
        }

        float extraHeight = Mathf.Max(
            0f,
            renderedHeight - singleLineHeight
        );

        Vector2 newPosition = originalDescriptionPositions[index];

        newPosition.y -= extraHeight;

        if (lineCount > 1)
            newPosition.y -= descriptionExtraSpacing;

        descriptionRect.anchoredPosition = newPosition;

        if (enableNameDebugLogs)
        {
            Debug.Log(
                $"[UpgradeChoiceUI] NAME LAYOUT | " +
                $"Card: {index + 1} | " +
                $"Name: \"{nameText.text}\" | " +
                $"Lines: {lineCount} | " +
                $"Width: {availableWidth:F2} | " +
                $"Preferred Height: {preferredSize.y:F2} | " +
                $"Rendered Height: {renderedHeight:F2} | " +
                $"Single Line Height: {singleLineHeight:F2} | " +
                $"Extra Height: {extraHeight:F2} | " +
                $"Original Y: {originalDescriptionPositions[index].y:F2} | " +
                $"New Y: {newPosition.y:F2}"
            );
        }
    }

    // =====================================================
    // RARITY COLORS
    // =====================================================

    private Color GetRarityColor(UpgradeSO.Rarity rarity)
    {
        switch (rarity)
        {
            case UpgradeSO.Rarity.Normal:
                return normalColor;

            case UpgradeSO.Rarity.Epic:
                return epicColor;

            case UpgradeSO.Rarity.Artifact:
                return artifactColor;

            default:
                return Color.white;
        }
    }

    // =====================================================
    // CARD THROW ANIMATION
    // =====================================================

    private void PlayChoiceAnimation()
    {
        StopCardThrowAnimations();

        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);

        animationCoroutine = StartCoroutine(AnimateChoices());
    }

    private IEnumerator AnimateChoices()
    {
        if (waitForTransition)
        {
            for (int i = 0; i < CHOICE_COUNT; i++)
            {
                if (currentChoices[i] != null)
                    upgradeCardParents[i].localScale = Vector3.zero;
            }

            float waited = 0f;

            while (waited < maxTransitionWait &&
                   TransitionManager.IsAnyTransitionPlaying())
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        RestoreCardSorting();

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (currentChoices[i] == null)
                continue;

            upgradeCardParents[i].localScale = Vector3.zero;
            upgradeCardParents[i].localPosition = originalPositions[i];
            upgradeCardParents[i].localRotation = originalRotations[i];

            SetCardBrightnessInstant(i, normalBrightness);
        }

        bool firstCard = true;
        int animatedCount = 0;

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (currentChoices[i] == null)
                continue;

            if (!firstCard)
            {
                yield return new WaitForSecondsRealtime(
                    Mathf.Max(0f, throwStagger)
                );
            }

            firstCard = false;
            animatedCount++;

            cardThrowCoroutines[i] = StartCoroutine(ThrowCard(i));
        }

        float totalWait =
            Mathf.Max(0.01f, throwDuration) +
            Mathf.Max(0f, throwStagger) * Mathf.Max(0, animatedCount - 1);

        yield return new WaitForSecondsRealtime(totalWait);

        // IMPORTANT: Explicitly restore all card scales
        // before enabling hover interaction.
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (currentChoices[i] == null ||
                upgradeCardParents[i] == null)
                continue;

            upgradeCardParents[i].localScale = originalScales[i];
        }

        ResetHoverStates();

        entranceAnimationFinished = true;
        animationCoroutine = null;

        UpdateRerollButton();
    }

    private IEnumerator ThrowCard(int index)
    {
        RectTransform card = upgradeCardParents[index] as RectTransform;

        if (card == null)
        {
            Debug.LogError("[UpgradeChoiceUI] Card must have a RectTransform.");
            yield break;
        }

        RectTransform parentRect = card.parent as RectTransform;

        if (parentRect == null)
            yield break;

        Vector3 targetPosition = originalPositions[index];
        Vector3 targetScale = originalScales[index];

        float landingAngle = index == 0
            ? leftCardLandingRotation
            : index == 1
                ? middleCardLandingRotation
                : rightCardLandingRotation;

        Quaternion targetRotation =
            originalRotations[index] *
            Quaternion.Euler(0f, 0f, landingAngle);

        landingRotations[index] = targetRotation;

        Canvas canvas = card.GetComponentInParent<Canvas>();

        Camera uiCamera = null;

        if (canvas != null &&
            canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = canvas.worldCamera;
        }

        Vector3 targetWorldPosition =
            parentRect.TransformPoint(targetPosition);

        Vector2 targetScreenPosition =
            RectTransformUtility.WorldToScreenPoint(
                uiCamera,
                targetWorldPosition
            );

        Vector3 currentScale = card.localScale;
        card.localScale = targetScale;

        Vector3[] corners = new Vector3[4];
        card.GetWorldCorners(corners);

        Vector2 screenBottomLeft =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[0]);

        Vector2 screenTopLeft =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[1]);

        Vector2 screenBottomRight =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[3]);

        float cardWidth = Vector2.Distance(
            screenBottomLeft,
            screenBottomRight
        );

        float cardHeight = Vector2.Distance(
            screenBottomLeft,
            screenTopLeft
        );

        card.localScale = currentScale;

        float halfWidth = cardWidth * 0.5f;
        float halfHeight = cardHeight * 0.5f;

        Vector2 direction = throwDirection.sqrMagnitude > 0.001f
            ? throwDirection.normalized
            : Vector2.down;

        float distanceX = direction.x > 0f
            ? (targetScreenPosition.x + halfWidth + offscreenPadding) /
              direction.x
            : direction.x < 0f
                ? (Screen.width + halfWidth + offscreenPadding -
                   targetScreenPosition.x) / -direction.x
                : float.PositiveInfinity;

        float distanceY = direction.y > 0f
            ? (targetScreenPosition.y + halfHeight + offscreenPadding) /
              direction.y
            : direction.y < 0f
                ? (Screen.height + halfHeight + offscreenPadding -
                   targetScreenPosition.y) / -direction.y
                : float.PositiveInfinity;

        float distance = Mathf.Min(distanceX, distanceY);

        Vector2 startScreenPosition =
            targetScreenPosition - direction * distance;

        bool converted =
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                startScreenPosition,
                uiCamera,
                out Vector2 startLocalPosition
            );

        if (!converted)
            yield break;

        Vector3 startPosition = new Vector3(
            startLocalPosition.x,
            startLocalPosition.y,
            targetPosition.z
        );

        Quaternion startRotation =
            targetRotation *
            Quaternion.Euler(0f, 0f, -throwRotation);

        card.localPosition = startPosition;
        card.localRotation = startRotation;
        card.localScale = Vector3.zero;

        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, throwDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            float movement = 1f - Mathf.Pow(1f - t, 3f);
            float bounce = Mathf.Sin(t * Mathf.PI);

            card.localPosition = Vector3.Lerp(
                startPosition,
                targetPosition,
                movement
            );

            card.localRotation = Quaternion.Slerp(
                startRotation,
                targetRotation,
                movement
            );

            float scale = Mathf.Lerp(
                0f,
                throwOvershoot,
                movement
            );

            scale += bounce * landingBounce;

            card.localScale = targetScale * scale;

            yield return null;
        }

        card.localPosition = targetPosition;
        card.localRotation = targetRotation;
        card.localScale = targetScale;

        cardThrowCoroutines[index] = null;
    }

    private void StopCardThrowAnimations()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (cardThrowCoroutines[i] != null)
            {
                StopCoroutine(cardThrowCoroutines[i]);
                cardThrowCoroutines[i] = null;
            }
        }
    }

    // =====================================================
    // SELECT UPGRADE
    // =====================================================

    private void SelectUpgrade(int index)
    {
        if (!selectionInProgress || !entranceAnimationFinished)
            return;

        if (index < 0 || index >= CHOICE_COUNT)
            return;

        UpgradeSO selectedUpgrade = currentChoices[index];

        if (selectedUpgrade == null)
            return;

        if (!GetUpdateManager())
            return;

        foreach (Button button in upgradeButtons)
        {
            if (button != null)
                button.interactable = false;
        }

        if (rerollButton != null)
            rerollButton.interactable = false;

        ResetHoverStates();

        Debug.Log(
            $"[UpgradeChoiceUI] APPLYING UPGRADE | " +
            $"Name: {selectedUpgrade.UpgradeName} | " +
            $"Rarity: {selectedUpgrade.GetRarity()} | " +
            $"Card: {index + 1}"
        );

        updateManager.ApplyUpgrade(selectedUpgrade);

        CompleteSelection();
    }

    // =====================================================
    // COMPLETE SELECTION
    // =====================================================

    private void CompleteSelection()
    {
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        StopCardThrowAnimations();

        if (descriptionCoroutine != null)
        {
            StopCoroutine(descriptionCoroutine);
            descriptionCoroutine = null;
        }

        entranceAnimationFinished = false;

        ResetHoverStates();
        ResetChoiceScales();

        if (rerollButton != null)
            rerollButton.interactable = false;

        if (upgradeCanvas != null)
            upgradeCanvas.SetActive(false);

        selectionInProgress = false;
        IconBehav.SetInteractionBlocked(false);

        Action callback = onUpgradeSelected;
        onUpgradeSelected = null;

        ClearCurrentChoices();
        excludedUpgrades.Clear();

        Debug.Log("[UpgradeChoiceUI] Selection completed.");

        callback?.Invoke();
    }

    // =====================================================
    // RESET SCALES
    // =====================================================

    private void ResetChoiceScales()
    {
        if (upgradeCardParents == null)
            return;

        for (int i = 0; i < upgradeCardParents.Length &&
                        i < CHOICE_COUNT; i++)
        {
            if (upgradeCardParents[i] == null)
                continue;

            upgradeCardParents[i].localScale = originalScales[i];
            upgradeCardParents[i].localRotation = landingRotations[i];
            upgradeCardParents[i].localPosition = originalPositions[i];
        }
    }

    // =====================================================
    // HIDE
    // =====================================================

    public void HideUpgradeChoices()
    {
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        StopCardThrowAnimations();

        if (descriptionCoroutine != null)
        {
            StopCoroutine(descriptionCoroutine);
            descriptionCoroutine = null;
        }

        entranceAnimationFinished = false;

        ResetHoverStates();
        ResetChoiceScales();

        selectionInProgress = false;
        onUpgradeSelected = null;

        IconBehav.SetInteractionBlocked(false);

        remainingRerolls = 0;
        excludedUpgrades.Clear();

        if (rerollButton != null)
            rerollButton.interactable = false;

        if (upgradeCanvas != null)
            upgradeCanvas.SetActive(false);

        ClearCurrentChoices();

        Debug.Log("[UpgradeChoiceUI] Upgrade choices hidden.");
    }
}

// =============================================================
// CARD HOVER HANDLER
// =============================================================

public class UpgradeCardHoverHandler : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    private UpgradeChoiceUI owner;
    private int cardIndex;

    public void Initialize(UpgradeChoiceUI choiceUI, int index)
    {
        owner = choiceUI;
        cardIndex = index;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (owner != null)
            owner.OnCardHoverEnter(cardIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (owner != null)
            owner.OnCardHoverExit(cardIndex);
    }
}
