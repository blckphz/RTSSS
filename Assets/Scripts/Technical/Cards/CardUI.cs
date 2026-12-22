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

    // Local co-op: the player this card's unit belongs to (0 = player 1).
    private int ownerPlayer;

    public int GetOwnerPlayer() => ownerPlayer;
    public CharacterSO Character => character;

    // Places this card's unit on a tile without dragging (online: the
    // placement arrives from the network). True when placed.
    public bool PlaceAt(Vector2Int tile)
    {
        if (gridManager == null || character == null)
            return false;

        currentGridPosition = tile;
        validPlacement = gridManager.IsInsideGrid(tile) && !gridManager.IsCellOccupied(tile);

        if (!validPlacement)
            return false;

        bool placed = PlaceCard();

        if (placed && AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardPlacement();

        return placed;
    }

    // Co-op: each player's cards are tinted (cool for player 1, warm for
    // player 2). Alone the card is untinted, as before.
    private Color OwnerTint()
    {
        if (GameSession.Instance == null || !GameSession.Instance.IsCoop)
            return Color.white;

        return ownerPlayer == 0
            ? new Color(0.78f, 0.88f, 1f, 1f)
            : new Color(1f, 0.8f, 0.66f, 1f);
    }

    public void SetOwnerPlayer(int player)
    {
        ownerPlayer = Mathf.Clamp(player, 0, UpdateManager.MaxPlayers - 1);

        if (cardImage != null)
            cardImage.color = OwnerTint();
    }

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

    private void Awake()
    {
        if (cardImage == null)
            cardImage = GetComponent<Image>();

        if (cardImage == null)
            cardImage = GetComponentInChildren<Image>(true);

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

    public void Setup(CardManager manager, CharacterSO characterData)
    {
        cardManager = manager;
        character = characterData;

        if (character == null)
        {
            return;
        }

        if (cardImage == null)
            cardImage = GetComponent<Image>();

        if (cardImage == null)
            cardImage = GetComponentInChildren<Image>(true);

        if (cardImage != null)
        {
            cardImage.color = OwnerTint();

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

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;

        if (dragging || EscManager.isPaused)
            return;

        transform.localScale = originalScale * hoverScale;

        // On top of the other cards in the hand while hovered.
        hoverSiblingIndex = transform.GetSiblingIndex();
        transform.SetAsLastSibling();

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;

        if (dragging)
            return;

        transform.localScale = originalScale;
        RestoreHoverSibling();
    }

    private int hoverSiblingIndex = -1;

    private void RestoreHoverSibling()
    {
        if (hoverSiblingIndex < 0)
            return;

        if (transform.parent != null)
            transform.SetSiblingIndex(Mathf.Min(hoverSiblingIndex, transform.parent.childCount - 1));

        hoverSiblingIndex = -1;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanStartDrag())
            return;

        dragging = true;
        validPlacement = false;

        // The hand puts the cards back in order when the drag ends.
        hoverSiblingIndex = -1;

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

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;

        FollowMouse(eventData.position);

        UpdateGhost(eventData.position);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;

        dragging = false;

        ClearDragPreview();
        ResetAbilityPreviewCycle();

        hasLastHoveredGridPosition = false;

        bool successfullyPlaced = false;

        // Online: the placement goes through the host, so both PCs place
        // it at the same moment. The card waits in the hand meanwhile.
        if (validPlacement && CoopNet.Intercepts)
        {
            Vector2Int tile = currentGridPosition;
            ReturnCardToHand();
            validPlacement = false;

            if (cardManager != null)
                cardManager.OnCardDragEnded(true);

            CoopNet.SubmitCard(ownerPlayer, character, tile);
            dragPreviewAbility = null;
            return;
        }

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

    private bool CanStartDrag()
    {
        if (EscManager.isPaused)
            return false;

        // Co-op over a network: the other player's cards stay put.
        if (!LocalPlayers.CanControl(ownerPlayer))
            return false;

        // Co-op: only in this player's part of the round.
        if (!RoundManager.IsPlayersTurn(ownerPlayer))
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

    private void SaveCardPosition()
    {
        RectTransform rect = GetComponent<RectTransform>();

        if (rect != null)
            originalAnchoredPosition = rect.anchoredPosition;

        originalParent = transform.parent;
    }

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

    private void CreateGhost()
    {
        GameObject prefabToUse =
            ghostPrefab != null ? ghostPrefab : character.prefabToSpawn;

        if (prefabToUse == null)
        {
            return;
        }

        ghostObject = Instantiate(prefabToUse);

        ghostObject.name = character.characterName + "_Ghost";

        ApplyCharacterIconToGhost();

        DisableGhostBehaviour();

        ghostObject.SetActive(true);
    }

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
            return;
        }

        if (character.icon != null)
        {
            spriteRenderer.sprite = character.icon;
            spriteRenderer.color = Color.white;
        }
    }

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

    private void InitializeUnitPassives(GameObject unit)
    {
        if (unit == null || character == null)
            return;

        PassiveManager passiveManager =
            unit.GetComponent<PassiveManager>();

        if (passiveManager == null)
        {
            return;
        }

        passiveManager.InitializePassives(
            character.GetPassives()
        );
    }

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
            Destroy(placedObject);
            ReturnCardToHand();

            return false;
        }

        AttackUnit attackUnit =
            placedObject.GetComponent<AttackUnit>();

        if (attackUnit == null)
        {
            Destroy(placedObject);
            ReturnCardToHand();

            return false;
        }

        // Owner first: health and stats read that player's upgrades.
        attackUnit.SetOwnerPlayer(ownerPlayer);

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
        }

        bool placed = gridManager.PlaceUnit(
            placedObject,
            currentGridPosition
        );

        if (!placed)
        {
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

        OnUnitPlaced?.Invoke(placedObject);

        if (cardManager != null)
            cardManager.RemoveCard(this);

        Destroy(gameObject);

        return true;
    }

    public static event System.Action<GameObject> OnUnitPlaced;

    private void ReturnCardToHand()
    {
        DestroyGhost();

        if (cardImage != null)
        {
            cardImage.color = OwnerTint();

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

    private void DestroyGhost()
    {
        ClearDragPreview();

        if (ghostObject == null)
            return;

        Destroy(ghostObject);

        ghostObject = null;
        ghostAttackUnit = null;
    }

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
