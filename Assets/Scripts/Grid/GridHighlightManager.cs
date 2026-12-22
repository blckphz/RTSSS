using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Draws everything on the floor tiles: movement range, ability range,
// targets in range (outline + pulse), the bomb impact preview, the
// placement tile, card drag previews and explosion flashes. Each kind
// is a set of cells; RefreshTile decides what one tile shows.
public class GridHighlightManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private GridHighlightBrain brain;

    [Header("Refresh")]
    [SerializeField] private bool refreshGridOnEnable = true;

    [Header("Movement")]
    [SerializeField] private Color movementRangeColor = Color.cyan;
    [SerializeField, Range(0f, 1f)]
    private float movementRangeAlpha = 0.35f;

    [Header("Enemy Hover")]
    [SerializeField] private Color enemyHoverColor = Color.red;
    [SerializeField] private bool enableEnemyHoverShader = true;
    [SerializeField] private string enemyHoverObjectName = "HoverShaderSprite";

    [Header("Heal Hover")]
    [SerializeField] private Color healHoverColor = Color.green;
    [SerializeField] private bool enableHealHoverShader = true;
    [SerializeField] private string healHoverObjectName = "HoverShaderSprite";

    [Header("Target Pulse")]
    [SerializeField] private bool enableTargetPulse = true;
    [SerializeField, Range(0f, 0.25f)]
    private float targetPulseAmount = 0.06f;
    [SerializeField, Min(0.01f)]
    private float targetPulseSpeed = 5f;
    [SerializeField, Min(0.01f)]
    private float targetPulseSmoothSpeed = 12f;

    [Header("Explosion")]
    [SerializeField, Min(0.01f)]
    private float explosionPulseDuration = 0.12f;

    [Header("Bomb Explosion Preview")]
    [SerializeField]
    private Color bombPreviewColor = new Color(0.45f, 0.015f, 0.015f, 1f);

    [SerializeField, Range(0f, 1f)]
    private float bombPreviewMinAlpha = 0.02f;

    [SerializeField, Range(0f, 1f)]
    private float bombPreviewMaxAlpha = 1f;

    [SerializeField, Min(0.01f)]
    private float bombPreviewRippleSpeed = 3f;

    [SerializeField, Min(0.01f)]
    private float bombPreviewRippleFrequency = 2.5f;

    private bool playerHighlightsDisabled;
    private bool suppressMovementHighlight;

    // While any unit (player or enemy) is walking, the grid stops
    // drawing ability ranges, bomb previews, target outlines and
    // pulses, drag previews and the movement range. The underlying
    // state is kept, so everything comes back as it was once the last
    // unit has finished moving.
    private bool combatVisualsHiddenWhileMoving;

    private readonly Dictionary<Vector2Int, GridHighlightVisuals> tileVisuals =
        new Dictionary<Vector2Int, GridHighlightVisuals>(256);

    private readonly HashSet<Vector2Int> abilityCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> movementCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> explosionCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> bombPreviewCells = new HashSet<Vector2Int>();
    private readonly HashSet<Vector2Int> dragPreviewCells = new HashSet<Vector2Int>();

    private readonly HashSet<HoverInfoTrigger> activeAbilityOutlines = new HashSet<HoverInfoTrigger>();

    private readonly Dictionary<GameObject, AttackUnit> unitComponentCache =
        new Dictionary<GameObject, AttackUnit>(32);

    private readonly Dictionary<Transform, Vector3> targetOriginalScales =
        new Dictionary<Transform, Vector3>(16);

    private readonly HashSet<Transform> activeTargetPulseTransforms = new HashSet<Transform>();

    private readonly Dictionary<Vector2Int, int> explosionFlashIds = new Dictionary<Vector2Int, int>();

    private readonly List<Vector2Int> tempCellList = new List<Vector2Int>(64);
    private readonly List<Vector2Int> tempPreviewTiles = new List<Vector2Int>(32);
    private readonly List<Transform> tempTargetTransformList = new List<Transform>(16);

    private bool dragPreviewIsHeal;

    private Vector2Int placementPosition;
    private bool hasPlacementPosition;

    private GameObject currentRangeUser;
    private AttackUnit currentRangeUserUnit;

    private AbilitySO currentAbility;
    private bool currentAbilityIsHeal;

    private Vector2Int lastShotgunDirection;
    private bool hasLastShotgunDirection;

    private Vector2Int fullRangeUserTile;
    private bool hasFullRangeUserTile;
    private float nextFullRangeRefresh;

    private Vector2Int lastBombPreviewCenter;
    private bool hasBombPreviewCenter;
    private float bombPreviewRadius = 1f;

    // ---------------------------------------------------------------
    // Lifetime

    private void Awake()
    {
        FindReferences();
    }

    private void Start()
    {
        RefreshGrid();
    }

    private void OnEnable()
    {
        UnitMoveBrain.OnMovementStarted += HandleAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished += HandleAnyUnitMovementFinished;
        combatVisualsHiddenWhileMoving = UnitMoveBrain.IsAnyUnitMoving;

        FindReferences();

        if (gridManager != null)
            gridManager.OnGridChanged += HandleGridChanged;

        if (refreshGridOnEnable)
            StartCoroutine(RefreshGridDelayed());
    }

    private void OnDisable()
    {
        UnitMoveBrain.OnMovementStarted -= HandleAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished -= HandleAnyUnitMovementFinished;

        if (gridManager != null)
            gridManager.OnGridChanged -= HandleGridChanged;
    }

    // The grid was rebuilt (new size or shape, the tide): every floor
    // tile is new. The old ones are only destroyed at the end of the
    // frame, so without this, highlights shown in the same frame went
    // onto tiles that were about to disappear.
    private void HandleGridChanged()
    {
        RefreshGrid();
    }

    private IEnumerator RefreshGridDelayed()
    {
        yield return null;
        RefreshGrid();
    }

    private void Update()
    {
        // Nothing combat-related is drawn while a unit walks.
        if (combatVisualsHiddenWhileMoving)
            return;

        RefreshAbilityPreview();
        RefreshBombExplosionPreview();
        UpdateTargetPulse();
    }

    private void FindReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (brain == null)
            brain = FindFirstObjectByType<GridHighlightBrain>();
    }

    public bool AreCombatVisualsHiddenWhileMoving() => combatVisualsHiddenWhileMoving;

    private void HandleAnyUnitMovementStarted(UnitMoveBrain movingUnit)
    {
        if (combatVisualsHiddenWhileMoving)
            return;

        combatVisualsHiddenWhileMoving = true;

        ClearTargetVisuals();
        RefreshAllVisibleCells();
    }

    private void HandleAnyUnitMovementFinished(UnitMoveBrain movingUnit)
    {
        if (!combatVisualsHiddenWhileMoving || UnitMoveBrain.IsAnyUnitMoving)
            return;

        combatVisualsHiddenWhileMoving = false;

        RefreshAllVisibleCells();
        RefreshCells(dragPreviewCells);
    }

    // ---------------------------------------------------------------
    // Player highlights on / off

    public void SetPlayerHighlightsDisabled(bool disabled)
    {
        if (playerHighlightsDisabled == disabled)
            return;

        playerHighlightsDisabled = disabled;

        if (disabled)
            ClearPlayerHighlights();
        else
            RefreshAllVisibleCells();
    }

    public bool ArePlayerHighlightsDisabled() => playerHighlightsDisabled;

    private bool IsPlayerUnit(GameObject unit)
    {
        AttackUnit attackUnit = GetCachedAttackUnit(unit);

        if (attackUnit == null)
            return false;

        Team team = attackUnit.GetTeam();
        return team == Team.Player || team == Team.Ally;
    }

    // Player highlights are off and the shown range belongs to a player.
    private bool HiddenForPlayer() => playerHighlightsDisabled && IsPlayerUnit(currentRangeUser);

    private void ClearPlayerHighlights()
    {
        ClearBombExplosionPreview();
        ClearMovementRange();
        ClearAbilityRange();
        ClearPlacementTile();
        ClearTargetVisuals();
        ResetAllVisuals();

        currentRangeUser = null;
        currentRangeUserUnit = null;
        currentAbility = null;
        currentAbilityIsHeal = false;
        suppressMovementHighlight = false;

        ResetShotgunDirection();
        ClearDragAbilityPreview();
    }

    // ---------------------------------------------------------------
    // Tiles

    public void RefreshGrid()
    {
        FindReferences();

        if (gridManager == null)
            return;

        tileVisuals.Clear();
        unitComponentCache.Clear();

        for (int x = gridManager.GetMinX(); x <= gridManager.GetMaxX(); x++)
        {
            for (int y = gridManager.GetMinY(); y <= gridManager.GetMaxY(); y++)
                CacheTile(new Vector2Int(x, y));
        }

        RefreshAllVisibleCells();
    }

    private GridHighlightVisuals CacheTile(Vector2Int position)
    {
        if (gridManager == null)
            return null;

        if (tileVisuals.TryGetValue(position, out GridHighlightVisuals existing))
        {
            if (existing != null)
                return existing;

            tileVisuals.Remove(position);
        }

        GameObject tile = gridManager.GetFloorTile(position);

        if (tile == null)
            return null;

        if (!tile.TryGetComponent(out GridHighlightVisuals visuals))
            visuals = tile.AddComponent<GridHighlightVisuals>();

        visuals.Initialize(tile);
        tileVisuals[position] = visuals;

        return visuals;
    }

    private void ResetAllVisuals()
    {
        foreach (GridHighlightVisuals visual in tileVisuals.Values)
        {
            if (visual != null)
                visual.Reset();
        }
    }

    private void RefreshAllVisibleCells()
    {
        ResetAllVisuals();

        if (playerHighlightsDisabled)
            return;

        if (combatVisualsHiddenWhileMoving)
        {
            ClearTargetVisuals();
            return;
        }

        RefreshCells(movementCells);
        RefreshCells(abilityCells);
        RefreshCells(bombPreviewCells);

        if (hasPlacementPosition)
            RefreshTile(placementPosition);

        RefreshAllTargetHovers();
    }

    private void RefreshCells(IEnumerable<Vector2Int> cells)
    {
        foreach (Vector2Int position in cells)
            RefreshTile(position);
    }

    // Empties a set and redraws the tiles it had.
    private void ClearCells(HashSet<Vector2Int> cells)
    {
        if (cells.Count == 0)
            return;

        tempCellList.Clear();
        tempCellList.AddRange(cells);
        cells.Clear();

        RefreshCells(tempCellList);
        tempCellList.Clear();
    }

    // Fills a set with the board tiles of "positions" and redraws what
    // changed (or, with refreshAll, every old and new tile).
    private void SetCells(HashSet<Vector2Int> cells, List<Vector2Int> positions, bool refreshAll)
    {
        tempCellList.Clear();
        tempCellList.AddRange(cells);
        cells.Clear();

        if (positions != null)
        {
            foreach (Vector2Int position in positions)
            {
                if (gridManager != null && gridManager.IsInsideGrid(position))
                    cells.Add(position);
            }
        }

        foreach (Vector2Int old in tempCellList)
        {
            if (refreshAll || !cells.Contains(old))
                RefreshTile(old);
        }

        foreach (Vector2Int position in cells)
        {
            if (refreshAll || !tempCellList.Contains(position))
                RefreshTile(position);
        }

        tempCellList.Clear();
    }

    // What one tile shows. Order matters: explosion flash, placement,
    // card drag preview, bomb preview, ability range, movement.
    private void RefreshTile(Vector2Int position)
    {
        GridHighlightVisuals visual = CacheTile(position);

        if (visual == null || explosionCells.Contains(position))
            return;

        if (HiddenForPlayer() || combatVisualsHiddenWhileMoving)
        {
            visual.Reset();
            return;
        }

        if (hasPlacementPosition && placementPosition == position)
        {
            visual.ShowPlacement();
        }
        else if (dragPreviewCells.Contains(position))
        {
            if (dragPreviewIsHeal)
                visual.ShowHeal();
            else
                visual.ShowAbility();
        }
        else if (bombPreviewCells.Contains(position))
        {
            // Bomb preview before ability cells, so explosion tiles
            // ripple even where they overlap the range.
            float distance = Vector2Int.Distance(position, lastBombPreviewCenter);

            visual.ShowBombPreview(
                bombPreviewColor,
                bombPreviewMinAlpha,
                bombPreviewMaxAlpha,
                Mathf.Clamp01(distance / Mathf.Max(1f, bombPreviewRadius)),
                bombPreviewRippleSpeed,
                bombPreviewRippleFrequency);
        }
        else if (abilityCells.Contains(position))
        {
            if (!IsValidAbilityTarget(gridManager.GetUnitAt(position)))
                visual.ShowAbility();
            else if (currentAbilityIsHeal)
                visual.ShowHeal();
            else
                visual.ShowEnemy();
        }
        else if (!suppressMovementHighlight && movementCells.Contains(position))
        {
            visual.ShowMovement(movementRangeColor, movementRangeAlpha);
        }
        else
        {
            visual.Reset();
        }
    }

    // ---------------------------------------------------------------
    // Movement range

    public void ShowMovementRange(Vector2Int centerPosition, int range, GameObject user = null)
    {
        FindReferences();

        if (brain == null ||
            suppressMovementHighlight ||
            (playerHighlightsDisabled && IsPlayerUnit(user)))
        {
            return;
        }

        brain.ShowMovementRange(centerPosition, range, user);
    }

    public void ShowMovementTiles(List<Vector2Int> cells, GameObject user = null)
    {
        if (suppressMovementHighlight)
            return;

        if (playerHighlightsDisabled && IsPlayerUnit(user))
        {
            ClearMovementRange();
            return;
        }

        SetCurrentRangeUser(user);
        SetCells(movementCells, cells, false);
    }

    public void ClearMovementRange()
    {
        ClearCells(movementCells);
    }

    public bool IsMovementCell(Vector2Int position) => movementCells.Contains(position);

    public bool HasMovementRange() => movementCells.Count > 0;

    public void DisableMovementRangeImmediately(string reason)
    {
        suppressMovementHighlight = true;
        ClearMovementRange();
    }

    public void EnableMovementRangeHighlights(string reason)
    {
        suppressMovementHighlight = false;
        RefreshCells(movementCells);
    }

    public void SetMovementHighlightSuppressed(bool suppressed)
    {
        if (suppressMovementHighlight == suppressed)
            return;

        suppressMovementHighlight = suppressed;
        RefreshCells(movementCells);
    }

    public bool IsMovementHighlightSuppressed() => suppressMovementHighlight;

    public void DisableMovementVisualsForBomb()
    {
        DisableMovementRangeImmediately("Bomb spawned");
    }

    // ---------------------------------------------------------------
    // Ability range

    public void ShowAbilityTiles(List<Vector2Int> positions, GameObject user = null)
    {
        ShowAbilityTiles(positions, user, false);
    }

    public void ShowHealTiles(List<Vector2Int> positions, GameObject user = null)
    {
        ShowAbilityTiles(positions, user, true);
    }

    public void ShowAbilityTiles(List<Vector2Int> positions, GameObject user, bool isHealAbility)
    {
        ClearAbilityRange();

        if (playerHighlightsDisabled && IsPlayerUnit(user))
            return;

        currentAbilityIsHeal = isHealAbility;

        SetCurrentRangeUser(user);
        SetMovementHighlightSuppressed(true);
        SetCells(abilityCells, positions, true);

        RefreshAllTargetHovers();
        ResetShotgunDirection();
    }

    public void ShowAbilityCell(Vector2Int position)
    {
        if (HiddenForPlayer() || gridManager == null || !gridManager.IsInsideGrid(position))
            return;

        SetMovementHighlightSuppressed(true);
        abilityCells.Add(position);

        RefreshTile(position);
        RefreshTargetHoverForTile(position);
    }

    public void ClearAbilityRange()
    {
        ClearBombExplosionPreview();
        ClearTargetVisuals();

        currentAbility = null;
        currentAbilityIsHeal = false;

        ResetShotgunDirection();
        ClearCells(abilityCells);
        SetMovementHighlightSuppressed(false);
    }

    public bool IsAbilityCell(Vector2Int position) => abilityCells.Contains(position);

    // Directional abilities (shotgun...): the player's follow the mouse,
    // anyone else's show their whole range.
    public void RefreshAbilityPreview()
    {
        if (combatVisualsHiddenWhileMoving || HiddenForPlayer())
            return;

        if (currentAbility == null || currentRangeUser == null || gridManager == null ||
            !currentAbility.IsDirectional)
        {
            return;
        }

        if (!IsPlayerUnit(currentRangeUser))
        {
            RefreshFullRangePreview();
            return;
        }

        Vector2Int newDirection = GetCurrentMouseDirection();

        if (hasLastShotgunDirection && newDirection == lastShotgunDirection)
            return;

        lastShotgunDirection = newDirection;
        hasLastShotgunDirection = true;

        SetCells(abilityCells, currentAbility.GetHitboxTiles(gridManager, currentRangeUser), true);
        RefreshAllTargetHovers();
    }

    private void RefreshFullRangePreview()
    {
        // Runs every frame while an enemy's directional range is shown.
        // Only rebuild it when the unit moved, or a few times a second
        // to catch range changes from statuses.
        Vector2Int userTile = gridManager.WorldToGridPosition(currentRangeUser.transform.position);

        if (hasFullRangeUserTile &&
            userTile == fullRangeUserTile &&
            Time.unscaledTime < nextFullRangeRefresh)
        {
            return;
        }

        hasFullRangeUserTile = true;
        fullRangeUserTile = userTile;
        nextFullRangeRefresh = Time.unscaledTime + 0.25f;

        List<Vector2Int> rangeTiles = currentAbility.GetRangeTiles(gridManager, currentRangeUser);

        if (rangeTiles == null)
            return;

        bool sameCells = rangeTiles.Count == abilityCells.Count;

        for (int i = 0; sameCells && i < rangeTiles.Count; i++)
            sameCells = abilityCells.Contains(rangeTiles[i]);

        if (sameCells)
            return;

        SetCells(abilityCells, rangeTiles, true);
        RefreshAllTargetHovers();

        hasLastShotgunDirection = false;
        lastShotgunDirection = Vector2Int.zero;
    }

    private bool TryGetMouseTile(out Vector2Int tile)
    {
        tile = Vector2Int.zero;
        Camera cam = Camera.main;

        if (cam == null || Mouse.current == null || gridManager == null)
            return false;

        Vector2 mouse = Mouse.current.position.ReadValue();

        Vector3 world = cam.ScreenToWorldPoint(
            new Vector3(mouse.x, mouse.y, Mathf.Abs(cam.transform.position.z)));

        tile = gridManager.WorldToGridPosition(world);
        return true;
    }

    private Vector2Int GetCurrentMouseDirection()
    {
        if (currentRangeUser == null || !TryGetMouseTile(out Vector2Int mouseTile))
            return Vector2Int.up;

        Vector2Int difference =
            mouseTile - gridManager.WorldToGridPosition(currentRangeUser.transform.position);

        if (difference == Vector2Int.zero)
            return Vector2Int.up;

        if (Mathf.Abs(difference.x) > Mathf.Abs(difference.y))
            return difference.x > 0 ? Vector2Int.right : Vector2Int.left;

        return difference.y > 0 ? Vector2Int.up : Vector2Int.down;
    }

    private void ResetShotgunDirection()
    {
        hasLastShotgunDirection = false;
        lastShotgunDirection = Vector2Int.zero;
        hasFullRangeUserTile = false;
    }

    // ---------------------------------------------------------------
    // Impact preview: any ability that answers
    // AbilitySO.TryGetImpactPreview gets it under the mouse.

    private void RefreshBombExplosionPreview()
    {
        if (currentAbility == null ||
            currentRangeUser == null ||
            HiddenForPlayer() ||
            !TryGetMouseTile(out Vector2Int mouseTile) ||
            !abilityCells.Contains(mouseTile))
        {
            ClearBombExplosionPreview();
            return;
        }

        if (hasBombPreviewCenter && lastBombPreviewCenter == mouseTile)
            return;

        ShowBombExplosionPreview(mouseTile);
    }

    private void ShowBombExplosionPreview(Vector2Int centerPosition)
    {
        ClearBombExplosionPreview();

        if (currentAbility == null || currentRangeUser == null || gridManager == null)
            return;

        tempPreviewTiles.Clear();

        bool hasPreview = currentAbility.TryGetImpactPreview(
            gridManager,
            currentRangeUser,
            centerPosition,
            tempPreviewTiles,
            out float radius);

        // Remember the tile either way. Without this, abilities with no
        // impact preview redid this whole check every frame while the
        // mouse rested inside their range.
        lastBombPreviewCenter = centerPosition;
        hasBombPreviewCenter = true;

        if (hasPreview)
        {
            bombPreviewCells.UnionWith(tempPreviewTiles);
            bombPreviewRadius = radius;
            RefreshCells(bombPreviewCells);
        }

        tempPreviewTiles.Clear();
    }

    private void ClearBombExplosionPreview()
    {
        hasBombPreviewCenter = false;
        ClearCells(bombPreviewCells);
    }

    // ---------------------------------------------------------------
    // Current ability and targets

    public void SetCurrentAbility(AbilitySO ability)
    {
        if (currentAbility == ability)
            return;

        ClearBombExplosionPreview();

        currentAbility = ability;

        ResetShotgunDirection();
        RefreshAllTargetHovers();
    }

    public AbilitySO GetCurrentAbility() => currentAbility;

    public bool IsCurrentAbilityHeal() => currentAbilityIsHeal;

    public AttackUnit GetCurrentRangeUserUnit() => currentRangeUserUnit;

    public GameObject GetCurrentRangeUser() => currentRangeUser;

    private bool IsTargetFootprintInAbilityCells(GameObject target)
    {
        if (target == null || gridManager == null)
            return false;

        Vector2Int anchor = gridManager.GetUnitGridPosition(target);
        int size = Mathf.Max(1, gridManager.GetUnitFootprintSize(target));
        int minOffset = -(size / 2);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int tile = anchor + new Vector2Int(minOffset + x, minOffset + y);

                if (gridManager.IsInsideGrid(tile) && abilityCells.Contains(tile))
                    return true;
            }
        }

        return false;
    }

    public bool TryActivateAbilityOnUnit(GameObject target)
    {
        if (HiddenForPlayer() || target == null || currentAbility == null || currentRangeUserUnit == null)
            return false;

        if (gridManager == null)
            FindReferences();

        if (gridManager == null ||
            !IsTargetFootprintInAbilityCells(target) ||
            !IsValidAbilityTarget(target) ||
            !currentRangeUserUnit.IsAbilityReady(currentAbility) ||
            !currentRangeUserUnit.PlayerAttack(target, currentAbility))
        {
            return false;
        }

        // Keep the range, drop the target outlines and pulses.
        ClearTargetVisuals();
        RefreshCells(abilityCells);

        return true;
    }

    public bool IsValidCurrentAbilityTarget(GameObject target)
    {
        if (HiddenForPlayer() ||
            target == null ||
            currentRangeUserUnit == null ||
            currentAbility == null ||
            abilityCells.Count == 0 ||
            gridManager == null)
        {
            return false;
        }

        return IsTargetFootprintInAbilityCells(target) && IsValidAbilityTarget(target);
    }

    private void SetCurrentRangeUser(GameObject user)
    {
        if (currentRangeUser != user)
            ClearBombExplosionPreview();

        currentRangeUser = user;
        currentRangeUserUnit = GetCachedAttackUnit(user);
    }

    private AttackUnit GetCachedAttackUnit(GameObject target)
    {
        if (target == null)
            return null;

        if (unitComponentCache.TryGetValue(target, out AttackUnit cached))
        {
            if (cached != null)
                return cached;

            unitComponentCache.Remove(target);
        }

        if (!target.TryGetComponent(out AttackUnit unit))
            return null;

        unitComponentCache[target] = unit;
        return unit;
    }

    private bool IsValidAbilityTarget(GameObject target)
    {
        AttackUnit userUnit = currentRangeUserUnit;
        AttackUnit targetUnit = GetCachedAttackUnit(target);

        if (userUnit == null || targetUnit == null || targetUnit.IsDead())
            return false;

        Team userTeam = userUnit.GetTeam();
        Team targetTeam = targetUnit.GetTeam();

        if (currentAbility != null)
        {
            switch (currentAbility.GetTargetType())
            {
                case AbilitySO.TargetType.Enemy: return IsEnemyTeam(userTeam, targetTeam);
                case AbilitySO.TargetType.Player: return targetTeam == Team.Player;
                case AbilitySO.TargetType.Neutral: return targetTeam == Team.Neutral;
                case AbilitySO.TargetType.Any: return true;
            }
        }

        return currentAbilityIsHeal
            ? IsAllyTeam(userTeam, targetTeam)
            : IsEnemyTeam(userTeam, targetTeam);
    }

    private static bool IsPlayerSide(Team team) => team == Team.Player || team == Team.Ally;

    private static bool IsEnemyTeam(Team userTeam, Team targetTeam)
    {
        if (IsPlayerSide(userTeam))
            return targetTeam == Team.Enemy;

        return userTeam == Team.Enemy && IsPlayerSide(targetTeam);
    }

    private static bool IsAllyTeam(Team userTeam, Team targetTeam)
    {
        if (IsPlayerSide(userTeam))
            return IsPlayerSide(targetTeam);

        return userTeam == Team.Enemy && targetTeam == Team.Enemy;
    }

    // ---------------------------------------------------------------
    // Target outlines and pulse

    private void ClearTargetVisuals()
    {
        ClearAllTargetHovers();
        ClearAllTargetPulse();
    }

    private void RefreshAllTargetHovers()
    {
        ClearTargetVisuals();

        if (HiddenForPlayer() || gridManager == null)
            return;

        foreach (Vector2Int position in abilityCells)
            RefreshTargetHoverForTile(position);
    }

    private void RefreshTargetHoverForTile(Vector2Int position)
    {
        if (gridManager == null || combatVisualsHiddenWhileMoving || !abilityCells.Contains(position))
            return;

        GameObject unit = gridManager.GetUnitAt(position);

        if (unit == null || !IsValidAbilityTarget(unit))
            return;

        bool showOutline = currentAbilityIsHeal ? enableHealHoverShader : enableEnemyHoverShader;

        if (showOutline && unit.TryGetComponent(out HoverInfoTrigger hoverInfo))
        {
            hoverInfo.SetAbilityRangeOutline(true, currentAbilityIsHeal ? healHoverColor : enemyHoverColor);
            activeAbilityOutlines.Add(hoverInfo);
        }

        if (enableTargetPulse)
            AddTargetPulse(unit.transform);
    }

    private void ClearAllTargetHovers()
    {
        foreach (HoverInfoTrigger hoverInfo in activeAbilityOutlines)
        {
            if (hoverInfo != null)
                hoverInfo.SetAbilityRangeOutline(false, Color.white);
        }

        activeAbilityOutlines.Clear();
    }

    private void AddTargetPulse(Transform target)
    {
        if (target == null)
            return;

        if (!targetOriginalScales.ContainsKey(target))
            targetOriginalScales[target] = target.localScale;

        activeTargetPulseTransforms.Add(target);
    }

    private void UpdateTargetPulse()
    {
        if (!enableTargetPulse)
        {
            if (activeTargetPulseTransforms.Count > 0 || targetOriginalScales.Count > 0)
                ClearAllTargetPulse();

            return;
        }

        if (activeTargetPulseTransforms.Count == 0)
            return;

        float pulse = (Mathf.Sin(Time.time * targetPulseSpeed) + 1f) * 0.5f;
        float multiplier = 1f + pulse * targetPulseAmount;
        float lerpFactor = Mathf.Clamp01(Time.deltaTime * targetPulseSmoothSpeed);

        tempTargetTransformList.Clear();

        foreach (Transform target in activeTargetPulseTransforms)
        {
            if (target != null)
                tempTargetTransformList.Add(target);
        }

        foreach (Transform target in tempTargetTransformList)
        {
            if (!targetOriginalScales.TryGetValue(target, out Vector3 originalScale))
            {
                originalScale = target.localScale;
                targetOriginalScales[target] = originalScale;
            }

            target.localScale = Vector3.Lerp(target.localScale, originalScale * multiplier, lerpFactor);
        }

        tempTargetTransformList.Clear();
    }

    private void ClearAllTargetPulse()
    {
        foreach (KeyValuePair<Transform, Vector3> pair in targetOriginalScales)
        {
            if (pair.Key != null)
                pair.Key.localScale = pair.Value;
        }

        targetOriginalScales.Clear();
        activeTargetPulseTransforms.Clear();
    }

    // ---------------------------------------------------------------
    // Placement tile

    public void SetPlacementTile(Vector2Int position)
    {
        if (HiddenForPlayer())
            return;

        if (gridManager == null || !gridManager.IsInsideGrid(position))
        {
            ClearPlacementTile();
            return;
        }

        if (hasPlacementPosition && placementPosition == position)
            return;

        Vector2Int oldPosition = placementPosition;
        bool hadOldPosition = hasPlacementPosition;

        placementPosition = position;
        hasPlacementPosition = true;

        if (hadOldPosition)
            RefreshTile(oldPosition);

        RefreshTile(position);
    }

    public void ClearPlacementTile()
    {
        if (!hasPlacementPosition)
            return;

        hasPlacementPosition = false;
        RefreshTile(placementPosition);
    }

    public bool HasPlacementTile() => hasPlacementPosition;

    public Vector2Int GetPlacementTile() => placementPosition;

    public bool IsPlacementCell(Vector2Int position) => hasPlacementPosition && placementPosition == position;

    // ---------------------------------------------------------------
    // Explosion flash

    public void FlashExplosionTile(Vector2Int position)
    {
        if (gridManager == null || !gridManager.IsInsideGrid(position))
            return;

        GridHighlightVisuals visual = CacheTile(position);

        if (visual == null)
            return;

        explosionCells.Add(position);
        visual.PlayExplosion();

        // A tile hit again before its last flash ended keeps flashing:
        // only the newest flash may clear it.
        explosionFlashIds.TryGetValue(position, out int id);
        explosionFlashIds[position] = ++id;

        StartCoroutine(RemoveExplosionCellAfterDelay(position, id));
    }

    private IEnumerator RemoveExplosionCellAfterDelay(Vector2Int position, int id)
    {
        yield return new WaitForSeconds(explosionPulseDuration * 2f);

        if (explosionFlashIds.TryGetValue(position, out int latest) && latest != id)
            yield break;

        explosionFlashIds.Remove(position);
        explosionCells.Remove(position);
        RefreshTile(position);
    }

    // ---------------------------------------------------------------
    // Clearing everything

    public void ClearAllHighlights()
    {
        ClearBombExplosionPreview();
        ClearPlacementTile();
        ClearMovementRange();
        ClearAbilityRange();
        ClearDragAbilityPreview();
        ClearTargetVisuals();

        explosionCells.Clear();
        explosionFlashIds.Clear();

        suppressMovementHighlight = false;

        currentAbility = null;
        currentAbilityIsHeal = false;
        currentRangeUser = null;
        currentRangeUserUnit = null;

        ResetShotgunDirection();
        ResetAllVisuals();
    }

    public void ClearVisualsForBoardRotation()
    {
        ClearBombExplosionPreview();
        ClearTargetVisuals();
        ResetAllVisuals();
        ResetShotgunDirection();
    }

    public IEnumerator RefreshAfterBoardRotation()
    {
        yield return null;
        yield return new WaitForEndOfFrame();

        RefreshGrid();
    }

    public GridManager GetGridManager() => gridManager;
    public GridHighlightBrain GetBrain() => brain;
    public Color GetMovementRangeColor() => movementRangeColor;
    public float GetMovementRangeAlpha() => movementRangeAlpha;

    // ---------------------------------------------------------------
    // Card drag preview: the range from the ghost's hovered tile. The
    // real unit is never moved or changed.

    public void ShowDragAbilityPreview(AbilitySO ability, GameObject previewUser, Vector2Int origin)
    {
        List<Vector2Int> newTiles = ability != null && previewUser != null && gridManager != null
            ? ability.GetRangeTiles(gridManager, previewUser)
            : null;

        if (newTiles == null)
        {
            ClearDragAbilityPreview();
            return;
        }

        dragPreviewIsHeal = ability.IsHealing;
        SetCells(dragPreviewCells, newTiles, true);
    }

    public void ClearDragAbilityPreview()
    {
        ClearCells(dragPreviewCells);
        dragPreviewIsHeal = false;
    }

    public bool IsDragPreviewCell(Vector2Int position) => dragPreviewCells.Contains(position);
}
