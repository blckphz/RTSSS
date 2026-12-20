
using System;
using System.Collections.Generic;
using UnityEngine;

public enum GridShapeType
{
    Box,
    Circle,
    Manhattan,
    Pyramid,
    Donut
}


public static class GridShapeEvaluator
{
    public static bool IsCellInShape(
        Vector2Int position,
        GridShapeType shapeType,
        int width,
        int height,
        int minRadius = 2,
        int maxRadius = 5)
    {
        int minX = -(width / 2);
        int maxX = minX + width - 1;

        int minY = -(height / 2);
        int maxY = minY + height - 1;

        if (position.x < minX || position.x > maxX ||
            position.y < minY || position.y > maxY)
        {
            return false;
        }

        switch (shapeType)
        {
            case GridShapeType.Box:
                return true;

            case GridShapeType.Circle:
                {
                    float circleRadius = Mathf.Min(width, height) / 2f;

                    int distanceSq =
                        position.x * position.x +
                        position.y * position.y;

                    return distanceSq <= circleRadius * circleRadius;
                }

            case GridShapeType.Manhattan:
                {
                    int radius = Mathf.Min(width, height) / 2;

                    return Mathf.Abs(position.x) +
                           Mathf.Abs(position.y) <= radius;
                }

            case GridShapeType.Pyramid:
                {
                    int pyramidRows = Mathf.Min(width, height) / 2;

                    if (pyramidRows < 1)
                        return false;

                    // For an 11x11 grid:
                    // pyramidRows = 5
                    // topY = 2
                    // bottomY = -2

                    int topY = pyramidRows / 2;
                    int bottomY = topY - pyramidRows + 1;

                    // Exclude rows above and below the Pyramid.
                    if (position.y > topY || position.y < bottomY)
                        return false;

                    // The Pyramid widens by one cell on each side
                    // for every row moving downward.
                    int rowFromTop = topY - position.y;

                    int halfWidth = rowFromTop;

                    // Do not exceed the available grid width.
                    int maximumHalfWidth = (width - 1) / 2;

                    halfWidth = Mathf.Min(
                        halfWidth,
                        maximumHalfWidth
                    );

                    return position.x >= -halfWidth &&
                           position.x <= halfWidth;
                }

            case GridShapeType.Donut:
                {
                    int distanceSq =
                        position.x * position.x +
                        position.y * position.y;

                    int minSq = minRadius * minRadius;
                    int maxSq = maxRadius * maxRadius;

                    return distanceSq >= minSq &&
                           distanceSq <= maxSq;
                }

            default:
                return false;
        }
    }
}



public class GridManager : MonoBehaviour
{
    // =========================================================
    // GRID REFERENCES
    // =========================================================

    [Header("Grid References")]
    [SerializeField] private Grid grid;
    [SerializeField] private GameObject floorTilePrefab;
    [SerializeField] private Transform floorParent;

    // =========================================================
    // GRID CONFIGURATION
    // =========================================================

    [Header("Grid Configuration")]
    [SerializeField, Min(1)] private int width = 11;
    [SerializeField, Min(1)] private int height = 11;
    [SerializeField] private GridShapeType gridShape = GridShapeType.Box;

    private int minRadius = 2;
    private int maxRadius = 5;

    // =========================================================
    // GRID CENTERING
    // =========================================================

    [Header("Grid Centering")]
    [SerializeField] private bool centerGridAtWorldOrigin = true;

    // =========================================================
    // HIGHLIGHT MANAGER
    // =========================================================

    [Header("Highlight Manager")]
    [SerializeField] private GridHighlightManager highlightManager;

    // =========================================================
    // TIDE PUSH JUICE
    // =========================================================

    [Header("Tide Push Juice")]
    [Tooltip("Hop and splash for units the tide pushes off a flooded tile.")]
    [SerializeField] private TidePushEffect.Settings tidePushEffect =
        new TidePushEffect.Settings();

    // =========================================================
    // GIZMOS
    // =========================================================

    [Header("Gizmos")]
    [SerializeField] private bool showGridGizmos = true;
    [SerializeField] private bool showCenterGizmo = true;

    // =========================================================
    // GRID DATA
    // =========================================================

    private GameObject[,] occupiedCells;
    private GameObject[,] floorTiles;

    private Transform gridTransform;

    private bool initialized;

    // =========================================================
    // MOVEMENT
    // =========================================================

    private readonly HashSet<GameObject> movingUnits =
        new HashSet<GameObject>();

    // =========================================================
    // FOOTPRINT CACHE
    // =========================================================

    private readonly Dictionary<GameObject, int> footprintSizeCache =
        new Dictionary<GameObject, int>();

    private int maxCachedFootprintSize = 1;

    // =========================================================
    // WALKABLE OBSTACLES
    // =========================================================

    private readonly HashSet<Vector2Int> walkableObstacleCells =
        new HashSet<Vector2Int>();

    // =========================================================
    // HEALTH MANAGERS
    // =========================================================

    private readonly HashSet<HealthManager> healthManagedObjects =
        new HashSet<HealthManager>();

    // =========================================================
    // ORIGINAL GRID POSITION
    // =========================================================

    private Vector3 originalGridLocalPosition;
    private bool originalGridPositionCached;

    // =========================================================
    // EVENTS
    // =========================================================

    public event Action OnGridChanged;

    // =========================================================
    // UNITY
    // =========================================================

    private void Awake()
    {
        Initialize();
        RegisterExistingHealthManagers();
    }

    // =========================================================
    // INITIALIZE
    // =========================================================

    private void Initialize()
    {
        if (grid == null)
            grid = GetComponent<Grid>();

        if (grid == null)
            return;

        gridTransform = grid.transform;

        if (!originalGridPositionCached)
        {
            originalGridLocalPosition = gridTransform.localPosition;
            originalGridPositionCached = true;
        }

        if (width < 1 || height < 1)
            return;

        occupiedCells = new GameObject[width, height];
        floorTiles = new GameObject[width, height];

        if (floorParent == null)
            floorParent = transform;

        if (highlightManager == null)
            highlightManager = GetComponent<GridHighlightManager>();

        CenterGrid();
        CreateFloor();

        initialized = true;
    }

    // =========================================================
    // HEALTH MANAGER REGISTRATION
    // =========================================================

    public void RegisterHealthManager(HealthManager healthManager)
    {
        if (healthManager == null)
            return;

        healthManagedObjects.Add(healthManager);
    }

    public void UnregisterHealthManager(HealthManager healthManager)
    {
        if (healthManager == null)
            return;

        healthManagedObjects.Remove(healthManager);
    }

    private void RegisterExistingHealthManagers()
    {
        HealthManager[] managers =
            FindObjectsByType<HealthManager>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

        for (int i = 0; i < managers.Length; i++)
        {
            if (managers[i] != null)
                RegisterHealthManager(managers[i]);
        }
    }

    // =========================================================
    // HEALTH MANAGER OBSTACLE CHECK
    // =========================================================

    public bool HasHealthManagerObstacle(
        Vector2Int position,
        GameObject ignoreObject = null)
    {
        if (!IsInsideGrid(position))
            return false;

        foreach (HealthManager healthManager in healthManagedObjects)
        {
            if (healthManager == null)
                continue;

            if (!healthManager.isActiveAndEnabled)
                continue;

            if (healthManager.IsDead())
                continue;

            GameObject obstacle = healthManager.gameObject;

            if (obstacle == null ||
                !obstacle.activeInHierarchy ||
                obstacle == ignoreObject)
            {
                continue;
            }

            UnitTilePin obstaclePin =
                obstacle.GetComponent<UnitTilePin>();

            if (obstaclePin != null && obstaclePin.IsWalkable)
                continue;

            Vector2Int obstacleAnchor =
                WorldToGridPosition(obstacle.transform.position);

            if (!IsCellInUnitFootprint(
                obstacle,
                obstacleAnchor,
                position))
            {
                continue;
            }

            GameObject unitOccupant = GetUnitAt(position);

            if (unitOccupant == obstacle)
                continue;

            return true;
        }

        return false;
    }

    // =========================================================
    // GRID DIMENSIONS
    // =========================================================

    public void SetGridDimensions(
        int newWidth,
        int newHeight,
        bool destroyInvalidUnits = true)
    {
        SetGridShape(
            gridShape,
            newWidth,
            newHeight,
            minRadius,
            maxRadius,
            destroyInvalidUnits
        );
    }

    public void SetGridSizeAndShape(
        GridShapeType newShape,
        int newWidth,
        int newHeight,
        bool destroyInvalidUnits = true)
    {
        SetGridShape(
            newShape,
            newWidth,
            newHeight,
            minRadius,
            maxRadius,
            destroyInvalidUnits
        );
    }

    // =========================================================
    // SET GRID SHAPE
    // =========================================================

    public void SetGridShape(
        GridShapeType newShape,
        int newWidth = -1,
        int newHeight = -1,
        int newMinRadius = -1,
        int newMaxRadius = -1,
        bool destroyInvalidUnits = true,
        bool pushInvalidUnits = false)
    {
        if (newWidth > 0)
            width = newWidth;

        if (newHeight > 0)
            height = newHeight;

        if (newMinRadius >= 0)
            minRadius = newMinRadius;

        if (newMaxRadius > 0)
            maxRadius = newMaxRadius;

        gridShape = newShape;

        if (grid == null)
            grid = GetComponent<Grid>();

        if (grid == null)
            return;

        if (gridTransform == null)
            gridTransform = grid.transform;

        if (!originalGridPositionCached)
        {
            originalGridLocalPosition = gridTransform.localPosition;
            originalGridPositionCached = true;
        }

        ClearGridHighlights();

        GameObject[,] previousOccupants = occupiedCells;

        ClearFloorTiles();

        occupiedCells = new GameObject[width, height];
        floorTiles = new GameObject[width, height];

        CenterGrid();
        CreateFloor();

        if (previousOccupants != null)
        {
            RestorePreviousOccupants(
                previousOccupants,
                destroyInvalidUnits,
                pushInvalidUnits
            );
        }

        RemoveInvalidWalkableObstacleCells();

        initialized = true;

        NotifyGridChanged();
    }

    // =========================================================
    // WALKABLE OBSTACLE REGISTRATION
    // =========================================================

    public bool RegisterWalkableObstacle(
        Vector2Int position,
        GameObject ignoreObject = null)
    {
        if (!IsInsideGrid(position))
            return false;

        if (walkableObstacleCells.Contains(position))
            return false;

        if (IsCellOccupied(position))
            return false;

        if (HasHealthManagerObstacle(position, ignoreObject))
            return false;

        walkableObstacleCells.Add(position);

        return true;
    }

    public void UnregisterWalkableObstacle(Vector2Int position)
    {
        walkableObstacleCells.Remove(position);
    }

    public bool IsWalkableObstacle(Vector2Int position)
    {
        return walkableObstacleCells.Contains(position);
    }

    // =========================================================
    // REMOVE INVALID WALKABLE OBSTACLE CELLS
    // =========================================================

    private void RemoveInvalidWalkableObstacleCells()
    {
        if (walkableObstacleCells.Count == 0)
            return;

        List<Vector2Int> invalidCells =
            new List<Vector2Int>();

        foreach (Vector2Int position in walkableObstacleCells)
        {
            if (!IsInsideGrid(position))
                invalidCells.Add(position);
        }

        for (int i = 0; i < invalidCells.Count; i++)
        {
            walkableObstacleCells.Remove(invalidCells[i]);
        }
    }

    // =========================================================
    // RESTORE PREVIOUS OCCUPANTS
    // =========================================================

    private void RestorePreviousOccupants(
        GameObject[,] previousOccupants,
        bool destroyInvalidUnits,
        bool pushInvalidUnits = false)
    {
        if (previousOccupants == null)
            return;

        // Units that lost their tile. With pushInvalidUnits they are
        // moved to the closest free tile after everyone else is back.
        List<GameObject> displacedUnits = new List<GameObject>();
        List<Vector2Int> displacedFrom = new List<Vector2Int>();

        int oldWidth = previousOccupants.GetLength(0);
        int oldHeight = previousOccupants.GetLength(1);

        int oldMinX = -(oldWidth / 2);
        int oldMinY = -(oldHeight / 2);

        for (int x = 0; x < oldWidth; x++)
        {
            for (int y = 0; y < oldHeight; y++)
            {
                GameObject unit = previousOccupants[x, y];

                if (unit == null)
                    continue;

                GetUnitFootprintSize(unit);

                Vector2Int logicalPos = new Vector2Int(
                    oldMinX + x,
                    oldMinY + y
                );

                if (IsInsideGrid(logicalPos))
                {
                    Vector2Int newArrayPos =
                        LogicalToArrayPosition(logicalPos);

                    if (IsArrayPositionValid(
                        newArrayPos,
                        occupiedCells))
                    {
                        GameObject existing =
                            occupiedCells[newArrayPos.x, newArrayPos.y];

                        if (existing == null || existing == unit)
                        {
                            occupiedCells[newArrayPos.x, newArrayPos.y] = unit;

                            SynchronizeUnitPosition(
                                unit,
                                logicalPos
                            );
                        }
                        else
                        {
                            RemoveOrDisplaceUnit(
                                unit,
                                logicalPos,
                                destroyInvalidUnits,
                                pushInvalidUnits,
                                displacedUnits,
                                displacedFrom
                            );
                        }
                    }
                }
                else
                {
                    RemoveOrDisplaceUnit(
                        unit,
                        logicalPos,
                        destroyInvalidUnits,
                        pushInvalidUnits,
                        displacedUnits,
                        displacedFrom
                    );
                }
            }
        }

        PushDisplacedUnits(
            displacedUnits,
            displacedFrom,
            destroyInvalidUnits
        );
    }

    // =========================================================
    // PUSH UNITS OFF REMOVED TILES
    //
    // Used when the tide shrinks the board: units (anything with an
    // AttackUnit) on a tile that is gone are pushed to the closest
    // free tile instead of being destroyed. Other objects, such as
    // obstacles, are still removed as before.
    // =========================================================

    private void RemoveOrDisplaceUnit(
        GameObject unit,
        Vector2Int oldPosition,
        bool destroyInvalidUnits,
        bool pushInvalidUnits,
        List<GameObject> displacedUnits,
        List<Vector2Int> displacedFrom)
    {
        if (unit == null)
            return;

        if (pushInvalidUnits &&
            unit.GetComponent<AttackUnit>() != null)
        {
            if (!displacedUnits.Contains(unit))
            {
                displacedUnits.Add(unit);
                displacedFrom.Add(oldPosition);
            }

            return;
        }

        if (destroyInvalidUnits)
            Destroy(unit);
        else
            unit.SetActive(false);
    }

    private void PushDisplacedUnits(
        List<GameObject> displacedUnits,
        List<Vector2Int> displacedFrom,
        bool destroyInvalidUnits)
    {
        if (displacedUnits == null || displacedUnits.Count == 0)
            return;

        // Biggest units first, so they still find a spot that fits.
        List<int> order = new List<int>();

        for (int i = 0; i < displacedUnits.Count; i++)
            order.Add(i);

        order.Sort((a, b) =>
            GetUnitFootprintSize(displacedUnits[b])
                .CompareTo(GetUnitFootprintSize(displacedUnits[a])));

        for (int i = 0; i < order.Count; i++)
        {
            GameObject unit = displacedUnits[order[i]];
            Vector2Int origin = displacedFrom[order[i]];

            if (unit == null)
                continue;

            // Where the unit is drawn before it is pushed.
            Vector3 fromWorldPosition = unit.transform.position;

            if (TryPushToClosestFreeTile(unit, origin, out Vector2Int to))
            {
                AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

                if (attackUnit != null)
                    attackUnit.SetLogicalGridPosition(to);

                TidePushEffect.Play(
                    unit,
                    fromWorldPosition,
                    tidePushEffect);

                continue;
            }

            // The board is full: nowhere to go.
            Debug.LogWarning(
                $"[GridManager] No free tile to push {unit.name} to.",
                unit
            );

            if (destroyInvalidUnits)
                Destroy(unit);
            else
                unit.SetActive(false);
        }
    }

    private bool TryPushToClosestFreeTile(
        GameObject unit,
        Vector2Int origin,
        out Vector2Int result)
    {
        result = origin;

        int minX = GetMinX();
        int maxX = GetMaxX();
        int minY = GetMinY();
        int maxY = GetMaxY();

        List<Vector2Int> candidates = new List<Vector2Int>();

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int cell = new Vector2Int(x, y);

                if (IsInsideGrid(cell))
                    candidates.Add(cell);
            }
        }

        // Closest first: straight-line distance, then steps.
        candidates.Sort((a, b) =>
        {
            int distanceA = (a - origin).sqrMagnitude;
            int distanceB = (b - origin).sqrMagnitude;

            if (distanceA != distanceB)
                return distanceA.CompareTo(distanceB);

            int stepsA = Mathf.Abs(a.x - origin.x) + Mathf.Abs(a.y - origin.y);
            int stepsB = Mathf.Abs(b.x - origin.x) + Mathf.Abs(b.y - origin.y);

            return stepsA.CompareTo(stepsB);
        });

        for (int i = 0; i < candidates.Count; i++)
        {
            // PlaceUnit checks the footprint, other units and
            // obstacles, and only places the unit when it fits.
            if (PlaceUnit(unit, candidates[i], false))
            {
                result = candidates[i];
                return true;
            }
        }

        return false;
    }

    // =========================================================
    // ARRAY VALIDATION
    // =========================================================

    private bool IsArrayPositionValid(
        Vector2Int position,
        GameObject[,] array)
    {
        return array != null &&
               position.x >= 0 &&
               position.x < array.GetLength(0) &&
               position.y >= 0 &&
               position.y < array.GetLength(1);
    }

    // =========================================================
    // CLEAR FLOOR TILES
    // =========================================================

    private void ClearFloorTiles()
    {
        if (floorTiles == null)
            return;

        int lenX = floorTiles.GetLength(0);
        int lenY = floorTiles.GetLength(1);

        for (int x = 0; x < lenX; x++)
        {
            for (int y = 0; y < lenY; y++)
            {
                if (floorTiles[x, y] != null)
                {
                    Destroy(floorTiles[x, y]);
                    floorTiles[x, y] = null;
                }
            }
        }
    }

    // =========================================================
    // CLEAR GRID HIGHLIGHTS
    // =========================================================

    private void ClearGridHighlights()
    {
        if (highlightManager == null && gridTransform != null)
        {
            highlightManager =
                gridTransform.GetComponent<GridHighlightManager>();
        }

        if (highlightManager != null)
            highlightManager.ClearAllHighlights();

        GridHighlightBrain highlightBrain =
            FindFirstObjectByType<GridHighlightBrain>();

        if (highlightBrain != null)
            highlightBrain.ClearAllHighlights();
    }

    // =========================================================
    // NOTIFY GRID CHANGED
    // =========================================================

    private void NotifyGridChanged()
    {
        OnGridChanged?.Invoke();

        GridHighlightBrain highlightBrain =
            FindFirstObjectByType<GridHighlightBrain>();

        if (highlightBrain != null)
            highlightBrain.ResetForNewEncounter();
    }

    // =========================================================
    // CENTER GRID
    // =========================================================

    private void CenterGrid()
    {
        if (!centerGridAtWorldOrigin || grid == null)
            return;

        if (!originalGridPositionCached)
        {
            originalGridLocalPosition = gridTransform.localPosition;
            originalGridPositionCached = true;
        }

        gridTransform.localPosition = originalGridLocalPosition;

        Vector3 centerWorld = grid.GetCellCenterWorld(
            new Vector3Int(width / 2, height / 2, 0)
        );

        Vector3 localOffset =
            gridTransform.InverseTransformVector(centerWorld);

        gridTransform.localPosition =
            originalGridLocalPosition - localOffset;
    }

    // =========================================================
    // GRID BOUNDS
    // =========================================================

    public int GetMinX()
    {
        return -(width / 2);
    }

    public int GetMaxX()
    {
        return GetMinX() + width - 1;
    }

    public int GetMinY()
    {
        return -(height / 2);
    }

    public int GetMaxY()
    {
        return GetMinY() + height - 1;
    }

    // =========================================================
    // COORDINATE CONVERSION
    // =========================================================

    private Vector2Int LogicalToArrayPosition(Vector2Int logicalPos)
    {
        return new Vector2Int(
            logicalPos.x - GetMinX(),
            logicalPos.y - GetMinY()
        );
    }

    private Vector2Int ArrayToLogicalPosition(Vector2Int arrayPos)
    {
        return new Vector2Int(
            arrayPos.x + GetMinX(),
            arrayPos.y + GetMinY()
        );
    }

    private Vector3Int LogicalToUnityCell(Vector2Int logicalPos)
    {
        return new Vector3Int(
            logicalPos.x + width / 2,
            logicalPos.y + height / 2,
            0
        );
    }

    private Vector2Int UnityCellToLogical(Vector3Int unityCell)
    {
        return new Vector2Int(
            unityCell.x - width / 2,
            unityCell.y - height / 2
        );
    }

    // =========================================================
    // BOARD ROTATION
    // =========================================================

    private bool IsGridControlledByBoard()
    {
        if (BoardViewController.Instance == null)
            return false;

        Transform board =
            BoardViewController.Instance.GetBoardTransform();

        return board != null &&
               gridTransform != null &&
               gridTransform.IsChildOf(board);
    }

    private Vector3 ConvertWorldToGridSpace(Vector3 worldPosition)
    {
        if (BoardViewController.Instance == null ||
            IsGridControlledByBoard())
        {
            return worldPosition;
        }

        Vector3 center =
            BoardViewController.Instance.GetRotationCenter();

        int rotation =
            BoardViewController.Instance.GetCurrentRotation();

        Quaternion inverseRotation = Quaternion.AngleAxis(
            -rotation,
            Vector3.forward
        );

        return center +
               inverseRotation * (worldPosition - center);
    }

    private Vector3 ConvertGridToWorldSpace(Vector3 gridWorldPosition)
    {
        if (BoardViewController.Instance == null ||
            IsGridControlledByBoard())
        {
            return gridWorldPosition;
        }

        Vector3 center =
            BoardViewController.Instance.GetRotationCenter();

        int rotation =
            BoardViewController.Instance.GetCurrentRotation();

        Quaternion rotationQuaternion = Quaternion.AngleAxis(
            rotation,
            Vector3.forward
        );

        return center +
               rotationQuaternion * (gridWorldPosition - center);
    }

    // =========================================================
    // WORLD TO GRID
    // =========================================================

    public Vector2Int WorldToGridPosition(Vector3 worldPosition)
    {
        if (grid == null)
            return Vector2Int.zero;

        Vector3 gridSpace =
            ConvertWorldToGridSpace(worldPosition);

        Vector3Int unityCell =
            grid.WorldToCell(gridSpace);

        return UnityCellToLogical(unityCell);
    }

    // =========================================================
    // GRID TO WORLD
    // =========================================================

    public Vector3 GridToWorldPosition(Vector2Int gridPosition)
    {
        if (grid == null)
            return Vector3.zero;

        Vector3Int unityCell =
            LogicalToUnityCell(gridPosition);

        Vector3 unrotatedWorld =
            grid.GetCellCenterWorld(unityCell);

        return ConvertGridToWorldSpace(unrotatedWorld);
    }

    // =========================================================
    // INSIDE GRID
    // =========================================================

    public bool IsInsideGrid(Vector2Int position)
    {
        int minX = GetMinX();
        int maxX = GetMaxX();
        int minY = GetMinY();
        int maxY = GetMaxY();

        if (position.x < minX || position.x > maxX ||
            position.y < minY || position.y > maxY)
        {
            return false;
        }

        return GridShapeEvaluator.IsCellInShape(
            position,
            gridShape,
            width,
            height,
            minRadius,
            maxRadius
        );
    }

    // =========================================================
    // CREATE FLOOR
    // =========================================================

    private void CreateFloor()
    {
        if (floorTilePrefab == null || floorTiles == null)
            return;

        int minX = GetMinX();
        int maxX = GetMaxX();
        int minY = GetMinY();
        int maxY = GetMaxY();

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int logicalPos =
                    new Vector2Int(x, y);

                if (!IsInsideGrid(logicalPos))
                    continue;

                Vector3 worldPos =
                    GridToWorldPosition(logicalPos);

                GameObject tile = Instantiate(
                    floorTilePrefab,
                    worldPos,
                    Quaternion.identity,
                    floorParent
                );

                tile.name = $"Floor_{x}_{y}";

                Vector2Int arrayPos =
                    LogicalToArrayPosition(logicalPos);

                if (IsArrayPositionValid(arrayPos, floorTiles))
                {
                    floorTiles[arrayPos.x, arrayPos.y] = tile;
                }
                else
                {
                    Destroy(tile);
                }
            }
        }
    }

    // =========================================================
    // FOOTPRINT SIZE
    // =========================================================

    public int GetUnitFootprintSize(GameObject unit)
    {
        if (unit == null)
            return 1;

        if (footprintSizeCache.TryGetValue(
            unit,
            out int cachedSize))
        {
            return cachedSize;
        }

        int size = 1;

        AttackUnit attackUnit =
            unit.GetComponent<AttackUnit>();

        if (attackUnit != null)
        {
            CharacterSO data =
                attackUnit.GetCharacterData();

            if (data != null)
                size = Mathf.Max(1, data.GetFootprintSize());
        }

        footprintSizeCache[unit] = size;

        if (size > maxCachedFootprintSize)
            maxCachedFootprintSize = size;

        return size;
    }

    // =========================================================
    // FOOTPRINT OFFSET
    // =========================================================

    private Vector2Int GetFootprintMinOffset(int size)
    {
        return new Vector2Int(
            -(size / 2),
            -(size / 2)
        );
    }

    // =========================================================
    // CELL IN UNIT FOOTPRINT
    // =========================================================

    public bool IsCellInUnitFootprint(
        GameObject unit,
        Vector2Int anchor,
        Vector2Int cell)
    {
        int size = GetUnitFootprintSize(unit);

        Vector2Int minOffset =
            GetFootprintMinOffset(size);

        return cell.x >= anchor.x + minOffset.x &&
               cell.x < anchor.x + minOffset.x + size &&
               cell.y >= anchor.y + minOffset.y &&
               cell.y < anchor.y + minOffset.y + size;
    }

    // =========================================================
    // FOOTPRINT INSIDE GRID
    // =========================================================

    public bool IsFootprintInsideGrid(
        GameObject unit,
        Vector2Int anchor)
    {
        int size = GetUnitFootprintSize(unit);

        Vector2Int minOffset =
            GetFootprintMinOffset(size);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int cell =
                    anchor + minOffset + new Vector2Int(x, y);

                if (!IsInsideGrid(cell))
                    return false;
            }
        }

        return true;
    }

    // =========================================================
    // FIND FOOTPRINT OCCUPANT
    // =========================================================

    private GameObject FindFootprintOccupant(
        Vector2Int position,
        GameObject ignoreUnit = null)
    {
        if (occupiedCells == null)
            return null;

        // While every unit is one tile big, nothing can reach into a
        // cell from a neighbouring tile, so there is nothing to look for.
        if (maxCachedFootprintSize <= 1)
            return null;

        int searchRadius =
            Mathf.Max(1, maxCachedFootprintSize);

        int minX = Mathf.Max(
            GetMinX(),
            position.x - searchRadius
        );

        int maxX = Mathf.Min(
            GetMaxX(),
            position.x + searchRadius
        );

        int minY = Mathf.Max(
            GetMinY(),
            position.y - searchRadius
        );

        int maxY = Mathf.Min(
            GetMaxY(),
            position.y + searchRadius
        );

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int anchor =
                    new Vector2Int(x, y);

                Vector2Int array =
                    LogicalToArrayPosition(anchor);

                if (!IsArrayPositionValid(array, occupiedCells))
                    continue;

                GameObject candidate =
                    occupiedCells[array.x, array.y];

                if (candidate == null ||
                    candidate == ignoreUnit ||
                    anchor == position)
                {
                    continue;
                }

                if (!candidate.activeInHierarchy)
                    continue;

                HealthManager health =
                    candidate.GetComponent<HealthManager>();

                if (health != null && health.IsDead())
                    continue;

                if (!IsCellInUnitFootprint(
                    candidate,
                    anchor,
                    position))
                {
                    continue;
                }

                if (!movingUnits.Contains(candidate) &&
                    WorldToGridPosition(
                        candidate.transform.position) != anchor)
                {
                    continue;
                }

                return candidate;
            }
        }

        return null;
    }

    // =========================================================
    // OCCUPANT VALIDATION
    // =========================================================

    private bool IsOccupantValid(
        GameObject occupant,
        Vector2Int position)
    {
        if (occupant == null)
            return false;

        if (!occupant.activeInHierarchy)
        {
            RemoveUnit(position);
            return false;
        }

        HealthManager health =
            occupant.GetComponent<HealthManager>();

        if (health != null && health.IsDead())
        {
            RemoveUnit(position);
            return false;
        }

        return true;
    }

    // =========================================================
    // REMOVE UNIT REFERENCES
    // =========================================================

    private void RemoveUnitReferences(GameObject unit)
    {
        if (unit == null || occupiedCells == null)
            return;

        int lenX = occupiedCells.GetLength(0);
        int lenY = occupiedCells.GetLength(1);

        for (int x = 0; x < lenX; x++)
        {
            for (int y = 0; y < lenY; y++)
            {
                if (occupiedCells[x, y] == unit)
                    occupiedCells[x, y] = null;
            }
        }
    }

    // =========================================================
    // IS CELL OCCUPIED
    // =========================================================

    public bool IsCellOccupied(Vector2Int position)
    {
        if (occupiedCells == null ||
            !IsInsideGrid(position))
        {
            return false;
        }

        GameObject footprintOccupant =
            FindFootprintOccupant(position);

        if (footprintOccupant != null)
            return true;

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
            return false;

        GameObject occupant =
            occupiedCells[array.x, array.y];

        return IsOccupantValid(occupant, position);
    }

    // =========================================================
    // GET UNIT AT
    // =========================================================

    public GameObject GetUnitAt(Vector2Int position)
    {
        if (occupiedCells == null ||
            !IsInsideGrid(position))
        {
            return null;
        }

        GameObject footprintOccupant =
            FindFootprintOccupant(position);

        if (footprintOccupant != null)
            return footprintOccupant;

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
            return null;

        GameObject unit =
            occupiedCells[array.x, array.y];

        if (!IsOccupantValid(unit, position))
            return null;

        if (movingUnits.Contains(unit))
            return unit;

        Vector2Int actualPosition =
            WorldToGridPosition(unit.transform.position);

        if (actualPosition == position)
            return unit;

        occupiedCells[array.x, array.y] = null;

        return null;
    }

    // =========================================================
    // GET UNIT GRID POSITION
    // =========================================================

    public Vector2Int GetUnitGridPosition(GameObject unit)
    {
        if (unit == null)
            return Vector2Int.zero;

        if (movingUnits.Contains(unit) &&
            occupiedCells != null)
        {
            int lenX = occupiedCells.GetLength(0);
            int lenY = occupiedCells.GetLength(1);

            for (int x = 0; x < lenX; x++)
            {
                for (int y = 0; y < lenY; y++)
                {
                    if (occupiedCells[x, y] == unit)
                    {
                        return ArrayToLogicalPosition(
                            new Vector2Int(x, y)
                        );
                    }
                }
            }
        }

        return WorldToGridPosition(unit.transform.position);
    }

    // =========================================================
    // CAN MOVE TO CELL
    // =========================================================

    public bool CanMoveToCell(
        GameObject unit,
        Vector2Int position)
    {
        if (unit == null ||
            !IsFootprintInsideGrid(unit, position))
        {
            return false;
        }

        int size = GetUnitFootprintSize(unit);

        Vector2Int minOffset =
            GetFootprintMinOffset(size);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int cell =
                    position + minOffset + new Vector2Int(x, y);

                if (HasHealthManagerObstacle(cell, unit))
                    return false;

                GameObject occupant =
                    GetUnitAt(cell);

                if (occupant != null && occupant != unit)
                    return false;
            }
        }

        return true;
    }

    // =========================================================
    // PLACE UNIT
    // =========================================================

    public bool PlaceUnit(
        GameObject unit,
        Vector2Int position,
        bool playSound = true)
    {
        if (unit == null ||
            occupiedCells == null ||
            !IsFootprintInsideGrid(unit, position))
        {
            return false;
        }

        int footprintSize =
            GetUnitFootprintSize(unit);

        Vector2Int footprintOffset =
            GetFootprintMinOffset(footprintSize);

        for (int fx = 0; fx < footprintSize; fx++)
        {
            for (int fy = 0; fy < footprintSize; fy++)
            {
                Vector2Int cell =
                    position +
                    footprintOffset +
                    new Vector2Int(fx, fy);

                if (IsWalkableObstacle(cell))
                    return false;

                if (HasHealthManagerObstacle(cell, unit))
                    return false;

                GameObject occupant =
                    GetUnitAt(cell);

                if (occupant != null && occupant != unit)
                    return false;
            }
        }

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
            return false;

        RemoveUnitReferences(unit);

        GameObject existing =
            occupiedCells[array.x, array.y];

        if (existing != null)
        {
            if (existing == unit)
            {
                SynchronizeUnitPosition(unit, position);
                return true;
            }

            if (IsOccupantValid(existing, position))
                return false;
        }

        occupiedCells[array.x, array.y] = unit;

        SynchronizeUnitPosition(unit, position);

        return true;
    }

    // =========================================================
    // SYNCHRONIZE UNIT POSITION
    // =========================================================

    private void SynchronizeUnitPosition(
        GameObject unit,
        Vector2Int position)
    {
        if (unit == null)
            return;

        UnitTilePin pin =
            unit.GetComponent<UnitTilePin>();

        if (pin != null)
            pin.SetTile(position);
        else
            unit.transform.position =
                GridToWorldPosition(position);
    }

    // =========================================================
    // ENSURE UNIT REGISTERED
    // =========================================================

    private bool EnsureUnitRegistered(
        GameObject unit,
        Vector2Int position)
    {
        if (unit == null ||
            occupiedCells == null ||
            !IsInsideGrid(position))
        {
            return false;
        }

        GetUnitFootprintSize(unit);

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
            return false;

        GameObject occupant =
            occupiedCells[array.x, array.y];

        if (occupant == unit)
            return true;

        if (occupant != null &&
            IsOccupantValid(occupant, position))
        {
            return false;
        }

        RemoveUnitReferences(unit);

        occupiedCells[array.x, array.y] = unit;

        return true;
    }

    // =========================================================
    // REMOVE UNIT BY POSITION
    // =========================================================

    public void RemoveUnit(Vector2Int position)
    {
        if (occupiedCells == null ||
            !IsInsideGrid(position))
        {
            return;
        }

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
            return;

        occupiedCells[array.x, array.y] = null;
    }

    // =========================================================
    // REMOVE UNIT BY GAMEOBJECT
    // =========================================================

    public void RemoveUnit(GameObject unit)
    {
        if (unit == null)
            return;

        movingUnits.Remove(unit);

        footprintSizeCache.Remove(unit);

        RemoveUnitReferences(unit);
    }

    // =========================================================
    // CLEANUP DEAD UNITS
    // =========================================================

    public void CleanupDeadUnits()
    {
        if (occupiedCells == null)
            return;

        int lenX = occupiedCells.GetLength(0);
        int lenY = occupiedCells.GetLength(1);

        for (int x = 0; x < lenX; x++)
        {
            for (int y = 0; y < lenY; y++)
            {
                GameObject unit =
                    occupiedCells[x, y];

                if (unit == null)
                    continue;

                Vector2Int logical =
                    ArrayToLogicalPosition(
                        new Vector2Int(x, y)
                    );

                IsOccupantValid(unit, logical);
            }
        }
    }

    // =========================================================
    // START MOVE UNIT
    // =========================================================

    public bool StartMoveUnit(
        GameObject unit,
        Vector2Int oldPosition,
        Vector2Int newPosition)
    {
        if (unit == null ||
            occupiedCells == null ||
            !IsInsideGrid(oldPosition) ||
            !IsInsideGrid(newPosition) ||
            oldPosition == newPosition)
        {
            return false;
        }

        if (!CanMoveToCell(unit, newPosition))
            return false;

        GetUnitFootprintSize(unit);

        Vector2Int oldArray =
            LogicalToArrayPosition(oldPosition);

        Vector2Int newArray =
            LogicalToArrayPosition(newPosition);

        if (!IsArrayPositionValid(oldArray, occupiedCells) ||
            !IsArrayPositionValid(newArray, occupiedCells))
        {
            return false;
        }

        GameObject oldOccupant =
            occupiedCells[oldArray.x, oldArray.y];

        if (oldOccupant != unit)
        {
            bool registered =
                EnsureUnitRegistered(unit, oldPosition);

            if (!registered)
                return false;
        }

        GameObject destinationOccupant =
            occupiedCells[newArray.x, newArray.y];

        if (destinationOccupant != null)
        {
            if (destinationOccupant != unit &&
                IsOccupantValid(destinationOccupant, newPosition))
            {
                return false;
            }

            if (destinationOccupant != null &&
                destinationOccupant != unit)
            {
                occupiedCells[newArray.x, newArray.y] = null;
            }
        }

        occupiedCells[oldArray.x, oldArray.y] = null;
        occupiedCells[newArray.x, newArray.y] = unit;

        movingUnits.Add(unit);

        return true;
    }

    // =========================================================
    // FINISH MOVE UNIT
    // =========================================================

    public void FinishMoveUnit(
        GameObject unit,
        Vector2Int position)
    {
        if (unit == null ||
            occupiedCells == null ||
            !IsInsideGrid(position))
        {
            if (unit != null)
                movingUnits.Remove(unit);

            return;
        }

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, occupiedCells))
        {
            movingUnits.Remove(unit);
            return;
        }

        if (occupiedCells[array.x, array.y] != unit)
        {
            movingUnits.Remove(unit);
            return;
        }

        UnitTilePin pin =
            unit.GetComponent<UnitTilePin>();

        if (pin != null)
            pin.UpdateTileAfterMovement(position);
        else
            unit.transform.position =
                GridToWorldPosition(position);

        movingUnits.Remove(unit);
    }

    // =========================================================
    // IS UNIT MOVING
    // =========================================================

    public bool IsUnitMoving(GameObject unit)
    {
        return unit != null && movingUnits.Contains(unit);
    }

    // =========================================================
    // MOVE UNIT
    // =========================================================

    public bool MoveUnit(
        GameObject unit,
        Vector2Int oldPosition,
        Vector2Int newPosition)
    {
        if (!StartMoveUnit(
            unit,
            oldPosition,
            newPosition))
        {
            return false;
        }

        FinishMoveUnit(unit, newPosition);

        return true;
    }

    // =========================================================
    // GET RANDOM FREE CELL
    // =========================================================

    // =========================================================
    // GET RANDOM FREE CELL
    // =========================================================

    public bool TryGetRandomFreeCell(
        out Vector2Int position)
    {
        return TryGetCentreWeightedFreeCell(
            out position,
            0f
        );
    }

    // =========================================================
    // CENTRE / EDGE WEIGHTED FREE CELL
    // =========================================================

    public bool TryGetCentreWeightedFreeCell(
        out Vector2Int position,
        float centreWeight)
    {
        position = Vector2Int.zero;

        if (occupiedCells == null)
            return false;

        int minX = GetMinX();
        int maxX = GetMaxX();

        int minY = GetMinY();
        int maxY = GetMaxY();

        List<Vector2Int> freeCells =
            new List<Vector2Int>();

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int cell =
                    new Vector2Int(x, y);

                if (!IsInsideGrid(cell))
                    continue;

                if (IsWalkableObstacle(cell))
                    continue;

                if (IsCellOccupied(cell))
                    continue;

                if (HasHealthManagerObstacle(cell))
                    continue;

                freeCells.Add(cell);
            }
        }

        if (freeCells.Count == 0)
            return false;

        if (freeCells.Count == 1 || Mathf.Approximately(centreWeight, 0f))
        {
            position = freeCells[
                UnityEngine.Random.Range(0, freeCells.Count)
            ];

            return true;
        }

        Vector2 centre = new Vector2(
            (minX + maxX) * 0.5f,
            (minY + maxY) * 0.5f
        );

        // Find the maximum possible distance from the centre
        // using the actual grid shape, not just free cells.
        float maxDistance = 0f;

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                Vector2Int cell =
                    new Vector2Int(x, y);

                if (!IsInsideGrid(cell))
                    continue;

                float distance = Vector2.Distance(
                    cell,
                    centre
                );

                maxDistance = Mathf.Max(
                    maxDistance,
                    distance
                );
            }
        }

        if (maxDistance <= 0f)
        {
            position = freeCells[
                UnityEngine.Random.Range(0, freeCells.Count)
            ];

            return true;
        }

        float totalWeight = 0f;

        float[] weights = new float[freeCells.Count];

        // Clamp the preference to the Inspector range.
        float preference = Mathf.Clamp(
            centreWeight,
            -2f,
            2f
        );

        float strength = Mathf.Abs(preference);

        for (int i = 0; i < freeCells.Count; i++)
        {
            Vector2Int cell = freeCells[i];

            // 0 = dead centre.
            // 1 = furthest possible edge.
            float distance = Vector2.Distance(
                cell,
                centre
            );

            float edgeness = Mathf.Clamp01(
                distance / maxDistance
            );

            // Positive preference:
            // Centre gets the highest weight.
            //
            // Negative preference:
            // Edges get the highest weight.

            float preferenceFactor = preference >= 0f
                ? 1f - edgeness
                : edgeness;

            // Gradual linear probability distribution.
            // At strength 2, preferred positions have
            // up to 3x the weight of the opposite positions.
            float weight =
                1f + strength * preferenceFactor;

            weights[i] = weight;

            totalWeight += weight;
        }

        // Random weighted selection.
        float roll =
            UnityEngine.Random.value * totalWeight;

        for (int i = 0; i < freeCells.Count; i++)
        {
            roll -= weights[i];

            if (roll <= 0f)
            {
                position = freeCells[i];
                return true;
            }
        }

        position = freeCells[freeCells.Count - 1];

        return true;
    }


    private static Vector2Int PickCentreWeightedCell(
        List<Vector2Int> cells,
        Vector2 centre,
        float centreWeight)
    {
        float maxDistance = 0f;

        for (int i = 0; i < cells.Count; i++)
        {
            maxDistance = Mathf.Max(
                maxDistance,
                Vector2.Distance(cells[i], centre));
        }

        if (maxDistance <= 0f)
            return cells[UnityEngine.Random.Range(0, cells.Count)];

        float[] weights = new float[cells.Count];
        float totalWeight = 0f;

        for (int i = 0; i < cells.Count; i++)
        {
            // 1 at the edge, 0 at the centre.
            float edgeness =
                Vector2.Distance(cells[i], centre) / maxDistance;

            weights[i] = 1f + centreWeight * (1f - edgeness);
            totalWeight += weights[i];
        }

        float roll = UnityEngine.Random.value * totalWeight;

        for (int i = 0; i < cells.Count; i++)
        {
            roll -= weights[i];

            if (roll <= 0f)
                return cells[i];
        }

        return cells[cells.Count - 1];
    }

    // =========================================================
    // GET FLOOR TILE
    // =========================================================

    public GameObject GetFloorTile(Vector2Int position)
    {
        if (floorTiles == null ||
            !IsInsideGrid(position))
        {
            return null;
        }

        Vector2Int array =
            LogicalToArrayPosition(position);

        if (!IsArrayPositionValid(array, floorTiles))
            return null;

        return floorTiles[array.x, array.y];
    }

    // =========================================================
    // GET DISTANCE
    // =========================================================

    public int GetDistance(
        Vector2Int a,
        Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) +
               Mathf.Abs(a.y - b.y);
    }

    // =========================================================
    // GET WIDTH
    // =========================================================

    public int GetWidth()
    {
        return width;
    }

    // =========================================================
    // GET HEIGHT
    // =========================================================

    public int GetHeight()
    {
        return height;
    }

    // =========================================================
    // GET SHAPE
    // =========================================================

    public GridShapeType GetShape()
    {
        return gridShape;
    }

    // =========================================================
    // GET GRID
    // =========================================================

    public Grid GetGrid()
    {
        return grid;
    }

    // =========================================================
    // GET HIGHLIGHT MANAGER
    // =========================================================

    public GridHighlightManager GetHighlightManager()
    {
        return highlightManager;
    }

    // =========================================================
    // GET MIN RADIUS
    // =========================================================

    public int GetMinRadius()
    {
        return minRadius;
    }

    // =========================================================
    // GET MAX RADIUS
    // =========================================================

    public int GetMaxRadius()
    {
        return maxRadius;
    }

    // =========================================================
    // IS INITIALIZED
    // =========================================================

    public bool IsInitialized()
    {
        return initialized;
    }

    // =========================================================
    // GIZMOS
    // =========================================================

    private void OnDrawGizmos()
    {
        if (!showGridGizmos)
            return;

        if (grid == null)
            grid = GetComponent<Grid>();

        if (grid == null)
            return;

        Gizmos.color = Color.gray;

        int minX = GetMinX();
        int maxX = GetMaxX();

        int minY = GetMinY();
        int maxY = GetMaxY();

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                if (!IsInsideGrid(new Vector2Int(x, y)))
                    continue;

                Vector3 bl = GetLogicalGridCorner(x, y);
                Vector3 br = GetLogicalGridCorner(x + 1, y);
                Vector3 tr = GetLogicalGridCorner(x + 1, y + 1);
                Vector3 tl = GetLogicalGridCorner(x, y + 1);

                Gizmos.DrawLine(bl, br);
                Gizmos.DrawLine(br, tr);
                Gizmos.DrawLine(tr, tl);
                Gizmos.DrawLine(tl, bl);
            }
        }

        if (showCenterGizmo)
        {
            Gizmos.color = Color.yellow;

            Vector3 center =
                GridToWorldPosition(Vector2Int.zero);

            Gizmos.DrawSphere(center, 0.15f);

            Gizmos.DrawLine(
                center + Vector3.left * 0.5f,
                center + Vector3.right * 0.5f
            );

            Gizmos.DrawLine(
                center + Vector3.down * 0.5f,
                center + Vector3.up * 0.5f
            );
        }
    }

    // =========================================================
    // GET LOGICAL GRID CORNER
    // =========================================================

    private Vector3 GetLogicalGridCorner(int x, int y)
    {
        Vector3Int cell = new Vector3Int(
            x + width / 2,
            y + height / 2,
            0
        );

        return ConvertGridToWorldSpace(
            grid.CellToWorld(cell)
        );
    }
}

