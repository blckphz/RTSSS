using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }
    public static HoverInfoTrigger CurrentSelection { get; private set; }

    [Header("Click Raycast")]
    [SerializeField] private Camera clickCamera;
    [SerializeField] private LayerMask clickLayers = ~0;
    [SerializeField] private float raycastDistance = 1000f;

    [Header("Movement")]
    [SerializeField] private bool allowPlayerMovement = true;

    // Kept so the scene reference still works. Every other aim preview
    // in the scene (anything implementing IAbilityAimPreview) is found
    // automatically.
    [Header("Chain Lightning")]
    [SerializeField] private GridChainHighlight gridChainHighlight;

    private readonly List<IAbilityAimPreview> aimPreviews =
        new List<IAbilityAimPreview>();

    private CanvasInfoManager canvasInfoManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (clickCamera == null)
            clickCamera = Camera.main;

        canvasInfoManager = FindFirstObjectByType<CanvasInfoManager>();

        if (gridChainHighlight == null)
            gridChainHighlight = FindFirstObjectByType<GridChainHighlight>();

        FindAimPreviews();

        RoundManager.ActivePlayerChanged -= OnActivePlayerChanged;
        RoundManager.ActivePlayerChanged += OnActivePlayerChanged;
    }

    private void FindAimPreviews()
    {
        aimPreviews.Clear();

        if (gridChainHighlight != null)
            aimPreviews.Add(gridChainHighlight);

        MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(
            FindObjectsSortMode.None);

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IAbilityAimPreview preview &&
                !aimPreviews.Contains(preview))
            {
                aimPreviews.Add(preview);
            }
        }
    }

    private void EndAllAimPreviews()
    {
        for (int i = 0; i < aimPreviews.Count; i++)
        {
            IAbilityAimPreview preview = aimPreviews[i];

            // Destroyed previews compare equal to null through Unity.
            if (preview is Object unityObject && unityObject == null)
                continue;

            preview?.EndPreview();
        }
    }

    private void Update()
    {
        // Paused: units cannot be clicked, selected or targeted.
        if (EscManager.isPaused)
            return;

        CheckRightClick();
        CheckMouseClick();
        UpdateAimPreviews();
        UpdateAbilityPreview();
    }

    private void CheckRightClick()
    {
        if (Mouse.current == null ||
            !Mouse.current.rightButton.wasPressedThisFrame)
            return;

        if (HasSelectedAbility())
        {
            ClearSelectedAbility(true);
            return;
        }

        if (CurrentSelection != null)
            ClearSelection();
    }

    private void CheckMouseClick()
    {
        if (Mouse.current == null || clickCamera == null)
            return;

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        if (TryHandleAbilityUI())
            return;

        Ray ray = clickCamera.ScreenPointToRay(mousePosition);

        RaycastHit2D hit = Physics2D.GetRayIntersection(
            ray,
            raycastDistance,
            clickLayers
        );

        HoverInfoTrigger clickedTrigger = GetClickedTrigger(hit);

        if (HasSelectedAbility())
        {
            AbilitySO selectedAbility =
                canvasInfoManager != null
                    ? canvasInfoManager.GetSelectedAbility()
                    : null;

            if (clickedTrigger != null &&
                IsPlayerControlledUnit(clickedTrigger.gameObject))
            {
                if (selectedAbility != null &&
                    selectedAbility.HealsFriendlyTurrets)
                {
                    if (!TryUseFriendlyTurretHeal(
                            clickedTrigger.gameObject,
                            selectedAbility))
                    {
                    }

                    return;
                }

                // Abilities that are used on your own units (charging
                // a turret, healing an ally, ...) fire instead of
                // selecting the clicked unit.
                if (selectedAbility != null &&
                    selectedAbility.CanTargetFriendlyUnits)
                {
                    TryUseSelectedAbility(mousePosition, clickedTrigger);
                    return;
                }

                SelectObject(clickedTrigger);
                return;
            }

            TryUseSelectedAbility(mousePosition, clickedTrigger);
            return;
        }

        // Co-op: the waiting player's units show their info on hover only.
        if (clickedTrigger != null && IsWaitingPlayersUnit(clickedTrigger.gameObject))
            return;

        if (clickedTrigger != null)
        {
            SelectObject(clickedTrigger);
            return;
        }

        if (allowPlayerMovement && CurrentSelection != null)
        {
            if (TryMoveSelectedUnit(mousePosition))
                return;
        }

        ClearSelection();
    }

    private bool TryUseFriendlyTurretHeal(
        GameObject targetObject,
        AbilitySO ability)
    {
        if (targetObject == null || ability == null)
            return false;

        if (CurrentSelection == null)
        {
            return false;
        }

        AttackUnit attackUnit = CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
        {
            return false;
        }

        if (attackUnit.GetTeam() != Team.Player &&
            attackUnit.GetTeam() != Team.Ally)
        {
            return false;
        }

        UnitData unitData = attackUnit.GetUnitData();

        if (unitData == null)
        {
            return false;
        }

        if (!unitData.HasMeleeTurretHealUpgrade())
        {
            return false;
        }

        turretbehav turret = FindTurret(targetObject);

        if (turret == null)
        {
            return false;
        }

        HealthManager turretHealth = FindHealthManager(targetObject);

        if (turretHealth == null)
        {
            return false;
        }

        if (turretHealth.IsDead())
        {
            return false;
        }

        if (turretHealth.GetTeam() != attackUnit.GetTeam())
        {
            return false;
        }

        if (!attackUnit.IsAbilityReady(ability))
        {
            return false;
        }

        bool used = SendOrUseOnTarget(attackUnit, ability, targetObject);

        if (!used)
        {
            return false;
        }

        ClearSelectedAbility(false);

        return true;
    }

    private turretbehav FindTurret(GameObject target)
    {
        if (target == null)
            return null;

        turretbehav turret = target.GetComponent<turretbehav>();

        if (turret == null)
            turret = target.GetComponentInParent<turretbehav>();

        if (turret == null)
            turret = target.GetComponentInChildren<turretbehav>();

        return turret;
    }

    private HealthManager FindHealthManager(GameObject target)
    {
        if (target == null)
            return null;

        HealthManager health = target.GetComponent<HealthManager>();

        if (health == null)
            health = target.GetComponentInParent<HealthManager>();

        if (health == null)
            health = target.GetComponentInChildren<HealthManager>();

        return health;
    }

    private bool TryHandleAbilityUI()
    {
        if (canvasInfoManager == null)
            return false;

        if (!canvasInfoManager.TrySelectAbilityUnderMouse())
            return false;

        AbilitySO selectedAbility = canvasInfoManager.GetSelectedAbility();

        if (selectedAbility == null || CurrentSelection == null)
            return true;

        AttackUnit attackUnit = CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return true;

        Team team = attackUnit.GetTeam();

        if (team != Team.Player && team != Team.Ally)
            return true;

        if (CanvasJuiceManager.Instance != null &&
            CanvasJuiceManager.Instance.IsInspectMode())
        {
            CanvasJuiceManager.Instance.MoveCameraToAbilityPosition();
        }

        return true;
    }

    private HoverInfoTrigger GetClickedTrigger(RaycastHit2D hit)
    {
        if (hit.collider == null)
            return null;

        return hit.collider.GetComponentInParent<HoverInfoTrigger>();
    }

    // Shows the aim preview that belongs to the selected ability (for
    // example the chain lightning line) and hides all the others.
    private void UpdateAimPreviews()
    {
        if (aimPreviews.Count == 0)
            return;

        AbilitySO ability = null;
        AttackUnit attackUnit = null;

        if (CurrentSelection != null &&
            canvasInfoManager != null &&
            canvasInfoManager.HasSelectedAbility())
        {
            ability = canvasInfoManager.GetSelectedAbility();
            attackUnit = CurrentSelection.GetAttackUnit();
        }

        // Aim previews (like the thunder line) hide while any unit walks.
        bool canPreview =
            !UnitMoveBrain.IsAnyUnitMoving &&
            ability != null &&
            attackUnit != null &&
            (attackUnit.GetTeam() == Team.Player ||
             attackUnit.GetTeam() == Team.Ally) &&
            attackUnit.IsAbilityReady(ability);

        for (int i = 0; i < aimPreviews.Count; i++)
        {
            IAbilityAimPreview preview = aimPreviews[i];

            if (preview == null ||
                (preview is Object unityObject && unityObject == null))
            {
                continue;
            }

            if (canPreview && preview.CanPreview(ability))
                preview.BeginPreview(attackUnit.gameObject, ability);
            else
                preview.EndPreview();
        }
    }

    private void UpdateAbilityPreview()
    {
        if (canvasInfoManager == null ||
            CurrentSelection == null ||
            !canvasInfoManager.HasSelectedAbility())
            return;

        AbilitySO ability = canvasInfoManager.GetSelectedAbility();

        if (ability == null)
            return;

        AttackUnit attackUnit = CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return;

        Team team = attackUnit.GetTeam();

        if (team != Team.Player && team != Team.Ally)
            return;

        if (!attackUnit.IsAbilityReady(ability))
            return;

        UnitMoveBrain moveBrain = attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            return;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return;

        GridHighlightManager highlightManager =
            gridManager.GetHighlightManager();

        if (highlightManager == null)
            return;

        highlightManager.RefreshAbilityPreview();
    }

    public bool HasSelectedAbility()
    {
        return canvasInfoManager != null &&
               canvasInfoManager.HasSelectedAbility();
    }

    private void ClearSelectedAbility(bool returnCameraToUnit = true)
    {
        EndAllAimPreviews();

        if (canvasInfoManager != null)
            canvasInfoManager.ClearSelectedAbility();

        if (returnCameraToUnit &&
            CurrentSelection != null &&
            CanvasJuiceManager.Instance != null &&
            CanvasJuiceManager.Instance.IsInspectMode())
        {
            CanvasJuiceManager.Instance.MoveCameraToUnit(
                CurrentSelection.transform
            );
        }
    }

    private bool TryUseSelectedAbility(
        Vector2 mousePosition,
        HoverInfoTrigger clickedTrigger)
    {
        if (CurrentSelection == null || canvasInfoManager == null)
            return false;

        GameObject selectedObject = CurrentSelection.gameObject;

        if (!IsPlayerControlledUnit(selectedObject))
            return false;

        AbilitySO ability = canvasInfoManager.GetSelectedAbility();

        if (ability == null)
            return false;

        AttackUnit attackUnit = CurrentSelection.GetAttackUnit();

        if (attackUnit == null || !attackUnit.IsAbilityReady(ability))
            return false;

        UnitMoveBrain moveBrain = attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            return false;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return false;

        if (ability.TileTargeting == AbilitySO.ClickTileTargeting.AlwaysTile)
        {
            Vector2Int clickedTile =
                ScreenToGridPosition(mousePosition, gridManager);

            if (!gridManager.IsInsideGrid(clickedTile))
                return false;

            List<Vector2Int> tileRange =
                ability.GetRangeTiles(gridManager, selectedObject);

            if (tileRange == null ||
                !tileRange.Contains(clickedTile))
                return false;

            return UseCheckedTileAbility(
                attackUnit,
                ability,
                clickedTile
            );
        }

        if (clickedTrigger != null)
        {
            GameObject targetObject = clickedTrigger.gameObject;

            if (targetObject == null)
                return false;

            AttackUnit targetUnit =
                targetObject.GetComponent<AttackUnit>();

            if (targetUnit == null)
                targetUnit = targetObject.GetComponentInParent<AttackUnit>();

            if (targetUnit == null)
            {
                return false;
            }

            if (ability.RequiresTargetInRangeTiles)
            {
                List<Vector2Int> rangeTiles =
                    ability.GetRangeTiles(gridManager, selectedObject);

                if (rangeTiles == null ||
                    !IsAnyTargetFootprintTileInRange(
                        gridManager,
                        targetUnit.gameObject,
                        rangeTiles))
                {
                    return false;
                }
            }

            if (!ability.CanHit(
                    gridManager,
                    selectedObject,
                    targetUnit.gameObject))
            {
                return false;
            }

            return UseNormalAbility(
                attackUnit,
                ability,
                targetUnit.gameObject,
                gridManager
            );
        }

        Vector2Int targetTileFromMouse =
            ScreenToGridPosition(mousePosition, gridManager);

        if (!gridManager.IsInsideGrid(targetTileFromMouse))
            return false;

        List<Vector2Int> abilityTiles =
            ability.GetRangeTiles(gridManager, selectedObject);

        if (abilityTiles == null ||
            !abilityTiles.Contains(targetTileFromMouse))
            return false;

        if (ability.TileTargeting == AbilitySO.ClickTileTargeting.EmptyTileOnly)
        {
            return UseTileAbility(
                attackUnit,
                ability,
                targetTileFromMouse
            );
        }

        return false;
    }

    private bool IsAnyTargetFootprintTileInRange(
        GridManager gridManager,
        GameObject targetObject,
        List<Vector2Int> rangeTiles)
    {
        if (gridManager == null ||
            targetObject == null ||
            rangeTiles == null)
            return false;

        AttackUnit targetUnit = targetObject.GetComponent<AttackUnit>();

        if (targetUnit == null)
            targetUnit = targetObject.GetComponentInParent<AttackUnit>();

        if (targetUnit == null)
            return false;

        Vector2Int anchor = targetUnit.GetLogicalGridPosition();

        CharacterSO character = targetUnit.GetCharacterData();

        int footprintSize = character != null
            ? Mathf.Max(1, character.GetFootprintSize())
            : Mathf.Max(
                1,
                gridManager.GetUnitFootprintSize(targetUnit.gameObject)
            );

        int minOffset = -(footprintSize / 2);

        for (int x = 0; x < footprintSize; x++)
        {
            for (int y = 0; y < footprintSize; y++)
            {
                Vector2Int tile = anchor + new Vector2Int(
                    minOffset + x,
                    minOffset + y
                );

                if (!gridManager.IsInsideGrid(tile))
                    continue;

                if (rangeTiles.Contains(tile))
                    return true;
            }
        }

        return false;
    }

    // Fires a tile ability on the tile (bombs).
    private bool UseTileAbility(
        AttackUnit attackUnit,
        AbilitySO ability,
        Vector2Int targetTile)
    {
        bool used = SendOrUseAtTile(attackUnit, ability, targetTile);

        if (!used)
            return false;

        ClearSelectedAbility(false);
        return true;
    }

    // Online the ability goes through the host (both PCs, same order).
    private static bool SendOrUseAtTile(AttackUnit attackUnit, AbilitySO ability, Vector2Int targetTile)
    {
        if (!CoopNet.Intercepts)
            return attackUnit.AttackAtTile(targetTile, ability);

        CoopNet.SubmitAbility(attackUnit, ability, targetTile, false);
        return true;
    }

    private static bool SendOrUseOnTarget(AttackUnit attackUnit, AbilitySO ability, GameObject targetObject)
    {
        if (!CoopNet.Intercepts)
            return attackUnit.PlayerAttack(targetObject, ability);

        AttackUnit target = targetObject.GetComponentInParent<AttackUnit>();

        // Only units can be named the same way on both PCs.
        if (target == null)
            return attackUnit.PlayerAttack(targetObject, ability);

        CoopNet.SubmitAbility(attackUnit, ability, target.GetCurrentGridPosition(), true);
        return true;
    }

    // Fires a tile ability after its CanHitTile accepts the tile
    // (bear traps).
    private bool UseCheckedTileAbility(
        AttackUnit attackUnit,
        AbilitySO ability,
        Vector2Int targetTile)
    {
        if (attackUnit == null || ability == null)
            return false;

        UnitMoveBrain moveBrain =
            attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            return false;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return false;

        if (!ability.CanHitTile(
                gridManager,
                attackUnit.gameObject,
                targetTile))
            return false;

        bool used = SendOrUseAtTile(attackUnit, ability, targetTile);

        if (!used)
            return false;

        ClearSelectedAbility(false);
        return true;
    }

    private bool UseNormalAbility(
        AttackUnit attackUnit,
        AbilitySO ability,
        GameObject targetObject,
        GridManager gridManager)
    {
        if (attackUnit == null ||
            ability == null ||
            targetObject == null ||
            gridManager == null)
            return false;

        bool used = SendOrUseOnTarget(attackUnit, ability, targetObject);

        if (!used)
            return false;

        ClearSelectedAbility(false);
        return true;
    }

    private Vector2Int ScreenToGridPosition(
        Vector2 screenPosition,
        GridManager gridManager)
    {
        Vector3 worldPosition = clickCamera.ScreenToWorldPoint(
            new Vector3(
                screenPosition.x,
                screenPosition.y,
                Mathf.Abs(clickCamera.transform.position.z)
            )
        );

        return gridManager.WorldToGridPosition(worldPosition);
    }

    private static bool IsWaitingPlayersUnit(GameObject unit)
    {
        if (unit == null)
            return false;

        AttackUnit attackUnit = unit.GetComponentInParent<AttackUnit>();

        return RoundManager.IsWaitingPlayersUnit(attackUnit);
    }

    // The turn changed: a selected unit of the now waiting player lets go.
    private void OnActivePlayerChanged(int player)
    {
        if (CurrentSelection != null && IsWaitingPlayersUnit(CurrentSelection.gameObject))
            ClearSelection();
    }

    private void OnDestroy()
    {
        RoundManager.ActivePlayerChanged -= OnActivePlayerChanged;
    }

    private bool IsPlayerControlledUnit(GameObject unit)
    {
        if (unit == null)
            return false;

        AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

        if (attackUnit == null)
            attackUnit = unit.GetComponentInParent<AttackUnit>();

        if (attackUnit == null)
            return false;

        Team team = attackUnit.GetTeam();

        // Co-op over a network: only this machine's player's units.
        // Co-op: only in that player's part of the round.
        return (team == Team.Player || team == Team.Ally) &&
               LocalPlayers.CanControl(attackUnit.GetOwnerPlayer()) &&
               RoundManager.IsPlayersTurn(attackUnit.GetOwnerPlayer());
    }

    private bool TryMoveSelectedUnit(Vector2 mousePosition)
    {
        if (CurrentSelection == null)
            return false;

        GameObject selectedObject = CurrentSelection.gameObject;

        if (!IsPlayerControlledUnit(selectedObject))
            return false;

        AttackUnit attackUnit = CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return false;

        UnitMoveBrain moveBrain = attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            return false;

        if (moveBrain.IsMoving())
            return true;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return false;

        Vector2Int destination =
            ScreenToGridPosition(mousePosition, gridManager);

        Vector2Int currentPosition =
            gridManager.WorldToGridPosition(attackUnit.transform.position);

        if (destination == currentPosition)
            return false;

        if (!gridManager.IsInsideGrid(destination))
            return false;

        GridHighlightManager highlightManager =
            gridManager.GetHighlightManager();

        if (highlightManager == null)
            return false;

        if (!highlightManager.IsMovementCell(destination))
            return false;

        if (gridManager.IsCellOccupied(destination))
            return false;

        int moveRange = moveBrain.GetMoveRange();

        int distance = gridManager.GetDistance(
            currentPosition,
            destination
        );

        if (distance > moveRange)
            return false;

        // Online: the move goes through the host (both PCs, same order).
        if (CoopNet.Intercepts)
        {
            CoopNet.SubmitMove(attackUnit.GetCurrentGridPosition(), destination);
            return true;
        }

        return moveBrain.TryMoveTo(destination);
    }

    public static void SelectObject(HoverInfoTrigger trigger)
    {
        if (trigger == null || CurrentSelection == trigger)
            return;

        if (CurrentSelection != null)
        {
            HoverInfoTrigger previousSelection = CurrentSelection;

            previousSelection.SetSelected(false, false);
            ClearMovementRange(previousSelection);
        }

        CurrentSelection = trigger;

        trigger.SetSelected(true);
        ShowMovementRange(trigger);

        if (CanvasJuiceManager.Instance != null)
        {
            CanvasJuiceManager.Instance.ShowUnitInfo(
                trigger.transform
            );
        }
    }

    public static void ClearSelection()
    {
        if (CurrentSelection == null)
            return;

        HoverInfoTrigger previousSelection = CurrentSelection;

        previousSelection.SetSelected(false, true);
        ClearMovementRange(previousSelection);

        CurrentSelection = null;

        if (Instance != null)
        {
            Instance.EndAllAimPreviews();

            if (Instance.canvasInfoManager != null)
                Instance.canvasInfoManager.ClearInfo();
        }

        if (CanvasJuiceManager.Instance != null)
            CanvasJuiceManager.Instance.HideHoverInfo();
    }

    public static void ClearSelection(HoverInfoTrigger trigger)
    {
        if (trigger != null && CurrentSelection == trigger)
            ClearSelection();
    }

    private static void ShowMovementRange(HoverInfoTrigger trigger)
    {
        if (trigger == null)
            return;

        AttackUnit attackUnit = trigger.GetAttackUnit();

        if (attackUnit == null || attackUnit.GetTeam() == Team.Enemy)
            return;

        UnitMoveBrain moveBrain = attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null || !moveBrain.CanMoveThisTurn())
            return;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return;

        GridHighlightManager highlightManager =
            gridManager.GetHighlightManager();

        if (highlightManager == null)
            return;

        Vector2Int position =
            gridManager.WorldToGridPosition(trigger.transform.position);

        int moveRange = moveBrain.GetMoveRange();

        highlightManager.ShowMovementRange(
            position,
            moveRange,
            trigger.gameObject
        );
    }

    private static void ClearMovementRange(HoverInfoTrigger trigger)
    {
        if (trigger == null)
            return;

        AttackUnit attackUnit = trigger.GetAttackUnit();

        if (attackUnit == null)
            return;

        UnitMoveBrain moveBrain = attackUnit.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            return;

        GridManager gridManager = moveBrain.GetGridManager();

        if (gridManager == null)
            return;

        GridHighlightManager highlightManager =
            gridManager.GetHighlightManager();

        if (highlightManager != null)
            highlightManager.ClearMovementRange();
    }
}
