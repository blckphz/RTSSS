
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CardUI :
    MonoBehaviour,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler,
    IPointerEnterHandler,
    IPointerExitHandler
{
    [Header("Card")]
    [SerializeField] private Image cardImage;

    private CharacterSO character;

    [Header("Ghost")]
    [SerializeField] private GameObject ghostPrefab;

    [Header("Drag")]
    [SerializeField] private float draggedScale = 1.1f;

    [Header("Ability Preview Cycle")]
    [SerializeField, Min(0.1f)]
    private float abilityPreviewSwitchInterval = 1.5f;

    [Header("Hover")]
    [SerializeField] private float hoverScale = 1.15f;

    private CardManager cardManager;
    private Camera mainCamera;
    private GridManager gridManager;
    private GridHighlightManager highlightManager;
    private EncounterManager encounterManager;
    private Canvas canvas;

    private GameObject ghostObject;
    private AbilitySO dragPreviewAbility;

    private readonly List<AbilitySO> dragPreviewAbilities =
        new List<AbilitySO>();

    private int dragPreviewAbilityIndex;
    private float abilityPreviewTimer;

    // What the grid preview currently shows, so dragging inside the
    // same tile does not recompute and redraw the whole range on
    // every mouse move.
    private AbilitySO shownPreviewAbility;
    private Vector2Int shownPreviewTile;
    private bool hasShownPreview;

    private AttackUnit ghostAttackUnit;

    private Vector2 originalAnchoredPosition;
    private Transform originalParent;
    private Vector3 originalScale;

    private Vector2Int currentGridPosition;

    // Tile hover sound tracking
    private Vector2Int lastHoveredGridPosition;
    private bool hasLastHoveredGridPosition;

    private bool dragging;
    private bool hovering;
    private bool validPlacement;

    // =====================================================
    // UNITY
    // =====================================================

    private void Awake()
    {
        if (cardImage == null)
            cardImage = GetComponent<Image>();

        if (cardImage == null)
            cardImage = GetComponentInChildren<Image>(true);

        if (cardImage == null)
            Debug.LogError("[CardUI] No Image component found.", this);

        originalScale = transform.localScale;
    }

    private void Update()
    {
        UpdateAbilityPreviewCycle();
    }

    private void OnDisable()
    {
        dragging = false;
        validPlacement = false;

        ResetAbilityPreviewCycle();

        hasLastHoveredGridPosition = false;

        if (highlightManager != null)
        {
            highlightManager.ClearDragAbilityPreview();
            highlightManager.ClearPlacementTile();
        }

        DestroyGhost();
    }

    // =====================================================
    // SETUP
    // =====================================================

    public void Setup(CardManager manager, CharacterSO characterData)
    {
        cardManager = manager;
        character = characterData;

        if (character == null)
        {
            Debug.LogError("[CardUI] Character data is null.", this);
            return;
        }

        if (cardImage == null)
            cardImage = GetComponent<Image>();

        if (cardImage == null)
            cardImage = GetComponentInChildren<Image>(true);

        if (cardImage != null)
        {
            cardImage.color = Color.white;

            if (character.icon != null)
            {
                cardImage.sprite = character.icon;
                cardImage.enabled = true;
                cardImage.type = Image.Type.Simple;
            }
        }

        if (cardManager != null)
        {
            gridManager = cardManager.GetGridManager();
            mainCamera = cardManager.GetCamera();
        }

        encounterManager = FindFirstObjectByType<EncounterManager>();

        if (gridManager != null)
            highlightManager = gridManager.GetHighlightManager();

        if (highlightManager == null)
            highlightManager = FindFirstObjectByType<GridHighlightManager>();

        canvas = GetComponentInParent<Canvas>();

        originalParent = transform.parent;
        originalScale = transform.localScale;

        UpdateHandPosition();
    }

    // =====================================================
    // HAND POSITION
    // =====================================================

    public void UpdateHandPosition()
    {
        RectTransform rect = GetComponent<RectTransform>();

        if (rect != null)
            originalAnchoredPosition = rect.anchoredPosition;
    }

    public Vector2 GetHandPosition()
    {
        return originalAnchoredPosition;
    }

    // =====================================================
    // POINTER HOVER
    // =====================================================

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;

        if (dragging || EscManager.isPaused)
            return;

        transform.localScale = originalScale * hoverScale;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;

        if (dragging)
            return;

        transform.localScale = originalScale;
    }

    // =====================================================
    // BEGIN DRAG
    // =====================================================

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanStartDrag())
            return;

        dragging = true;
        validPlacement = false;

        hasLastHoveredGridPosition = false;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardDragStart();

        if (cardManager != null)
            cardManager.OnCardDragStarted();

        SaveCardPosition();

        transform.localScale = originalScale * draggedScale;

        if (cardImage != null)
            cardImage.enabled = false;

        FindDragPreviewAbilities();

        CreateGhost();

        UpdateGhost(eventData.position);
    }

    // =====================================================
    // DRAG
    // =====================================================

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;

        FollowMouse(eventData.position);

        UpdateGhost(eventData.position);
    }

    // =====================================================
    // END DRAG
    // =====================================================

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;

        dragging = false;

        ClearDragPreview();
        ResetAbilityPreviewCycle();

        hasLastHoveredGridPosition = false;

        bool successfullyPlaced = false;

        if (validPlacement)
            successfullyPlaced = PlaceCard();
        else
            ReturnCardToHand();

        if (AudioFXManager.Instance != null)
        {
            if (successfullyPlaced)
                AudioFXManager.Instance.PlayCardPlacement();
            else
                AudioFXManager.Instance.PlayCardDragCancel();
        }

        if (cardManager != null)
            cardManager.OnCardDragEnded(!successfullyPlaced);

        validPlacement = false;
        dragPreviewAbility = null;
    }

    // =====================================================
    // CAN START DRAG
    // =====================================================

    private bool CanStartDrag()
    {
        if (EscManager.isPaused)
            return false;

        if (cardManager == null ||
            gridManager == null ||
            mainCamera == null ||
            highlightManager == null ||
            character == null ||
            character.prefabToSpawn == null)
        {
            return false;
        }

        if (encounterManager != null)
        {
            if (!encounterManager.IsEncounterRunning())
                return false;

            if (!encounterManager.IsPreparing())
                return false;
        }

        return true;
    }

    // =====================================================
    // SAVE CARD POSITION
    // =====================================================

    private void SaveCardPosition()
    {
        RectTransform rect = GetComponent<RectTransform>();

        if (rect != null)
            originalAnchoredPosition = rect.anchoredPosition;

        originalParent = transform.parent;
    }

    // =====================================================
    // FOLLOW MOUSE
    // =====================================================

    private void FollowMouse(Vector2 screenPosition)
    {
        if (canvas == null)
            return;

        RectTransform rect = GetComponent<RectTransform>();

        if (rect == null)
            return;

        RectTransform canvasRect =
            canvas.GetComponent<RectTransform>();

        if (canvasRect == null)
            return;

        Camera eventCamera =
            canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : canvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPosition,
            eventCamera,
            out Vector2 localPosition))
        {
            rect.position = canvasRect.TransformPoint(localPosition);
        }
    }

    // =====================================================
    // FIND ALL ABILITIES FOR DRAG PREVIEW
    // =====================================================

    private void FindDragPreviewAbilities()
    {
        ResetAbilityPreviewCycle();

        if (character == null)
            return;

        var abilities = character.GetAbilities();

        if (abilities == null || abilities.Count == 0)
            return;

        for (int i = 0; i < abilities.Count; i++)
        {
            if (abilities[i] != null)
                dragPreviewAbilities.Add(abilities[i]);
        }

        if (dragPreviewAbilities.Count == 0)
            return;

        dragPreviewAbilityIndex = 0;
        dragPreviewAbility = dragPreviewAbilities[0];
    }

    // =====================================================
    // ABILITY PREVIEW CYCLE
    // =====================================================

    private void UpdateAbilityPreviewCycle()
    {
        if (!dragging ||
            !validPlacement ||
            dragPreviewAbilities.Count <= 1)
        {
            return;
        }

        abilityPreviewTimer += Time.deltaTime;

        if (abilityPreviewTimer < abilityPreviewSwitchInterval)
            return;

        abilityPreviewTimer = 0f;

        dragPreviewAbilityIndex++;

        if (dragPreviewAbilityIndex >= dragPreviewAbilities.Count)
            dragPreviewAbilityIndex = 0;

        dragPreviewAbility =
            dragPreviewAbilities[dragPreviewAbilityIndex];

        UpdateDragAbilityPreview();
    }

    private void ResetAbilityPreviewCycle()
    {
        abilityPreviewTimer = 0f;
        dragPreviewAbilityIndex = 0;

        dragPreviewAbilities.Clear();
        dragPreviewAbility = null;
    }

    // =====================================================
    // UPDATE DRAG ABILITY PREVIEW
    // =====================================================

    private void UpdateDragAbilityPreview()
    {
        if (!dragging ||
            !validPlacement ||
            ghostObject == null ||
            dragPreviewAbility == null ||
            highlightManager == null)
        {
            ClearDragPreview();
            return;
        }

        if (hasShownPreview &&
            shownPreviewAbility == dragPreviewAbility &&
            shownPreviewTile == currentGridPosition)
        {
            return;
        }

        if (ghostAttackUnit == null)
            ghostAttackUnit = ghostObject.GetComponent<AttackUnit>();

        if (ghostAttackUnit != null)
            ghostAttackUnit.SetLogicalGridPosition(currentGridPosition);

        highlightManager.ShowDragAbilityPreview(
            dragPreviewAbility,
            ghostObject,
            currentGridPosition
        );

        shownPreviewAbility = dragPreviewAbility;
        shownPreviewTile = currentGridPosition;
        hasShownPreview = true;
    }

    private void ClearDragPreview()
    {
        abilityPreviewTimer = 0f;

        hasShownPreview = false;
        shownPreviewAbility = null;

        if (highlightManager != null)
            highlightManager.ClearDragAbilityPreview();
    }

    // =====================================================
    // CREATE GHOST
    // =====================================================

    private void CreateGhost()
    {
        GameObject prefabToUse =
            ghostPrefab != null ? ghostPrefab : character.prefabToSpawn;

        if (prefabToUse == null)
        {
            Debug.LogError("[CardUI] No ghost prefab assigned.", this);
            return;
        }

        ghostObject = Instantiate(prefabToUse);

        ghostObject.name = character.characterName + "_Ghost";

        ApplyCharacterIconToGhost();

        DisableGhostBehaviour();

        ghostObject.SetActive(true);
    }

    // =====================================================
    // APPLY CHARACTER ICON TO GHOST
    // =====================================================

    private void ApplyCharacterIconToGhost()
    {
        if (ghostObject == null || character == null)
            return;

        SpriteRenderer spriteRenderer =
            ghostObject.GetComponent<SpriteRenderer>();

        if (spriteRenderer == null)
        {
            spriteRenderer =
                ghostObject.GetComponentInChildren<SpriteRenderer>(true);
        }

        if (spriteRenderer == null)
        {
            Debug.LogError(
                "[CardUI] Ghost prefab has no SpriteRenderer.",
                ghostObject
            );

            return;
        }

        if (character.icon != null)
        {
            spriteRenderer.sprite = character.icon;
            spriteRenderer.color = Color.white;
        }
    }

    // =====================================================
    // DISABLE GHOST BEHAVIOUR
    // =====================================================

    private void DisableGhostBehaviour()
    {
        if (ghostObject == null)
            return;

        AttackUnit attackUnit =
            ghostObject.GetComponent<AttackUnit>();

        if (attackUnit != null)
            attackUnit.enabled = false;

        HealthManager healthManager =
            ghostObject.GetComponent<HealthManager>();

        if (healthManager != null)
            healthManager.enabled = false;

        Collider2D[] colliders =
            ghostObject.GetComponentsInChildren<Collider2D>(true);

        foreach (Collider2D collider in colliders)
        {
            if (collider != null)
                collider.enabled = false;
        }

        Graphic[] graphics =
            ghostObject.GetComponentsInChildren<Graphic>(true);

        foreach (Graphic graphic in graphics)
        {
            if (graphic != null)
                graphic.raycastTarget = false;
        }
    }

    // =====================================================
    // UPDATE GHOST
    // =====================================================

    private void UpdateGhost(Vector2 screenPosition)
    {
        if (ghostObject == null ||
            gridManager == null ||
            mainCamera == null)
        {
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        Plane gameplayPlane =
            new Plane(Vector3.forward, Vector3.zero);

        if (!gameplayPlane.Raycast(ray, out float distance))
        {
            SetInvalidPlacement();
            return;
        }

        Vector3 worldPosition = ray.GetPoint(distance);

        worldPosition.z = 0f;

        currentGridPosition =
            gridManager.WorldToGridPosition(worldPosition);

        if (!gridManager.IsInsideGrid(currentGridPosition))
        {
            SetInvalidPlacement();

            ghostObject.transform.position = worldPosition;
            ghostObject.transform.rotation = Quaternion.identity;

            return;
        }

        if (highlightManager != null)
            highlightManager.SetPlacementTile(currentGridPosition);

        ghostObject.transform.position =
            gridManager.GridToWorldPosition(currentGridPosition);

        ghostObject.transform.rotation = Quaternion.identity;

        validPlacement =
            !gridManager.IsCellOccupied(currentGridPosition);

        if (validPlacement)
        {
            // Play sound only when entering a different valid tile.
            if (!hasLastHoveredGridPosition ||
                currentGridPosition != lastHoveredGridPosition)
            {
                if (AudioFXManager.Instance != null)
                    AudioFXManager.Instance.PlayCardTileHover();

                lastHoveredGridPosition = currentGridPosition;
                hasLastHoveredGridPosition = true;
            }

            UpdateDragAbilityPreview();
        }
        else
        {
            ClearDragPreview();
        }
    }

    // =====================================================
    // INVALID PLACEMENT
    // =====================================================

    private void SetInvalidPlacement()
    {
        validPlacement = false;

        abilityPreviewTimer = 0f;

        if (highlightManager != null)
        {
            highlightManager.ClearPlacementTile();
            highlightManager.ClearDragAbilityPreview();
        }
    }

    // =====================================================
    // INITIALIZE UNIT PASSIVES
    // =====================================================

    private void InitializeUnitPassives(GameObject unit)
    {
        if (unit == null || character == null)
            return;

        PassiveManager passiveManager =
            unit.GetComponent<PassiveManager>();

        if (passiveManager == null)
        {
            Debug.LogWarning(
                $"[CardUI] PassiveManager missing on {unit.name}.",
                unit
            );

            return;
        }

        passiveManager.InitializePassives(
            character.GetPassives()
        );
    }

    // =====================================================
    // PLACE CARD
    // =====================================================

    private bool PlaceCard()
    {
        if (!validPlacement ||
            gridManager == null ||
            character == null ||
            character.prefabToSpawn == null)
        {
            ReturnCardToHand();
            return false;
        }

        if (encounterManager != null &&
            !encounterManager.IsPreparing())
        {
            ReturnCardToHand();
            return false;
        }

        Vector3 spawnPosition =
            gridManager.GridToWorldPosition(currentGridPosition);

        DestroyGhost();

        GameObject placedObject = Instantiate(
            character.prefabToSpawn,
            spawnPosition,
            Quaternion.identity
        );

        if (placedObject == null)
        {
            ReturnCardToHand();
            return false;
        }

        placedObject.name = character.characterName;

        SpriteRenderer placedSprite =
            placedObject.GetComponent<SpriteRenderer>();

        if (placedSprite == null)
        {
            placedSprite =
                placedObject.GetComponentInChildren<SpriteRenderer>(true);
        }

        if (placedSprite != null)
        {
            if (character.icon != null)
                placedSprite.sprite = character.icon;

            placedSprite.color = Color.white;
        }

        UnitData unitData =
            placedObject.GetComponent<UnitData>();

        if (unitData == null)
            unitData = placedObject.AddComponent<UnitData>();

        unitData.Initialize(character);

        InitializeUnitPassives(placedObject);

        HealthManager healthManager =
            placedObject.GetComponent<HealthManager>();

        if (healthManager == null)
        {
            Debug.LogError(
                "[CardUI] Missing HealthManager on " + character.characterName,
                placedObject
            );

            Destroy(placedObject);
            ReturnCardToHand();

            return false;
        }

        AttackUnit attackUnit =
            placedObject.GetComponent<AttackUnit>();

        if (attackUnit == null)
        {
            Debug.LogError(
                "[CardUI] Missing AttackUnit on " + character.characterName,
                placedObject
            );

            Destroy(placedObject);
            ReturnCardToHand();

            return false;
        }

        healthManager.Initialize(character);
        attackUnit.Initialize(character);

        if (character.isPlayerCharacter || character.team == Team.Player)
        {
            if (UpdateManager.Instance != null)
            {
                UpdateManager.Instance.RefreshPlayerUpgradesAfterInitialization(
                    unitData
                );
            }
            else
            {
                Debug.LogError(
                    "[CardUI] UpdateManager.Instance is NULL."
                );
            }
        }

        bool placed = gridManager.PlaceUnit(
            placedObject,
            currentGridPosition
        );

        if (!placed)
        {
            Debug.LogWarning(
                "[CardUI] Failed to place unit: " + character.characterName,
                this
            );

            Destroy(placedObject);
            ReturnCardToHand();

            return false;
        }

        if (cardManager != null)
        {
            cardManager.PlayCardPlacementParticle(
                placedObject.transform.position
            );
        }

        attackUnit.SetLogicalGridPosition(currentGridPosition);

        UpgradeableCombatUnit upgradeableCombatUnit =
            placedObject.GetComponent<UpgradeableCombatUnit>();

        if (upgradeableCombatUnit != null)
            upgradeableCombatUnit.RegisterAsRingUpgradeTarget();

        NextRoundButtonManager nextRoundButton =
            FindFirstObjectByType<NextRoundButtonManager>();

        if (nextRoundButton != null)
            nextRoundButton.EnableNextRoundButton();
        else
            Debug.LogWarning("[CardUI] NextRoundButtonManager not found.");

        OnUnitPlaced?.Invoke(placedObject);

        if (cardManager != null)
            cardManager.RemoveCard(this);

        Destroy(gameObject);

        return true;
    }

    public static event System.Action<GameObject> OnUnitPlaced;

    // =====================================================
    // RETURN CARD TO HAND
    // =====================================================

    private void ReturnCardToHand()
    {
        DestroyGhost();

        if (cardImage != null)
        {
            cardImage.color = Color.white;

            if (character != null && character.icon != null)
                cardImage.sprite = character.icon;

            cardImage.enabled = true;
        }

        transform.localScale = originalScale;

        if (cardManager != null)
        {
            cardManager.ReturnCardToHand(this);
        }
        else
        {
            transform.SetParent(originalParent, false);

            RectTransform rect = GetComponent<RectTransform>();

            if (rect != null)
                rect.anchoredPosition = originalAnchoredPosition;
        }
    }

    // =====================================================
    // DESTROY GHOST
    // =====================================================

    private void DestroyGhost()
    {
        ClearDragPreview();

        if (ghostObject == null)
            return;

        Destroy(ghostObject);

        ghostObject = null;
        ghostAttackUnit = null;
    }

    // =====================================================
    // GETTERS
    // =====================================================

    public CharacterSO GetCharacter()
    {
        return character;
    }

    public Team GetCharacterTeam()
    {
        return character == null ? Team.Ally : character.team;
    }

    public bool IsDragging()
    {
        return dragging;
    }

    public bool IsHovering()
    {
        return hovering;
    }

    public bool IsValidPlacement()
    {
        return validPlacement;
    }

    public Vector2Int GetCurrentGridPosition()
    {
        return currentGridPosition;
    }
}
