using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class UpgradeChoiceUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UpdateManager updateManager;
    private PerkUI perkUI;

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

    [Header("Rarity Colors")]
    [SerializeField] private Color normalColor = new Color(0.85f, 0.85f, 0.85f);
    [SerializeField] private Color epicColor = new Color(0.65f, 0.25f, 1f);
    [SerializeField] private Color artifactColor = new Color(1f, 0.72f, 0.1f);

    [Header("Card Spacing")]
    [SerializeField] private float additionalCardSpacing = 180f;

    [Header("Card Throw Animation")]
    [SerializeField] private float throwDuration = 0.65f;
    [SerializeField] private float throwStagger = 0.18f;

    [Header("Throw Directions")]
    [SerializeField] private Vector2 firstCardDirection = new Vector2(-1f, 0f);
    [SerializeField] private Vector2 middleCardDirection = new Vector2(0f, 0f);
    [SerializeField] private Vector2 thirdCardDirection = new Vector2(1f, 0f);

    [Header("Throw Arc")]
    [SerializeField] private float throwArcHeight = 0f;

    [Header("Offscreen Spawn")]
    [SerializeField] private float offscreenPadding = 250f;

    [Header("First Card")]
    [SerializeField] private Vector2 firstCardOffset = new Vector2(40f, 0f);

    [Header("Hover Animation")]
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float hoverSpeed = 12f;

    [Header("Hover Brightness")]
    [Range(0f, 1f)]
    [SerializeField] private float normalBrightness = 0.55f;

    [Range(0f, 1f)]
    [SerializeField] private float hoverBrightness = 1f;

    [SerializeField] private float brightnessSpeed = 12f;

    [Header("Local Co-op")]
    [Tooltip("Optional. Shows Player 1 picks / Player 2 picks in co-op; hidden when alone.")]
    [SerializeField] private TMP_Text playerLabel;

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
    private Quaternion[] tiltedRotations = new Quaternion[CHOICE_COUNT];
    private Vector3[] originalPositions = new Vector3[CHOICE_COUNT];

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

    private readonly List<RaycastResult> pointerHits =
        new List<RaycastResult>(16);

    private readonly List<UpgradeSO> excludedUpgrades =
        new List<UpgradeSO>();

    private UpgradeSO.Rarity currentRarity;
    private bool currentRingsOnly;

    private int currentPlayer;

    private static bool IsCoop =>
        GameSession.Instance != null && GameSession.Instance.IsCoop;

    private void ForEachPlayer(Action<Action> show, Action onSelected)
    {
        SetPlayer(0);

        show(() =>
        {
            if (!IsCoop)
            {
                onSelected?.Invoke();
                return;
            }

            SetPlayer(1);

            show(() =>
            {
                SetPlayer(0);
                onSelected?.Invoke();
            });
        });
    }

    public void SetPlayer(int player)
    {
        currentPlayer = Mathf.Clamp(player, 0, 1);

        if (perkUI == null)
            perkUI = FindFirstObjectByType<PerkUI>();

        if (perkUI != null)
            perkUI.SetPlayer(currentPlayer);

        if (playerLabel == null)
            return;

        playerLabel.gameObject.SetActive(IsCoop);

        playerLabel.text =
            currentPlayer == 0 ? "Player 1 picks" : "Player 2 picks";
    }

    public void ShowPlayerPerks(int player)
    {
        SetPlayer(player);
    }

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

            Quaternion targetRotation = isHovering[i]
                ? originalRotations[i]
                : tiltedRotations[i];

            upgradeCardParents[i].localRotation = Quaternion.Lerp(
                upgradeCardParents[i].localRotation,
                targetRotation,
                scaleBlend
            );

            KeepCardLevel(i);

            float brightness = isHovering[i]
                ? hoverBrightness
                : normalBrightness;

            UpdateCardBrightness(i, brightnessBlend, brightness);
        }
    }

    // Tilted cards rest at the same height as the upright middle card.
    private void KeepCardLevel(int index)
    {
        Transform card = upgradeCardParents[index];
        Vector3 position = originalPositions[index];

        position.y += cardInstances[index].GetTiltHeightCorrection(
            originalRotations[index],
            card.localRotation,
            card.localScale
        );

        card.localPosition = position;
    }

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

    private bool ValidatePrefabReferences()
    {
        bool valid = true;

        if (upgradeCanvas == null)
            valid = false;

        if (cardContainer == null)
            valid = false;

        if (upgradeCardPrefab == null)
            valid = false;

        if (upgradeCardPrefab != null &&
            !upgradeCardPrefab.Validate())
            valid = false;

        return valid;
    }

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
                continue;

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
    }

    private bool ValidateCreatedCards()
    {
        bool allValid = true;

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (cardInstances[i] == null ||
                upgradeCardParents[i] == null ||
                upgradeButtons[i] == null ||
                upgradeTexts[i] == null ||
                upgradeIcons[i] == null ||
                upgradeDescriptions[i] == null ||
                upgradeRarities[i] == null ||
                backgrounds[i] == null)
            {
                allValid = false;
            }
        }

        return allValid;
    }

    private void SetupCardCanvases()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (upgradeCardParents[i] == null)
                continue;

            Canvas parentCanvas =
                upgradeCardParents[i].parent != null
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
            {
                cardCanvases[i].overrideSorting = true;
                cardCanvases[i].sortingOrder = BASE_SORTING_ORDER + i;
            }
        }
    }


    private void InitializeCards()
    {
        SetupCardCanvases();

        // Use the middle card as the reference for the shared Y.
        RectTransform middleCard =
            upgradeCardParents[1] as RectTransform;

        if (middleCard == null)
            return;

        float sharedY = middleCard.localPosition.y;

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            int index = i;

            RectTransform cardRect =
                upgradeCardParents[i] as RectTransform;

            if (cardRect == null)
                continue;

            originalScales[i] = cardRect.localScale;
            originalRotations[i] = cardRect.localRotation;
            tiltedRotations[i] = originalRotations[i];

            // Horizontal spacing only.
            float horizontalOffset =
                (i - 1) * additionalCardSpacing;

            // Optional offset for the first card.
            if (i == 0)
                horizontalOffset += firstCardOffset.x;

            // Force every card to have the exact same landing Y.
            originalPositions[i] = new Vector3(
                cardRect.localPosition.x + horizontalOffset,
                sharedY,
                cardRect.localPosition.z
            );

            cardRect.localPosition = originalPositions[i];
            cardRect.localRotation = originalRotations[i];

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


    public void OnCardHoverEnter(int index)
    {
        if (!selectionInProgress ||
            !entranceAnimationFinished ||
            EscManager.isPaused ||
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

            if (cardCanvases[i] == null)
                continue;

            cardCanvases[i].overrideSorting = true;

            cardCanvases[i].sortingOrder =
                i == index
                    ? BASE_SORTING_ORDER + CHOICE_COUNT + 1
                    : BASE_SORTING_ORDER + i;
        }

        if (upgradeCardParents[index] != null)
            upgradeCardParents[index].SetAsLastSibling();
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

    // STARTING SELECTION ORDER

    public void ShowStartingUpgradeChoice(Action onSelected = null)
    {
        ShowStartingArtifactChoice(onSelected);
    }

    public void ShowStartingArtifactChoice(Action onSelected = null)
    {
        SetPlayer(0);

        ShowArtifactSelection(() =>
        {
            ShowRingSelection(() =>
            {
                if (!IsCoop)
                {
                    SetPlayer(0);
                    onSelected?.Invoke();
                    return;
                }

                SetPlayer(1);

                ShowArtifactSelection(() =>
                {
                    ShowRingSelection(() =>
                    {
                        SetPlayer(0);
                        onSelected?.Invoke();
                    });
                });
            });
        });
    }

    public void ShowStartingRingChoice(Action onSelected = null)
    {
        ForEachPlayer(ShowRingSelection, onSelected);
    }

    // NORMAL ARTIFACT AND RING SELECTIONS

    public void ShowArtifactChoices(Action onSelected = null)
    {
        ForEachPlayer(ShowArtifactSelection, onSelected);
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

    public void ShowRingChoices(Action onSelected = null)
    {
        ForEachPlayer(ShowRingSelection, onSelected);
    }

    private void ShowRingSelection(Action onSelected)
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

    private bool GetUpdateManager()
    {
        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        return updateManager != null;
    }

    private List<UpgradeSO> GetAvailableUpgrades(
        UpgradeSO.Rarity rarity,
        bool ringsOnly)
    {
        List<UpgradeSO> result = new List<UpgradeSO>();

        if (updateManager == null)
            return result;

        List<UpgradeSO> available =
            updateManager.GetCurrentCharacterUpgrades(currentPlayer);

        if (available == null)
            return result;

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

        return result;
    }

    private List<UpgradeSO> GetAvailableUpgradesForCurrentSelection()
    {
        return GetAvailableUpgrades(currentRarity, currentRingsOnly);
    }

    private void ShowChoices(
        List<UpgradeSO> availableUpgrades,
        Action onSelected,
        UpgradeSO.Rarity rarity,
        bool ringsOnly)
    {
        if (selectionInProgress)
            return;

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
            CompleteSelection();
            return;
        }

        List<UpgradeSO> shuffled =
            new List<UpgradeSO>(availableUpgrades);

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
            CompleteSelection();
        }
    }

    private void ShuffleUpgrades(List<UpgradeSO> upgrades)
    {
        for (int i = upgrades.Count - 1; i > 0; i--)
        {
            int randomIndex = GameRandom.Range(0, i + 1);

            UpgradeSO temp = upgrades[i];
            upgrades[i] = upgrades[randomIndex];
            upgrades[randomIndex] = temp;
        }
    }

    private void RerollChoices()
    {
        if (!selectionInProgress || !entranceAnimationFinished)
            return;

        if (remainingRerolls <= 0 || !CanReroll())
            return;

        if (CoopNet.Intercepts)
        {
            if (LocalPlayers.CanControl(currentPlayer))
                CoopNet.SubmitReroll(currentPlayer);

            return;
        }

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
    }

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

    private void ClearCurrentChoices()
    {
        for (int i = 0; i < CHOICE_COUNT; i++)
            currentChoices[i] = null;
    }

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

            upgradeCardParents[i].localScale = originalScales[i];
            upgradeCardParents[i].localRotation = originalRotations[i];

            SetCardBrightnessInstant(i, normalBrightness);
        }

        RestoreCardSorting();
    }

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

        if (nameText.enableAutoSizing)
            return;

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
    }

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

        Vector3[] spawnPositions = GetCardSpawnPositions();

        bool firstCard = true;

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

            cardThrowCoroutines[i] = StartCoroutine(
                ThrowCard(i, spawnPositions[i])
            );
        }

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (cardThrowCoroutines[i] != null)
                yield return cardThrowCoroutines[i];
        }

        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            if (currentChoices[i] != null &&
                upgradeCardParents[i] != null)
            {
                upgradeCardParents[i].localScale = originalScales[i];
                upgradeCardParents[i].localRotation = tiltedRotations[i];
                KeepCardLevel(i);
            }
        }

        ResetHoverStates();

        entranceAnimationFinished = true;
        animationCoroutine = null;

        UpdateRerollButton();
        RefreshHoverAfterLanding();
    }

    // All cards now spawn on one horizontal line.
    private Vector3[] GetCardSpawnPositions()
    {
        Vector3[] spawnPositions = new Vector3[CHOICE_COUNT];

        RectTransform parentRect = cardContainer as RectTransform;

        if (parentRect == null)
        {
            float spawnY = originalPositions[1].y -
                           Screen.height -
                           offscreenPadding;

            for (int i = 0; i < CHOICE_COUNT; i++)
            {
                spawnPositions[i] = new Vector3(
                    originalPositions[i].x,
                    spawnY,
                    originalPositions[i].z
                );
            }

            return spawnPositions;
        }

        Canvas canvas = parentRect.GetComponentInParent<Canvas>();

        Camera uiCamera = null;

        if (canvas != null &&
            canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = canvas.worldCamera;
        }

        Vector3 centerWorldPosition =
            parentRect.TransformPoint(parentRect.rect.center);

        Vector2 centerScreenPosition =
            RectTransformUtility.WorldToScreenPoint(
                uiCamera,
                centerWorldPosition
            );

        centerScreenPosition.y = -offscreenPadding;

        bool converted =
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                centerScreenPosition,
                uiCamera,
                out Vector2 centerLocalPosition
            );

        if (!converted)
            return spawnPositions;

        // IMPORTANT:
        // Every card gets the exact same Y coordinate.
        // Only the X coordinate changes.
        for (int i = 0; i < CHOICE_COUNT; i++)
        {
            spawnPositions[i] = new Vector3(
                originalPositions[i].x,
                centerLocalPosition.y,
                originalPositions[i].z
            );
        }

        return spawnPositions;
    }

    private void RefreshHoverAfterLanding()
    {
        if (EventSystem.current == null || Mouse.current == null)
            return;

        var pointer = new PointerEventData(EventSystem.current)
        {
            position = Mouse.current.position.ReadValue()
        };

        EventSystem.current.RaycastAll(pointer, pointerHits);

        if (pointerHits.Count > 0)
        {
            var hover =
                pointerHits[0].gameObject
                    .GetComponentInParent<UpgradeCardHoverHandler>();

            if (hover != null)
                hover.OnPointerEnter(pointer);
        }

        pointerHits.Clear();
    }

    private IEnumerator ThrowCard(
        int index,
        Vector3 spawnPosition)
    {
        if (cardInstances[index] == null ||
            upgradeCardParents[index] == null)
            yield break;

        Vector2 direction = index == 0
            ? firstCardDirection
            : index == 1
                ? middleCardDirection
                : thirdCardDirection;

        tiltedRotations[index] =
            cardInstances[index].GetTiltedRotation(
                originalRotations[index],
                direction
            );

        yield return cardInstances[index].PlayDealAnimation(
            spawnPosition,
            originalPositions[index],
            originalRotations[index],
            originalScales[index],
            direction,
            throwDuration,
            throwArcHeight
        );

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

    // ONLINE MULTIPLAYER SUPPORT

    public bool AcceptsPick(int player) =>
        IsOpen &&
        selectionInProgress &&
        entranceAnimationFinished &&
        currentPlayer == player;

    public bool PickFromNetwork(int player, int index)
    {
        if (!AcceptsPick(player) ||
            index < 0 ||
            index >= CHOICE_COUNT ||
            currentChoices[index] == null)
            return false;

        SelectUpgrade(index);
        return true;
    }

    public bool RerollFromNetwork(int player)
    {
        if (!AcceptsPick(player) ||
            remainingRerolls <= 0 ||
            !CanReroll())
            return false;

        RerollChoices();
        return true;
    }

    private void SelectUpgrade(int index)
    {
        if (!selectionInProgress || !entranceAnimationFinished)
            return;

        if (CoopNet.Intercepts)
        {
            if (LocalPlayers.CanControl(currentPlayer) &&
                index >= 0 &&
                index < CHOICE_COUNT)
            {
                CoopNet.SubmitPick(currentPlayer, index);
            }

            return;
        }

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

        updateManager.ApplyUpgrade(selectedUpgrade, currentPlayer);

        CompleteSelection();
    }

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

        callback?.Invoke();
    }

    private void ResetChoiceScales()
    {
        if (upgradeCardParents == null)
            return;

        for (int i = 0;
             i < upgradeCardParents.Length && i < CHOICE_COUNT;
             i++)
        {
            if (upgradeCardParents[i] == null)
                continue;

            upgradeCardParents[i].localScale = originalScales[i];
            upgradeCardParents[i].localRotation = originalRotations[i];
            upgradeCardParents[i].localPosition = originalPositions[i];
        }
    }

    public bool IsOpen =>
        upgradeCanvas != null &&
        upgradeCanvas.activeInHierarchy;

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
    }
}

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
