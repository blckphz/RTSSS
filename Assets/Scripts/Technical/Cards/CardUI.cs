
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

    [Header("Hover")]
    [SerializeField] private float hoverScale = 1.15f;

    private CardManager cardManager;
    private Camera mainCamera;
    private GridManager gridManager;
    private GridHighlightManager highlightManager;
    private EncounterManager encounterManager;
    private Canvas canvas;

    private GameObject ghostObject;

    private Vector2 originalAnchoredPosition;
    private Transform originalParent;
    private Vector3 originalScale;

    private Vector2Int currentGridPosition;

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

        // PLAY CARD HOVER SOUND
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

        // PLAY CARD DRAG START SOUND
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardDragStart();

        if (cardManager != null)
            cardManager.OnCardDragStarted();

        SaveCardPosition();

        transform.localScale = originalScale * draggedScale;

        if (cardImage != null)
            cardImage.enabled = false;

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

        if (highlightManager != null)
            highlightManager.ClearPlacementTile();

        bool successfullyPlaced = false;

        if (validPlacement)
        {
            successfullyPlaced = PlaceCard();
        }
        else
        {
            ReturnCardToHand();
        }

        // PLAY SUCCESS OR CANCEL SOUND

        if (AudioFXManager.Instance != null)
        {
            if (successfullyPlaced)
            {
                AudioFXManager.Instance.PlayCardPlacement();
            }
            else
            {
                AudioFXManager.Instance.PlayCardDragCancel();
            }
        }

        if (cardManager != null)
            cardManager.OnCardDragEnded(!successfullyPlaced);

        validPlacement = false;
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
    }

    // =====================================================
    // INVALID PLACEMENT
    // =====================================================

    private void SetInvalidPlacement()
    {
        validPlacement = false;

        if (highlightManager != null)
            highlightManager.ClearPlacementTile();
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

        // CHARACTER SPRITE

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

        // UNIT DATA

        UnitData unitData =
            placedObject.GetComponent<UnitData>();

        if (unitData == null)
            unitData = placedObject.AddComponent<UnitData>();

        unitData.Initialize(character);

        // INITIALIZE PASSIVES

        InitializeUnitPassives(placedObject);

        // HEALTH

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

        // ATTACK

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

        // INITIALIZE COMPONENTS

        healthManager.Initialize(character);
        attackUnit.Initialize(character);

        // REGISTER PLAYER AND APPLY PURCHASED UPGRADES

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

        // GRID PLACEMENT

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

        // PLAY CARD PLACEMENT PARTICLES

        if (cardManager != null)
        {
            cardManager.PlayCardPlacementParticle(
                placedObject.transform.position
            );
        }

        attackUnit.SetLogicalGridPosition(currentGridPosition);

        // RING UPGRADE TARGET REGISTRATION

        UpgradeableCombatUnit upgradeableCombatUnit =
            placedObject.GetComponent<UpgradeableCombatUnit>();

        if (upgradeableCombatUnit != null)
            upgradeableCombatUnit.RegisterAsRingUpgradeTarget();

        // ENABLE NEXT ROUND BUTTON

        NextRoundButtonManager nextRoundButton =
            FindFirstObjectByType<NextRoundButtonManager>();

        if (nextRoundButton != null)
            nextRoundButton.EnableNextRoundButton();
        else
            Debug.LogWarning("[CardUI] NextRoundButtonManager not found.");

        // NOTIFY TUTORIAL AND OTHER SYSTEMS

        OnUnitPlaced?.Invoke(placedObject);

        // REMOVE CARD FROM HAND

        if (cardManager != null)
            cardManager.RemoveCard(this);

        Destroy(gameObject);

        return true;
    }

    // Raised after a card's unit was placed on the board.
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
        if (ghostObject == null)
            return;

        Destroy(ghostObject);

        ghostObject = null;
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
