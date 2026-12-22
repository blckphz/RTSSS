using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;

// The tide.
//
// TideManager (was WaterManager).
//
// Works on the LAND tilemap (Earth). When the tide comes in, the outer
// ring of land tiles is taken away, so the island gets smaller; when it
// goes out, exactly those tiles are put back. It moves by itself at the
// environment turn (the map's turn, just before the enemy turn).
//
// What is water is decided by the TerrainManager (the Water terrain on
// the water tilemap, wherever no land is on top). IsUnitInWater and
// IsGridPositionInWater just ask it.
public class TideManager : MonoBehaviour, IEnvironmentTurn
{
    public static TideManager Instance { get; private set; }

    // The land changed (tide in, tide out, or reset). Units standing at
    // the edge may now be in water.
    public static event Action TideChanged;

    [Header("References")]

    [Tooltip("The land (Earth) tilemap. The tide takes its edge away. Land on top hides any terrain below.")]
    [FormerlySerializedAs("waterTilemap")]
    [SerializeField] private Tilemap landTilemap;

    [Tooltip(
        "Optional. When set, only this tile counts as land. " +
        "Empty = every tile on the tilemap counts.")]
    [FormerlySerializedAs("waterTile")]
    [SerializeField] private TileBase landTile;

    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private RoundManager roundManager;

    [Header("Tide Limits")]

    [Tooltip(
        "How many rounds the tide comes in before it turns and goes " +
        "out again. 0 = the tide never moves.")]
    [SerializeField, Min(0)] private int maxShrinkCount = 3;

    [Header("Tide")]

    [Tooltip("True while the tide is coming in (the land is shrinking).")]
    [SerializeField] private bool tideAdvancing = true;

    [Tooltip("Seconds the environment turn waits after the tide moves, so the push animations can play.")]
    [SerializeField, Min(0f)] private float pauseAfterTide = 0.6f;

    private struct RemovedTile
    {
        public Vector3Int position;
        public TileBase tile;
    }

    // One entry per tide step: the land tiles that step took away.
    // The last entry is the first one to be put back.
    private readonly List<List<RemovedTile>> floodedSteps =
        new List<List<RemovedTile>>();

    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.up,
        Vector3Int.down,
        Vector3Int.left,
        Vector3Int.right
    };

    private void Awake()
    {
        Instance = this;
        FindReferences();
    }

    private void OnEnable()
    {
        FindReferences();

        EnvironmentTurn.Register(this);
    }

    private void OnDisable()
    {
        EnvironmentTurn.Unregister(this);
    }

    // ------------------------------------------------------------
    // Environment turn (the map's turn)
    // ------------------------------------------------------------

    public bool WantsEnvironmentTurn()
    {
        return maxShrinkCount > 0 && CanUseTide();
    }

    public IEnumerator RunEnvironmentTurn()
    {
        AdvanceTide();

        if (pauseAfterTide > 0f)
            yield return new WaitForSeconds(pauseAfterTide);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        NotifyTideChanged();
    }

    private void FindReferences()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();
    }

    private bool CanUseTide()
    {
        if (encounterManager == null)
            FindReferences();

        if (encounterManager == null)
            return false;

        EncounterDefinition encounter =
            encounterManager.CurrentEncounter;

        return encounter != null && encounter.useTide;
    }

    // Called once per round, on the environment turn.

    public void AdvanceTide()
    {
        if (!CanUseTide() || maxShrinkCount <= 0)
            return;

        if (tideAdvancing)
        {
            FloodLandEdge();

            // The playable grid shrinks with the land.
            encounterManager.TideComesIn();

            if (floodedSteps.Count >= maxShrinkCount)
                tideAdvancing = false;
        }
        else
        {
            RestoreLastFloodedEdge();

            // The playable grid grows back with the land.
            encounterManager.TideGoesOut();

            if (floodedSteps.Count == 0)
                tideAdvancing = true;
        }

        NotifyTideChanged();
    }

    // Called when an encounter starts. Puts back every tile the
    // tide took, so the next fight starts on the full island.

    public void ResetTide()
    {
        while (floodedSteps.Count > 0)
            RestoreLastFloodedEdge();

        tideAdvancing = true;

        NotifyTideChanged();
    }

    // Tells every listener (TerrainManager, the lobster...) that the
    // land changed.
    public void NotifyTideChanged()
    {
        TideChanged?.Invoke();
    }

    // Old name, kept so nothing breaks.
    [Obsolete("Use NotifyTideChanged.")]
    public void UpdateBossWaterStatus() => NotifyTideChanged();

    // ------------------------------------------------------------
    // Queries (any unit, any tile)
    // ------------------------------------------------------------

    // True when any tile of the unit's body touches water. The
    // TerrainManager (Water terrain) decides; without one, a square
    // with no land on it is water.
    public static bool IsUnitInWater(AttackUnit unit)
    {
        if (unit == null || unit.IsDead())
            return false;

        if (TerrainManager.Instance != null)
            return TerrainManager.Instance.IsUnitInWater(unit);

        return Instance != null &&
               Instance.IsGridPositionInWater(unit.GetLogicalGridPosition());
    }

    // The land (Earth) tilemap, when it is in use.
    public Tilemap LandTilemap =>
        landTilemap != null && landTilemap.isActiveAndEnabled ? landTilemap : null;

    public bool IsGridPositionOnLand(Vector2Int gridPosition)
    {
        if (landTilemap == null)
            return false;

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager == null)
            return false;

        Vector3 worldPosition =
            gridManager.GridToWorldPosition(gridPosition);

        return IsPositionOnLand(worldPosition);
    }

    public bool IsPositionOnLand(Vector3 worldPosition)
    {
        if (landTilemap == null)
            return false;

        Vector3Int cellPosition =
            landTilemap.WorldToCell(worldPosition);

        return IsLandTile(landTilemap.GetTile(cellPosition));
    }

    public bool IsGridPositionInWater(Vector2Int gridPosition)
    {
        if (TerrainManager.Instance != null)
            return TerrainManager.Instance.IsWaterAt(gridPosition);

        return landTilemap != null && !IsGridPositionOnLand(gridPosition);
    }

    private bool IsLandTile(TileBase tile)
    {
        return tile != null &&
               (landTile == null || tile == landTile);
    }

    // Takes away every land tile that touches water or the edge
    // of the tilemap, and remembers them.

    private void FloodLandEdge()
    {
        List<RemovedTile> removed = new List<RemovedTile>();

        // Always one entry per step, also when nothing was removed,
        // so the step count stays right.
        floodedSteps.Add(removed);

        if (landTilemap == null)
            return;

        BoundsInt bounds = landTilemap.cellBounds;

        foreach (Vector3Int position in bounds.allPositionsWithin)
        {
            TileBase tile = landTilemap.GetTile(position);

            if (!IsLandTile(tile))
                continue;

            for (int i = 0; i < Directions.Length; i++)
            {
                Vector3Int neighbor = position + Directions[i];

                // Next to water (or a non-land tile) or the map edge.
                if (!bounds.Contains(neighbor) ||
                    !IsLandTile(landTilemap.GetTile(neighbor)))
                {
                    removed.Add(new RemovedTile
                    {
                        position = position,
                        tile = tile
                    });

                    break;
                }
            }
        }

        // Remove after the scan, so one step only takes one ring.
        for (int i = 0; i < removed.Count; i++)
            landTilemap.SetTile(removed[i].position, null);
    }

    // Puts back the tiles of the most recent step.

    private void RestoreLastFloodedEdge()
    {
        if (floodedSteps.Count == 0)
            return;

        int lastIndex = floodedSteps.Count - 1;

        List<RemovedTile> removed = floodedSteps[lastIndex];

        floodedSteps.RemoveAt(lastIndex);

        if (landTilemap == null)
            return;

        for (int i = 0; i < removed.Count; i++)
            landTilemap.SetTile(removed[i].position, removed[i].tile);
    }
}
