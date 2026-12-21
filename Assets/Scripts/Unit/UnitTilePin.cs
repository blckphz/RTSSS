using UnityEngine;

public class UnitTilePin : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private GridManager gridManager;

    [Header("Tile Walkability")]
    [SerializeField]
    private bool isWalkable = false;

    public bool IsWalkable
    {
        get { return isWalkable; }
    }

    [Header("Rotation")]
    [SerializeField]
    private Vector3 fixedRotation = Vector3.zero;

    [SerializeField]
    private bool lockRotationEveryFrame = true;

    [Header("Runtime Unit ID")]
    [SerializeField]
    private string unitId;

    private static int nextUnitId = 1;

    private Vector2Int logicalTile;
    private bool hasTile;
    private bool tileWasExplicitlyAssigned;

    private void Awake()
    {
        GenerateUniqueId();
        FindGridManager();
        ForceRotation();
    }

    private void Start()
    {
        FindGridManager();

        if (tileWasExplicitlyAssigned && hasTile)
        {
            PinToTile();
        }
        else
        {
            RegisterCurrentTile();
        }

        ForceRotation();
    }

    private void LateUpdate()
    {
        BoardViewController board =
            BoardViewController.Instance;

        if (board != null && board.IsRotating())
        {
            if (lockRotationEveryFrame)
                ForceRotation();

            return;
        }

        if (lockRotationEveryFrame)
            ForceRotation();
    }

    private void OnDestroy()
    {
        if (gridManager == null)
            return;

        // Release reserved spawn position when a bush
        // or another walkable obstacle is destroyed.
        if (isWalkable && hasTile)
        {
            gridManager.UnregisterWalkableObstacle(logicalTile);
        }
    }

    private void GenerateUniqueId()
    {
        if (!string.IsNullOrEmpty(unitId))
            return;

        unitId = "UNIT_" + nextUnitId.ToString("D4");

        nextUnitId++;
    }

    public string GetUnitId()
    {
        return unitId;
    }

    private void FindGridManager()
    {
        if (gridManager != null)
            return;

        gridManager = FindFirstObjectByType<GridManager>();
    }

    public void RegisterCurrentTile()
    {
        if (gridManager == null)
            FindGridManager();

        if (gridManager == null)
            return;

        Vector2Int calculatedTile =
            gridManager.WorldToGridPosition(transform.position);

        if (!gridManager.IsInsideGrid(calculatedTile))
            return;

        logicalTile = calculatedTile;

        hasTile = true;
        tileWasExplicitlyAssigned = false;

        PinToTile();
    }

    public void SetTile(Vector2Int tile)
    {
        if (gridManager == null)
            FindGridManager();

        if (gridManager == null)
            return;

        if (!gridManager.IsInsideGrid(tile))
            return;

        logicalTile = tile;

        hasTile = true;
        tileWasExplicitlyAssigned = true;

        PinToTile();

        ForceRotation();
    }

    public void UpdateTileAfterMovement(Vector2Int newTile)
    {
        SetTile(newTile);
    }

    public void PinToTile()
    {
        if (gridManager == null)
            FindGridManager();

        if (gridManager == null || !hasTile)
            return;

        BoardViewController board =
            BoardViewController.Instance;

        if (board != null && board.IsRotating())
            return;

        Vector3 targetPosition =
            gridManager.GridToWorldPosition(logicalTile);

        transform.position = targetPosition;
    }

    public void ForceRotation()
    {
        Quaternion targetRotation =
            Quaternion.Euler(fixedRotation);

        if (Quaternion.Angle(
            transform.rotation,
            targetRotation) > 0.01f)
        {
            transform.rotation = targetRotation;
        }
    }

    public Vector2Int GetTile()
    {
        return logicalTile;
    }

    public Vector2Int GetGridPosition()
    {
        return logicalTile;
    }

    public bool HasTile()
    {
        return hasTile;
    }

    public GridManager GetGridManager()
    {
        return gridManager;
    }

    public void SetFixedRotation(Vector3 rotation)
    {
        fixedRotation = rotation;
        ForceRotation();
    }

    public Vector3 GetFixedRotation()
    {
        return fixedRotation;
    }

    public void RefreshTileFromWorldPosition()
    {
        if (gridManager == null)
            FindGridManager();

        if (gridManager == null)
            return;

        Vector2Int calculatedTile =
            gridManager.WorldToGridPosition(transform.position);

        if (!gridManager.IsInsideGrid(calculatedTile))
            return;

        logicalTile = calculatedTile;

        hasTile = true;
        tileWasExplicitlyAssigned = false;
    }

    public void SetWalkable(bool value)
    {
        isWalkable = value;
    }
}
