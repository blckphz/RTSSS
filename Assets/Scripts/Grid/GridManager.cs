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
        int minY = -(height / 2);

        if (position.x < minX || position.x > minX + width - 1 ||
            position.y < minY || position.y > minY + height - 1)
        {
            return false;
        }

        int distanceSq = position.x * position.x + position.y * position.y;

        switch (shapeType)
        {
            case GridShapeType.Box:
                return true;

            case GridShapeType.Circle:
                float circleRadius = Mathf.Min(width, height) / 2f;
                return distanceSq <= circleRadius * circleRadius;

            case GridShapeType.Manhattan:
                return Mathf.Abs(position.x) + Mathf.Abs(position.y) <= Mathf.Min(width, height) / 2;

            case GridShapeType.Pyramid:
                {
                    // 11x11: 5 rows, from y = 2 down to y = -2, one tile
                    // wider on each side per row going down.
                    int rows = Mathf.Min(width, height) / 2;

                    if (rows < 1)
                        return false;

                    int topY = rows / 2;
                    int bottomY = topY - rows + 1;

                    if (position.y > topY || position.y < bottomY)
                        return false;

                    int halfWidth = Mathf.Min(topY - position.y, (width - 1) / 2);

                    return position.x >= -halfWidth && position.x <= halfWidth;
                }

            case GridShapeType.Donut:
                return distanceSq >= minRadius * minRadius && distanceSq <= maxRadius * maxRadius;

            default:
                return false;
        }
    }
}

public class GridManager : MonoBehaviour
{
    [Header("Grid References")]
    [SerializeField] private Grid grid;
    [SerializeField] private GameObject floorTilePrefab;
    [SerializeField] private Transform floorParent;

    [Header("Grid Configuration")]
    [SerializeField, Min(1)] private int width = 11;
    [SerializeField, Min(1)] private int height = 11;
    [SerializeField] private GridShapeType gridShape = GridShapeType.Box;

    private int minRadius = 2;
    private int maxRadius = 5;

    [Header("Grid Centering")]
    [SerializeField] private bool centerGridAtWorldOrigin = true;

    [Header("Highlight Manager")]
    [SerializeField] private GridHighlightManager highlightManager;

    [Header("Tide Push Juice")]
    [Tooltip("Hop and splash for units the tide pushes off a flooded tile.")]
    [SerializeField] private TidePushEffect.Settings tidePushEffect =
        new TidePushEffect.Settings();

    // Logical positions are centred on (0,0); arrays start at (0,0).
    private GameObject[,] occupiedCells;
    private GameObject[,] floorTiles;

    private Transform gridTransform;
    private bool initialized;

    private readonly HashSet<GameObject> movingUnits = new HashSet<GameObject>();
    private readonly HashSet<Vector2Int> walkableObstacleCells = new HashSet<Vector2Int>();
    private readonly HashSet<HealthManager> healthManagedObjects = new HashSet<HealthManager>();

    // Size per unit, with the AttackUnit and character it was read
    // from: a unit that gets another character (spawned from a prefab
    // and then given a boss, or a transform form) is measured again.
    private struct FootprintEntry
    {
        public AttackUnit unit;
        public CharacterSO character;
        public int size;
    }

    private readonly Dictionary<GameObject, FootprintEntry> footprintSizeCache =
        new Dictionary<GameObject, FootprintEntry>();

    private int maxCachedFootprintSize = 1;

    private GridHighlightBrain cachedHighlightBrain;

    private Vector3 originalGridLocalPosition;
    private bool originalGridPositionCached;

    public event Action OnGridChanged;

    // ---------------------------------------------------------------
    // Setup and resizing

    private void Awake()
    {
        Initialize();
        RegisterExistingHealthManagers();
    }

    private void Initialize()
    {
        if (!PrepareGridTransform() || width < 1 || height < 1)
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

    private bool PrepareGridTransform()
    {
        if (grid == null)
            grid = GetComponent<Grid>();

        if (grid == null)
            return false;

        if (gridTransform == null)
            gridTransform = grid.transform;

        if (!originalGridPositionCached)
        {
            originalGridLocalPosition = gridTransform.localPosition;
            originalGridPositionCached = true;
        }

        return true;
    }

    public void SetGridDimensions(int newWidth, int newHeight, bool destroyInvalidUnits = true)
    {
        SetGridShape(gridShape, newWidth, newHeight, minRadius, maxRadius, destroyInvalidUnits);
    }

    public void SetGridSizeAndShape(
        GridShapeType newShape,
        int newWidth,
        int newHeight,
        bool destroyInvalidUnits = true)
    {
        SetGridShape(newShape, newWidth, newHeight, minRadius, maxRadius, destroyInvalidUnits);
    }

    public void SetGridShape(
        GridShapeType newShape,
        int newWidth = -1,
        int newHeight = -1,
        int newMinRadius = -1,
        int newMaxRadius = -1,
        bool destroyInvalidUnits = true,
        bool pushInvalidUnits = false)
    {
        if (newWidth > 0) width = newWidth;
        if (newHeight > 0) height = newHeight;
        if (newMinRadius >= 0) minRadius = newMinRadius;
        if (newMaxRadius > 0) maxRadius = newMaxRadius;

        gridShape = newShape;

        if (!PrepareGridTransform())
            return;

        ClearGridHighlights();

        GameObject[,] previousOccupants = occupiedCells;

        ClearFloorTiles();

        occupiedCells = new GameObject[width, height];
        floorTiles = new GameObject[width, height];

        CenterGrid();
        CreateFloor();

        if (previousOccupants != null)
            RestorePreviousOccupants(previousOccupants, destroyInvalidUnits, pushInvalidUnits);

        walkableObstacleCells.RemoveWhere(cell => !IsInsideGrid(cell));

        initialized = true;

        NotifyGridChanged();
    }

    private void RestorePreviousOccupants(
        GameObject[,] previousOccupants,
        bool destroyInvalidUnits,
        bool pushInvalidUnits)
    {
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

                Vector2Int logicalPos = new Vector2Int(oldMinX + x, oldMinY + y);

                // A big unit (3x3 boss) whose anchor is still on the
                // board but whose body now hangs over the edge is
                // treated like any other unit that lost its tile.
                bool keeps = IsInsideGrid(logicalPos) && IsFootprintInsideGrid(unit, logicalPos);

                if (keeps && TryGetArray(logicalPos, out Vector2Int array))
                {
                    GameObject existing = occupiedCells[array.x, array.y];

                    if (existing == null || existing == unit)
                    {
                        occupiedCells[array.x, array.y] = unit;
                        SynchronizeUnitPosition(unit, logicalPos);
                        continue;
                    }
                }

                RemoveOrDisplaceUnit(
                    unit, logicalPos, destroyInvalidUnits, pushInvalidUnits,
                    displacedUnits, displacedFrom);
            }
        }

        PushDisplacedUnits(displacedUnits, displacedFrom, destroyInvalidUnits);
    }

    // Used when the tide shrinks the board: units (anything with an
    // AttackUnit) on a tile that is gone are pushed to the closest
    // free tile instead of being destroyed. Other objects, such as
    // obstacles, are still removed as before.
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

        if (pushInvalidUnits && unit.GetComponent<AttackUnit>() != null)
        {
            if (!displacedUnits.Contains(unit))
            {
                displacedUnits.Add(unit);
                displacedFrom.Add(oldPosition);
            }

            return;
        }

        DiscardUnit(unit, destroyInvalidUnits);
    }

    private static void DiscardUnit(GameObject unit, bool destroy)
    {
        if (destroy)
            Destroy(unit);
        else
            unit.SetActive(false);
    }

    private void PushDisplacedUnits(
        List<GameObject> displacedUnits,
        List<Vector2Int> displacedFrom,
        bool destroyInvalidUnits)
    {
        if (displacedUnits.Count == 0)
            return;

        // Biggest units first, so they still find a spot that fits.
        List<int> order = new List<int>();

        for (int i = 0; i < displacedUnits.Count; i++)
            order.Add(i);

        order.Sort((a, b) =>
            GetUnitFootprintSize(displacedUnits[b]).CompareTo(GetUnitFootprintSize(displacedUnits[a])));

        foreach (int index in order)
        {
            GameObject unit = displacedUnits[index];

            if (unit == null)
                continue;

            // Where the unit is drawn before it is pushed.
            Vector3 fromWorldPosition = unit.transform.position;

            if (TryPushToClosestFreeTile(unit, displacedFrom[index], out Vector2Int to))
            {
                AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

                if (attackUnit != null)
                    attackUnit.SetLogicalGridPosition(to);

                TidePushEffect.Play(unit, fromWorldPosition, tidePushEffect);
                continue;
            }

            DiscardUnit(unit, destroyInvalidUnits);
        }
    }

    private bool TryPushToClosestFreeTile(GameObject unit, Vector2Int origin, out Vector2Int result)
    {
        result = origin;

        List<Vector2Int> candidates = new List<Vector2Int>();
        CollectCells(candidates);

        // Closest first: straight-line distance, then steps.
        candidates.Sort((a, b) =>
        {
            int distance = (a - origin).sqrMagnitude.CompareTo((b - origin).sqrMagnitude);

            return distance != 0
                ? distance
                : GetDistance(a, origin).CompareTo(GetDistance(b, origin));
        });

        foreach (Vector2Int candidate in candidates)
        {
            // PlaceUnit checks the footprint, other units and
            // obstacles, and only places the unit when it fits.
            if (PlaceUnit(unit, candidate, false))
            {
                result = candidate;
                return true;
            }
        }

        return false;
    }

    private void ClearFloorTiles()
    {
        if (floorTiles == null)
            return;

        foreach (GameObject tile in floorTiles)
        {
            if (tile != null)
                Destroy(tile);
        }

        floorTiles = null;
    }

    private void ClearGridHighlights()
    {
        if (highlightManager == null && gridTransform != null)
            highlightManager = gridTransform.GetComponent<GridHighlightManager>();

        if (highlightManager != null)
            highlightManager.ClearAllHighlights();

        GridHighlightBrain highlightBrain = GetHighlightBrain();

        if (highlightBrain != null)
            highlightBrain.ClearAllHighlights();
    }

    private void NotifyGridChanged()
    {
        OnGridChanged?.Invoke();

        GridHighlightBrain highlightBrain = GetHighlightBrain();

        if (highlightBrain != null)
            highlightBrain.ResetForNewEncounter();
    }

    private GridHighlightBrain GetHighlightBrain()
    {
        if (cachedHighlightBrain == null)
            cachedHighlightBrain = FindFirstObjectByType<GridHighlightBrain>();

        return cachedHighlightBrain;
    }

    private void CenterGrid()
    {
        if (!centerGridAtWorldOrigin || grid == null)
            return;

        gridTransform.localPosition = originalGridLocalPosition;

        Vector3 centerWorld = grid.GetCellCenterWorld(new Vector3Int(width / 2, height / 2, 0));

        gridTransform.localPosition =
            originalGridLocalPosition - gridTransform.InverseTransformVector(centerWorld);
    }

    private void CreateFloor()
    {
        if (floorTilePrefab == null || floorTiles == null)
            return;

        for (int x = GetMinX(); x <= GetMaxX(); x++)
        {
            for (int y = GetMinY(); y <= GetMaxY(); y++)
            {
                Vector2Int logicalPos = new Vector2Int(x, y);

                if (!TryGetArray(logicalPos, out Vector2Int array))
                    continue;

                GameObject tile = Instantiate(
                    floorTilePrefab,
                    GridToWorldPosition(logicalPos),
                    Quaternion.identity,
                    floorParent);

                tile.name = $"Floor_{x}_{y}";
                floorTiles[array.x, array.y] = tile;
            }
        }
    }

    // Every tile of the board's shape.
    private void CollectCells(List<Vector2Int> cells)
    {
        for (int x = GetMinX(); x <= GetMaxX(); x++)
        {
            for (int y = GetMinY(); y <= GetMaxY(); y++)
            {
                Vector2Int cell = new Vector2Int(x, y);

                if (IsInsideGrid(cell))
                    cells.Add(cell);
            }
        }
    }

    // ---------------------------------------------------------------
    // Obstacles

    public void RegisterHealthManager(HealthManager healthManager)
    {
        if (healthManager != null)
            healthManagedObjects.Add(healthManager);
    }

    public void UnregisterHealthManager(HealthManager healthManager)
    {
        if (healthManager != null)
            healthManagedObjects.Remove(healthManager);
    }

    private void RegisterExistingHealthManagers()
    {
        HealthManager[] managers = FindObjectsByType<HealthManager>(
            FindObjectsInactive.Exclude,
            FindObjectsSortMode.None);

        foreach (HealthManager manager in managers)
            RegisterHealthManager(manager);
    }

    public bool HasHealthManagerObstacle(Vector2Int position, GameObject ignoreObject = null)
    {
        if (!IsInsideGrid(position))
            return false;

        bool foundDestroyed = false;
        bool blocked = false;

        foreach (HealthManager healthManager in healthManagedObjects)
        {
            if (healthManager == null)
            {
                foundDestroyed = true;
                continue;
            }

            if (!healthManager.isActiveAndEnabled || healthManager.IsDead())
                continue;

            GameObject obstacle = healthManager.gameObject;

            if (!obstacle.activeInHierarchy || obstacle == ignoreObject)
                continue;

            // Cheap position test first: this runs for every tile
            // checked, against every object with health.
            Vector2Int obstacleAnchor = WorldToGridPosition(obstacle.transform.position);

            if (!IsCellInUnitFootprint(obstacle, obstacleAnchor, position))
                continue;

            UnitTilePin obstaclePin = obstacle.GetComponent<UnitTilePin>();

            if (obstaclePin != null && obstaclePin.IsWalkable)
                continue;

            if (GetUnitAt(position) == obstacle)
                continue;

            blocked = true;
            break;
        }

        // Objects destroyed without unregistering stayed in the set.
        if (foundDestroyed)
            healthManagedObjects.RemoveWhere(h => h == null);

        return blocked;
    }

    public bool RegisterWalkableObstacle(Vector2Int position, GameObject ignoreObject = null)
    {
        if (!IsInsideGrid(position) ||
            walkableObstacleCells.Contains(position) ||
            IsCellOccupied(position) ||
            HasHealthManagerObstacle(position, ignoreObject))
        {
            return false;
        }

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

    // ---------------------------------------------------------------
    // Coordinates

    public int GetMinX() => -(width / 2);
    public int GetMaxX() => GetMinX() + width - 1;
    public int GetMinY() => -(height / 2);
    public int GetMaxY() => GetMinY() + height - 1;

    private Vector2Int LogicalToArrayPosition(Vector2Int logicalPos)
    {
        return new Vector2Int(logicalPos.x - GetMinX(), logicalPos.y - GetMinY());
    }

    private Vector2Int ArrayToLogicalPosition(Vector2Int arrayPos)
    {
        return new Vector2Int(arrayPos.x + GetMinX(), arrayPos.y + GetMinY());
    }

    // The array index of a tile on the board's shape.
    private bool TryGetArray(Vector2Int logicalPos, out Vector2Int array)
    {
        array = LogicalToArrayPosition(logicalPos);

        return occupiedCells != null &&
               IsInsideGrid(logicalPos) &&
               array.x >= 0 && array.x < occupiedCells.GetLength(0) &&
               array.y >= 0 && array.y < occupiedCells.GetLength(1);
    }

    private Vector3Int LogicalToUnityCell(Vector2Int logicalPos)
    {
        return new Vector3Int(logicalPos.x + width / 2, logicalPos.y + height / 2, 0);
    }

    private Vector2Int UnityCellToLogical(Vector3Int unityCell)
    {
        return new Vector2Int(unityCell.x - width / 2, unityCell.y - height / 2);
    }

    // The board view can rotate the world around the grid; when the
    // grid isn't a child of the rotated board, undo / apply that turn.
    private Vector3 RotateForBoard(Vector3 position, bool toGridSpace)
    {
        BoardViewController board = BoardViewController.Instance;

        if (board == null)
            return position;

        Transform boardTransform = board.GetBoardTransform();

        if (boardTransform != null && gridTransform != null && gridTransform.IsChildOf(boardTransform))
            return position;

        Vector3 center = board.GetRotationCenter();
        float angle = toGridSpace ? -board.GetCurrentRotation() : board.GetCurrentRotation();

        return center + Quaternion.AngleAxis(angle, Vector3.forward) * (position - center);
    }

    public Vector2Int WorldToGridPosition(Vector3 worldPosition)
    {
        if (grid == null)
            return Vector2Int.zero;

        return UnityCellToLogical(grid.WorldToCell(RotateForBoard(worldPosition, true)));
    }

    public Vector3 GridToWorldPosition(Vector2Int gridPosition)
    {
        if (grid == null)
            return Vector3.zero;

        return RotateForBoard(grid.GetCellCenterWorld(LogicalToUnityCell(gridPosition)), false);
    }

    public bool IsInsideGrid(Vector2Int position)
    {
        // The shape test checks the bounds first.
        return GridShapeEvaluator.IsCellInShape(position, gridShape, width, height, minRadius, maxRadius);
    }

    public int GetDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    // ---------------------------------------------------------------
    // Footprints (1x1 units, 3x3 bosses)

    public int GetUnitFootprintSize(GameObject unit)
    {
        if (unit == null)
            return 1;

        // Same character as when it was measured: still right.
        if (footprintSizeCache.TryGetValue(unit, out FootprintEntry cached) &&
            (cached.unit == null || cached.unit.GetCharacterData() == cached.character))
        {
            return cached.size;
        }

        AttackUnit attackUnit = unit.GetComponent<AttackUnit>();
        CharacterSO data = attackUnit != null ? attackUnit.GetCharacterData() : null;
        int size = data != null ? Mathf.Max(1, data.GetFootprintSize()) : 1;

        footprintSizeCache[unit] = new FootprintEntry { unit = attackUnit, character = data, size = size };
        maxCachedFootprintSize = Mathf.Max(maxCachedFootprintSize, size);

        return size;
    }

    private static Vector2Int FootprintMin(int size, Vector2Int anchor)
    {
        return anchor - new Vector2Int(size / 2, size / 2);
    }

    public bool IsCellInUnitFootprint(GameObject unit, Vector2Int anchor, Vector2Int cell)
    {
        int size = GetUnitFootprintSize(unit);
        Vector2Int min = FootprintMin(size, anchor);

        return cell.x >= min.x && cell.x < min.x + size &&
               cell.y >= min.y && cell.y < min.y + size;
    }

    // Every tile a unit covers when it stands on "anchor"
    // (1 tile for normal units, 9 for a 3x3 boss).
    public void GetFootprintCells(GameObject unit, Vector2Int anchor, List<Vector2Int> cells)
    {
        GetFootprintCells(GetUnitFootprintSize(unit), anchor, cells);
    }

    public void GetFootprintCells(int size, Vector2Int anchor, List<Vector2Int> cells)
    {
        cells.Clear();

        size = Mathf.Max(1, size);
        Vector2Int min = FootprintMin(size, anchor);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
                cells.Add(min + new Vector2Int(x, y));
        }
    }

    // True when a unit of this size could stand on "anchor": every tile
    // it would cover is on the board, empty and not an obstacle.
    // Used before spawning (summons, hatchlings), when there is no unit
    // object yet to ask.
    public bool IsAreaFree(Vector2Int anchor, int size, GameObject ignoreObject = null)
    {
        return IsAreaClear(Mathf.Max(1, size), anchor, ignoreObject, true);
    }

    public bool IsFootprintInsideGrid(GameObject unit, Vector2Int anchor)
    {
        int size = GetUnitFootprintSize(unit);
        Vector2Int min = FootprintMin(size, anchor);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                if (!IsInsideGrid(min + new Vector2Int(x, y)))
                    return false;
            }
        }

        return true;
    }

    // Every tile of the area is on the board, has no other unit and no
    // obstacle with health. Walkable obstacles (eggs, traps) only count
    // when checkWalkableObstacles is set.
    private bool IsAreaClear(int size, Vector2Int anchor, GameObject ignoreObject, bool checkWalkableObstacles)
    {
        Vector2Int min = FootprintMin(size, anchor);

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int cell = min + new Vector2Int(x, y);

                if (!IsInsideGrid(cell) ||
                    (checkWalkableObstacles && IsWalkableObstacle(cell)) ||
                    HasHealthManagerObstacle(cell, ignoreObject))
                {
                    return false;
                }

                GameObject occupant = GetUnitAt(cell);

                if (occupant != null && occupant != ignoreObject)
                    return false;
            }
        }

        return true;
    }

    // A big unit is stored only on its anchor tile; this finds the unit
    // whose body covers "position" from a neighbouring anchor.
    private GameObject FindFootprintOccupant(Vector2Int position, GameObject ignoreUnit = null)
    {
        // While every unit is one tile big, nothing can reach into a
        // cell from a neighbouring tile, so there is nothing to look for.
        if (occupiedCells == null || maxCachedFootprintSize <= 1)
            return null;

        int radius = maxCachedFootprintSize;

        for (int x = Mathf.Max(GetMinX(), position.x - radius); x <= Mathf.Min(GetMaxX(), position.x + radius); x++)
        {
            for (int y = Mathf.Max(GetMinY(), position.y - radius); y <= Mathf.Min(GetMaxY(), position.y + radius); y++)
            {
                Vector2Int anchor = new Vector2Int(x, y);

                if (anchor == position || !TryGetArray(anchor, out Vector2Int array))
                    continue;

                GameObject candidate = occupiedCells[array.x, array.y];

                if (candidate == null || candidate == ignoreUnit || !candidate.activeInHierarchy)
                    continue;

                HealthManager health = candidate.GetComponent<HealthManager>();

                if (health != null && health.IsDead())
                    continue;

                if (!IsCellInUnitFootprint(candidate, anchor, position))
                    continue;

                if (!movingUnits.Contains(candidate) &&
                    WorldToGridPosition(candidate.transform.position) != anchor)
                {
                    continue;
                }

                return candidate;
            }
        }

        return null;
    }

    // ---------------------------------------------------------------
    // Units

    // False (and the cell cleared) for inactive or dead occupants.
    private bool IsOccupantValid(GameObject occupant, Vector2Int position)
    {
        if (occupant == null)
            return false;

        HealthManager health = occupant.activeInHierarchy ? occupant.GetComponent<HealthManager>() : null;

        if (!occupant.activeInHierarchy || (health != null && health.IsDead()))
        {
            RemoveUnit(position);
            return false;
        }

        return true;
    }

    private void RemoveUnitReferences(GameObject unit)
    {
        if (unit == null || occupiedCells == null)
            return;

        for (int x = 0; x < occupiedCells.GetLength(0); x++)
        {
            for (int y = 0; y < occupiedCells.GetLength(1); y++)
            {
                if (occupiedCells[x, y] == unit)
                    occupiedCells[x, y] = null;
            }
        }
    }

    public bool IsCellOccupied(Vector2Int position)
    {
        if (!TryGetArray(position, out Vector2Int array))
            return false;

        if (FindFootprintOccupant(position) != null)
            return true;

        return IsOccupantValid(occupiedCells[array.x, array.y], position);
    }

    public GameObject GetUnitAt(Vector2Int position)
    {
        if (!TryGetArray(position, out Vector2Int array))
            return null;

        GameObject footprintOccupant = FindFootprintOccupant(position);

        if (footprintOccupant != null)
            return footprintOccupant;

        GameObject unit = occupiedCells[array.x, array.y];

        if (!IsOccupantValid(unit, position))
            return null;

        if (movingUnits.Contains(unit) || WorldToGridPosition(unit.transform.position) == position)
            return unit;

        // Stale entry: the unit is somewhere else now.
        occupiedCells[array.x, array.y] = null;
        return null;
    }

    public Vector2Int GetUnitGridPosition(GameObject unit)
    {
        if (unit == null)
            return Vector2Int.zero;

        // A walking unit already owns its destination tile.
        if (movingUnits.Contains(unit) && occupiedCells != null)
        {
            for (int x = 0; x < occupiedCells.GetLength(0); x++)
            {
                for (int y = 0; y < occupiedCells.GetLength(1); y++)
                {
                    if (occupiedCells[x, y] == unit)
                        return ArrayToLogicalPosition(new Vector2Int(x, y));
                }
            }
        }

        return WorldToGridPosition(unit.transform.position);
    }

    public bool CanMoveToCell(GameObject unit, Vector2Int position)
    {
        return unit != null &&
               IsFootprintInsideGrid(unit, position) &&
               IsAreaClear(GetUnitFootprintSize(unit), position, unit, false);
    }

    public bool PlaceUnit(GameObject unit, Vector2Int position, bool playSound = true)
    {
        if (unit == null ||
            occupiedCells == null ||
            !IsFootprintInsideGrid(unit, position) ||
            !IsAreaClear(GetUnitFootprintSize(unit), position, unit, true) ||
            !TryGetArray(position, out Vector2Int array))
        {
            return false;
        }

        RemoveUnitReferences(unit);

        GameObject existing = occupiedCells[array.x, array.y];

        if (existing != null && existing != unit && IsOccupantValid(existing, position))
            return false;

        occupiedCells[array.x, array.y] = unit;
        SynchronizeUnitPosition(unit, position);

        return true;
    }

    private void SynchronizeUnitPosition(GameObject unit, Vector2Int position)
    {
        if (unit == null)
            return;

        UnitTilePin pin = unit.GetComponent<UnitTilePin>();

        if (pin != null)
            pin.SetTile(position);
        else
            unit.transform.position = GridToWorldPosition(position);
    }

    private bool EnsureUnitRegistered(GameObject unit, Vector2Int position)
    {
        if (unit == null || !TryGetArray(position, out Vector2Int array))
            return false;

        GetUnitFootprintSize(unit);

        GameObject occupant = occupiedCells[array.x, array.y];

        if (occupant == unit)
            return true;

        if (occupant != null && IsOccupantValid(occupant, position))
            return false;

        RemoveUnitReferences(unit);
        occupiedCells[array.x, array.y] = unit;

        return true;
    }

    public void RemoveUnit(Vector2Int position)
    {
        if (TryGetArray(position, out Vector2Int array))
            occupiedCells[array.x, array.y] = null;
    }

    public void RemoveUnit(GameObject unit)
    {
        if (unit == null)
            return;

        movingUnits.Remove(unit);
        footprintSizeCache.Remove(unit);
        RemoveUnitReferences(unit);
    }

    public void CleanupDeadUnits()
    {
        if (occupiedCells == null)
            return;

        for (int x = 0; x < occupiedCells.GetLength(0); x++)
        {
            for (int y = 0; y < occupiedCells.GetLength(1); y++)
            {
                if (occupiedCells[x, y] != null)
                    IsOccupantValid(occupiedCells[x, y], ArrayToLogicalPosition(new Vector2Int(x, y)));
            }
        }
    }

    // ---------------------------------------------------------------
    // Movement: the destination is claimed when the walk starts.

    public bool StartMoveUnit(GameObject unit, Vector2Int oldPosition, Vector2Int newPosition)
    {
        if (unit == null ||
            oldPosition == newPosition ||
            !TryGetArray(oldPosition, out Vector2Int oldArray) ||
            !TryGetArray(newPosition, out Vector2Int newArray) ||
            !CanMoveToCell(unit, newPosition))
        {
            return false;
        }

        if (occupiedCells[oldArray.x, oldArray.y] != unit &&
            !EnsureUnitRegistered(unit, oldPosition))
        {
            return false;
        }

        GameObject destinationOccupant = occupiedCells[newArray.x, newArray.y];

        if (destinationOccupant != null &&
            destinationOccupant != unit &&
            IsOccupantValid(destinationOccupant, newPosition))
        {
            return false;
        }

        occupiedCells[oldArray.x, oldArray.y] = null;
        occupiedCells[newArray.x, newArray.y] = unit;

        movingUnits.Add(unit);

        return true;
    }

    public void FinishMoveUnit(GameObject unit, Vector2Int position)
    {
        if (unit == null)
            return;

        if (TryGetArray(position, out Vector2Int array) && occupiedCells[array.x, array.y] == unit)
        {
            UnitTilePin pin = unit.GetComponent<UnitTilePin>();

            if (pin != null)
                pin.UpdateTileAfterMovement(position);
            else
                unit.transform.position = GridToWorldPosition(position);
        }

        movingUnits.Remove(unit);
    }

    public bool IsUnitMoving(GameObject unit)
    {
        return unit != null && movingUnits.Contains(unit);
    }

    public bool MoveUnit(GameObject unit, Vector2Int oldPosition, Vector2Int newPosition)
    {
        if (!StartMoveUnit(unit, oldPosition, newPosition))
            return false;

        FinishMoveUnit(unit, newPosition);
        return true;
    }

    // ---------------------------------------------------------------
    // Free cells

    public bool TryGetRandomFreeCell(out Vector2Int position)
    {
        return TryGetCentreWeightedFreeCell(out position, 0f);
    }

    // centreWeight -2..2: positive prefers the centre, negative the
    // edges. At 2, preferred tiles are up to 3x as likely.
    public bool TryGetCentreWeightedFreeCell(out Vector2Int position, float centreWeight)
    {
        position = Vector2Int.zero;

        if (occupiedCells == null)
            return false;

        List<Vector2Int> boardCells = new List<Vector2Int>();
        CollectCells(boardCells);

        List<Vector2Int> freeCells = new List<Vector2Int>();

        foreach (Vector2Int cell in boardCells)
        {
            if (!IsWalkableObstacle(cell) && !IsCellOccupied(cell) && !HasHealthManagerObstacle(cell))
                freeCells.Add(cell);
        }

        if (freeCells.Count == 0)
            return false;

        Vector2 centre = new Vector2((GetMinX() + GetMaxX()) * 0.5f, (GetMinY() + GetMaxY()) * 0.5f);

        // The furthest tile of the board's shape, not just of free tiles.
        float maxDistance = 0f;

        foreach (Vector2Int cell in boardCells)
            maxDistance = Mathf.Max(maxDistance, Vector2.Distance(cell, centre));

        if (freeCells.Count == 1 || Mathf.Approximately(centreWeight, 0f) || maxDistance <= 0f)
        {
            position = freeCells[UnityEngine.Random.Range(0, freeCells.Count)];
            return true;
        }

        float preference = Mathf.Clamp(centreWeight, -2f, 2f);
        float strength = Mathf.Abs(preference);

        float[] weights = new float[freeCells.Count];
        float totalWeight = 0f;

        for (int i = 0; i < freeCells.Count; i++)
        {
            // 0 = dead centre, 1 = furthest edge.
            float edgeness = Mathf.Clamp01(Vector2.Distance(freeCells[i], centre) / maxDistance);
            float preferenceFactor = preference >= 0f ? 1f - edgeness : edgeness;

            weights[i] = 1f + strength * preferenceFactor;
            totalWeight += weights[i];
        }

        float roll = UnityEngine.Random.value * totalWeight;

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

    // ---------------------------------------------------------------
    // Getters

    public GameObject GetFloorTile(Vector2Int position)
    {
        if (floorTiles == null || !TryGetArray(position, out Vector2Int array))
            return null;

        return floorTiles[array.x, array.y];
    }

    public int GetWidth() => width;
    public int GetHeight() => height;
    public GridShapeType GetShape() => gridShape;
    public Grid GetGrid() => grid;
    public GridHighlightManager GetHighlightManager() => highlightManager;
    public int GetMinRadius() => minRadius;
    public int GetMaxRadius() => maxRadius;
    public bool IsInitialized() => initialized;
}
