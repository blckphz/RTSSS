using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GridHighlightBrain : MonoBehaviour
{
    public enum HighlightState
    {
        None,
        MovementRange,
        BasicAbilityRange,
        ScriptableObjectAbility,
        CustomTiles,
        OffsetCells,
        SingleCell
    }

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private GridHighlightManager highlightManager;

    [Header("Board Rotation")]
    [SerializeField] private bool refreshAfterBoardRotation = true;
    [SerializeField, Min(0f)] private float boardRotationThreshold = 0.1f;

    [SerializeField]
    private HighlightState currentState = HighlightState.None;

    private HighlightState cachedState = HighlightState.None;

    private bool movementRangeHidden;
    private bool movementRangeHiddenWhileMoving;

    private Vector2Int cachedCenterPos;
    private Vector2Int cachedUserTile;
    private int cachedRange;
    private GameObject cachedUser;

    private AbilitySO cachedAbility;

    private readonly List<Vector2Int> cachedCustomPositions =
        new List<Vector2Int>(64);

    private readonly List<Vector2Int> cachedOffsetCells =
        new List<Vector2Int>(64);

    private UnitTilePin cachedUserTilePin;
    private UnitMoveBrain cachedMoveBrain;

    private int minGridX;
    private int maxGridX;
    private int minGridY;
    private int maxGridY;

    private readonly List<Vector2Int> reusableTileList =
        new List<Vector2Int>(128);

    private Quaternion lastBoardRotation;
    private bool isBoardRotating;
    private Coroutine boardRotationCoroutine;

    private void Awake()
    {
        FindReferences();
        RefreshGridBounds();

        lastBoardRotation = transform.rotation;

        StartCoroutine(DelayedInitialRefresh());
    }

    private void OnEnable()
    {
        UnitMoveBrain.OnMovementActionsChanged +=
            HandleMovementActionsChanged;

        UnitMoveBrain.OnMovementStarted +=
            HandleMovementStarted;

        UnitMoveBrain.OnMovementFinished +=
            HandleMovementFinished;
    }

    private void OnDisable()
    {
        UnitMoveBrain.OnMovementActionsChanged -=
            HandleMovementActionsChanged;

        UnitMoveBrain.OnMovementStarted -=
            HandleMovementStarted;

        UnitMoveBrain.OnMovementFinished -=
            HandleMovementFinished;

        if (boardRotationCoroutine != null)
        {
            StopCoroutine(boardRotationCoroutine);
            boardRotationCoroutine = null;
        }
    }

    private IEnumerator DelayedInitialRefresh()
    {
        yield return null;

        FindReferences();
        RefreshGridBounds();
    }

    private void Update()
    {
        CheckBoardRotationChange();
        CheckHighlightedUnitTileChanged();
    }

    private void FindReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (highlightManager == null)
            highlightManager = FindFirstObjectByType<GridHighlightManager>();
    }

    private bool HasReferences()
    {
        if (gridManager == null || highlightManager == null)
            FindReferences();

        return gridManager != null &&
               highlightManager != null;
    }

    public void ResetForNewEncounter()
    {
        if (boardRotationCoroutine != null)
        {
            StopCoroutine(boardRotationCoroutine);
            boardRotationCoroutine = null;
        }

        isBoardRotating = false;

        if (highlightManager != null)
            highlightManager.ClearAllHighlights();

        currentState = HighlightState.None;
        cachedState = HighlightState.None;

        cachedCenterPos = Vector2Int.zero;
        cachedUserTile = Vector2Int.zero;

        cachedRange = 0;
        cachedUser = null;

        cachedAbility = null;

        cachedCustomPositions.Clear();
        cachedOffsetCells.Clear();

        cachedUserTilePin = null;
        cachedMoveBrain = null;

        movementRangeHidden = false;
        movementRangeHiddenWhileMoving = false;

        gridManager = null;
        highlightManager = null;

        FindReferences();
        RefreshGridBounds();

        lastBoardRotation = transform.rotation;
    }

    public void RefreshGridBounds()
    {
        if (gridManager == null)
            FindReferences();

        if (gridManager == null)
            return;

        minGridX = gridManager.GetMinX();
        maxGridX = gridManager.GetMaxX();

        minGridY = gridManager.GetMinY();
        maxGridY = gridManager.GetMaxY();
    }

    private bool IsInsideGrid(Vector2Int position)
    {
        return position.x >= minGridX &&
               position.x <= maxGridX &&
               position.y >= minGridY &&
               position.y <= maxGridY;
    }

    private void CheckBoardRotationChange()
    {
        Quaternion currentRotation = transform.rotation;

        float angle = Quaternion.Angle(
            lastBoardRotation,
            currentRotation
        );

        if (angle < boardRotationThreshold)
            return;

        lastBoardRotation = currentRotation;
        isBoardRotating = true;

        if (boardRotationCoroutine != null)
            StopCoroutine(boardRotationCoroutine);

        boardRotationCoroutine =
            StartCoroutine(HandleBoardRotationRefresh());
    }

    private IEnumerator HandleBoardRotationRefresh()
    {
        if (refreshAfterBoardRotation)
        {
            yield return null;
            yield return new WaitForEndOfFrame();

            RefreshGridBounds();

            if (BoardViewController.Instance == null ||
                !BoardViewController.Instance.IsRotating())
            {
                RefreshActiveHighlights();
            }
        }

        isBoardRotating = false;
        boardRotationCoroutine = null;
    }

    private void HandleMovementStarted(UnitMoveBrain movingUnit)
    {
        if (movingUnit == null ||
            cachedUser != movingUnit.gameObject ||
            currentState != HighlightState.MovementRange)
            return;

        movementRangeHiddenWhileMoving = true;

        if (highlightManager != null)
            highlightManager.ClearMovementRange();
    }

    private void HandleMovementFinished(UnitMoveBrain movingUnit)
    {
        if (movingUnit == null ||
            cachedUser != movingUnit.gameObject ||
            currentState != HighlightState.MovementRange)
            return;

        movementRangeHiddenWhileMoving = false;

        if (!CanShowMovementRange())
        {
            HideMovementRange();
            return;
        }

        if (movingUnit.HasUsedAllMovement())
        {
            HideMovementRange();
            return;
        }

        RefreshMovementRangeFromCache();
    }

    private void HandleMovementActionsChanged(UnitMoveBrain changedUnit)
    {
        if (changedUnit == null ||
            cachedUser != changedUnit.gameObject ||
            currentState != HighlightState.MovementRange)
            return;

        if (changedUnit.IsMoving())
            return;

        if (!CanShowMovementRange() ||
            changedUnit.HasUsedAllMovement())
        {
            HideMovementRange();
            return;
        }

        RefreshMovementRangeFromCache();
    }

    private bool CanShowMovementRange()
    {
        if (cachedMoveBrain == null)
            return false;

        return cachedMoveBrain.GetMoveRange() > 0;
    }

    private void CheckHighlightedUnitTileChanged()
    {
        if (!UsesUnitPosition() || cachedUser == null)
            return;

        if (currentState == HighlightState.MovementRange &&
            cachedMoveBrain != null &&
            cachedMoveBrain.IsMoving())
            return;

        if (!TryGetUserLogicalTile(
            cachedUser,
            out Vector2Int currentTile))
            return;

        if (currentTile == cachedUserTile)
            return;

        cachedUserTile = currentTile;
        cachedCenterPos = currentTile;

        if (!isBoardRotating)
            RefreshActiveHighlights();
    }

    public HighlightState GetCurrentState()
    {
        return currentState;
    }

    public bool HasActiveHighlight()
    {
        return currentState != HighlightState.None;
    }

    public void ClearAllHighlights()
    {
        currentState = HighlightState.None;
        cachedState = HighlightState.None;

        cachedUser = null;
        cachedAbility = null;

        cachedRange = 0;

        cachedCenterPos = Vector2Int.zero;
        cachedUserTile = Vector2Int.zero;

        cachedCustomPositions.Clear();
        cachedOffsetCells.Clear();

        cachedUserTilePin = null;
        cachedMoveBrain = null;

        movementRangeHidden = false;
        movementRangeHiddenWhileMoving = false;

        if (highlightManager != null)
            highlightManager.ClearAllHighlights();
    }

    public void RefreshActiveHighlights()
    {
        if (!HasReferences() || isBoardRotating)
            return;

        switch (currentState)
        {
            case HighlightState.MovementRange:
                RefreshMovementRangeFromCache();
                break;

            case HighlightState.BasicAbilityRange:
            case HighlightState.ScriptableObjectAbility:
                RefreshAbilityRangeFromCache();
                break;

            case HighlightState.CustomTiles:
                RefreshCustomTilesFromCache();
                break;

            case HighlightState.OffsetCells:
                RefreshOffsetCellsFromCache();
                break;

            case HighlightState.SingleCell:
                RefreshSingleCellFromCache();
                break;
        }
    }

    public void ShowMovementRange(
        Vector2Int centerPosition,
        int range,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        // Zero or negative movement range: clear and stop.
        if (range <= 0)
        {
            HideMovementRange();
            return;
        }

        movementRangeHidden = false;
        movementRangeHiddenWhileMoving = false;

        currentState = HighlightState.MovementRange;
        cachedState = currentState;

        cachedCenterPos = centerPosition;
        cachedRange = range;

        cachedUser = user;
        cachedUserTile = centerPosition;

        CacheUserComponents(user);

        // Runtime movement range is the source of truth.
        if (!CanShowMovementRange())
        {
            HideMovementRange();
            return;
        }

        RefreshGridBounds();
        RefreshMovementRangeFromCache();
    }

    private void RefreshMovementRangeFromCache()
    {
        if (!HasReferences())
            return;

        if (movementRangeHidden ||
            movementRangeHiddenWhileMoving)
            return;

        // NEW: Never display movement tiles for stationary units.
        if (!CanShowMovementRange())
        {
            HideMovementRange();
            return;
        }

        RefreshGridBounds();

        gridManager.CleanupDeadUnits();

        Vector2Int center = ResolveCachedUserCenter();

        if (!IsInsideGrid(center))
        {
            highlightManager.ClearMovementRange();
            return;
        }

        if (cachedMoveBrain == null)
        {
            if (cachedUser != null)
                cachedMoveBrain =
                    cachedUser.GetComponent<UnitMoveBrain>();
        }

        if (cachedMoveBrain == null)
        {
            highlightManager.ClearMovementRange();
            return;
        }

        if (cachedMoveBrain.IsMoving())
            return;

        if (cachedMoveBrain.HasUsedAllMovement())
        {
            HideMovementRange();
            return;
        }

        UnitMoveBrainManager moveBrainManager =
            UnitMoveBrainManager.Instance;

        if (moveBrainManager == null)
        {
            highlightManager.ClearMovementRange();
            return;
        }

        int remainingSteps =
            cachedMoveBrain.GetStepsRemaining();

        if (remainingSteps <= 0)
        {
            HideMovementRange();
            return;
        }

        moveBrainManager.GetReachableCells(
            center,
            remainingSteps,
            cachedMoveBrain.CanWalkDiagonally(),
            reusableTileList,
            cachedUser
        );

        reusableTileList.Remove(center);

        highlightManager.ShowMovementTiles(
            reusableTileList,
            cachedUser
        );
    }

    public void HideMovementRange()
    {
        movementRangeHidden = true;
        movementRangeHiddenWhileMoving = false;

        if (highlightManager != null)
            highlightManager.ClearMovementRange();
    }

    public bool IsMovementRangeHidden()
    {
        return movementRangeHidden;
    }

    public void ClearMovementHighlightState()
    {
        if (currentState == HighlightState.MovementRange)
            currentState = HighlightState.None;

        cachedState = currentState;

        cachedCenterPos = Vector2Int.zero;
        cachedUserTile = Vector2Int.zero;

        cachedRange = 0;
        cachedUser = null;

        cachedUserTilePin = null;
        cachedMoveBrain = null;

        movementRangeHidden = false;
        movementRangeHiddenWhileMoving = false;

        if (highlightManager != null)
            highlightManager.ClearMovementRange();
    }

    public void RefreshAfterUnitStateChanged()
    {
        if (isBoardRotating || !HasReferences())
            return;

        RefreshActiveHighlights();
    }

    private bool TryGetUserLogicalTile(
        GameObject user,
        out Vector2Int tile)
    {
        tile = Vector2Int.zero;

        if (user == null)
            return false;

        // Runs every frame for the highlighted unit: reuse the cached pin.
        UnitTilePin pin =
            user == cachedUser && cachedUserTilePin != null
                ? cachedUserTilePin
                : user.GetComponent<UnitTilePin>();

        // A pin without a tile yet would report (0,0).
        if (pin == null || !pin.HasTile())
            return false;

        tile = pin.GetGridPosition();

        return true;
    }

    private Vector2Int ResolveCachedUserCenter()
    {
        if (cachedUser != null &&
            TryGetUserLogicalTile(
                cachedUser,
                out Vector2Int currentTile))
        {
            cachedUserTile = currentTile;
            cachedCenterPos = currentTile;
        }

        return cachedCenterPos;
    }

    private bool UsesUnitPosition()
    {
        return currentState == HighlightState.MovementRange ||
               currentState == HighlightState.ScriptableObjectAbility;
    }

    private void CacheUserComponents(GameObject user)
    {
        cachedUserTilePin = null;
        cachedMoveBrain = null;

        if (user == null)
            return;

        cachedUserTilePin = user.GetComponent<UnitTilePin>();
        cachedMoveBrain = user.GetComponent<UnitMoveBrain>();
    }

    public void ShowBasicAbilityRange(
        Vector2Int centerPosition,
        int range,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        currentState = HighlightState.BasicAbilityRange;
        cachedState = currentState;

        cachedCenterPos = centerPosition;
        cachedRange = range;
        cachedUser = user;

        CacheUserComponents(user);

        RefreshGridBounds();
        RefreshAbilityRangeFromCache();
    }

    private void RefreshAbilityRangeFromCache()
    {
        if (!HasReferences())
            return;

        RefreshGridBounds();

        reusableTileList.Clear();

        Vector2Int center = ResolveCachedUserCenter();

        for (int x = minGridX; x <= maxGridX; x++)
        {
            for (int y = minGridY; y <= maxGridY; y++)
            {
                Vector2Int position = new Vector2Int(x, y);

                if (position == center)
                    continue;

                if (gridManager.GetDistance(center, position) > cachedRange)
                    continue;

                reusableTileList.Add(position);
            }
        }

        highlightManager.ShowAbilityTiles(
            reusableTileList,
            cachedUser
        );
    }

    public void ShowScriptableObjectAbility(
        AbilitySO ability,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        currentState = HighlightState.ScriptableObjectAbility;
        cachedState = currentState;

        cachedAbility = ability;
        cachedUser = user;

        CacheUserComponents(user);

        if (ability == null)
            return;

        // The range came from whatever was shown before.
        AttackUnit attackUnit =
            user != null ? user.GetComponent<AttackUnit>() : null;

        cachedRange = attackUnit != null
            ? attackUnit.GetEffectiveRange(ability)
            : ability.GetRange();

        if (user != null &&
            TryGetUserLogicalTile(user, out Vector2Int userTile))
        {
            cachedCenterPos = userTile;
            cachedUserTile = userTile;
        }

        RefreshGridBounds();
        RefreshAbilityRangeFromCache();
    }

    public void ShowCustomTiles(
        List<Vector2Int> positions,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        currentState = HighlightState.CustomTiles;
        cachedState = currentState;

        cachedUser = user;
        CacheUserComponents(user);

        cachedCustomPositions.Clear();

        if (positions != null)
            cachedCustomPositions.AddRange(positions);

        highlightManager.ShowAbilityTiles(
            cachedCustomPositions,
            user
        );
    }

    private void RefreshCustomTilesFromCache()
    {
        if (!HasReferences())
            return;

        highlightManager.ShowAbilityTiles(
            cachedCustomPositions,
            cachedUser
        );
    }

    public void ShowOffsetCells(
        Vector2Int centerPosition,
        List<Vector2Int> offsets,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        currentState = HighlightState.OffsetCells;
        cachedState = currentState;

        cachedCenterPos = centerPosition;
        cachedUser = user;
        CacheUserComponents(user);

        cachedOffsetCells.Clear();

        if (offsets != null)
            cachedOffsetCells.AddRange(offsets);

        RefreshGridBounds();
        RefreshOffsetCellsFromCache();
    }

    private void RefreshOffsetCellsFromCache()
    {
        if (!HasReferences())
            return;

        reusableTileList.Clear();

        foreach (Vector2Int offset in cachedOffsetCells)
        {
            Vector2Int position = cachedCenterPos + offset;

            if (gridManager.IsInsideGrid(position))
                reusableTileList.Add(position);
        }

        highlightManager.ShowAbilityTiles(
            reusableTileList,
            cachedUser
        );
    }

    public void ShowSingleCell(
        Vector2Int position,
        GameObject user = null)
    {
        if (!HasReferences())
            return;

        currentState = HighlightState.SingleCell;
        cachedState = currentState;

        cachedCenterPos = position;
        cachedUser = user;
        CacheUserComponents(user);

        RefreshGridBounds();
        RefreshSingleCellFromCache();
    }

    private void RefreshSingleCellFromCache()
    {
        if (!HasReferences())
            return;

        reusableTileList.Clear();

        if (gridManager.IsInsideGrid(cachedCenterPos))
            reusableTileList.Add(cachedCenterPos);

        highlightManager.ShowAbilityTiles(
            reusableTileList,
            cachedUser
        );
    }

    public GridManager GetGridManager()
    {
        return gridManager;
    }

    public GridHighlightManager GetHighlightManager()
    {
        return highlightManager;
    }
}
