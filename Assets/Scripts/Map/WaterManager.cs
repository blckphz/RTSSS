
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.Tilemaps;

// Moves the tide.
//
// The tilemap this script works on is the LAND (the "Earth" tilemap
// in the scene). Water is everywhere the land has no tile. When the
// tide comes in, the outer ring of land tiles is taken away, so the
// island gets smaller and the pool in the middle gets bigger. When the
// tide goes out, exactly those tiles are put back.
public class WaterManager : MonoBehaviour
{
    [Header("References")]

    [Tooltip("The land tilemap. Where it has no tile, there is water.")]
    [FormerlySerializedAs("waterTilemap")]
    [SerializeField] private Tilemap landTilemap;

    [Tooltip(
        "Optional. When set, only this tile counts as land. " +
        "Empty = every tile on the tilemap counts.")]
    [FormerlySerializedAs("waterTile")]
    [SerializeField] private TileBase landTile;

    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private BossLobsterBrain bossLobster;

    [Header("Tide Limits")]

    [Tooltip(
        "How many rounds the tide comes in before it turns and goes " +
        "out again. 0 = the tide never moves.")]
    [SerializeField, Min(0)] private int maxShrinkCount = 3;

    [Header("Tide")]

    [Tooltip("True while the tide is coming in (the land is shrinking).")]
    [SerializeField] private bool tideAdvancing = true;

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
        FindReferences();
    }

    private void Start()
    {
        UpdateBossWaterStatus();
    }

    // ========================================================
    // REFERENCES
    // ========================================================

    private void FindReferences()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (bossLobster == null)
            bossLobster = FindFirstObjectByType<BossLobsterBrain>();
    }

    // ========================================================
    // TIDE VALIDATION
    // ========================================================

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

    // ========================================================
    // ADVANCE TIDE
    //
    // Called once per round, at the start of the enemy turn.
    // ========================================================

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

        UpdateBossWaterStatus();
    }

    // ========================================================
    // RESET TIDE
    //
    // Called when an encounter starts. Puts back every tile the
    // tide took, so the next fight starts on the full island.
    // ========================================================

    public void ResetTide()
    {
        while (floodedSteps.Count > 0)
            RestoreLastFloodedEdge();

        tideAdvancing = true;

        UpdateBossWaterStatus();
    }

    // ========================================================
    // BOSS WATER STATUS
    // ========================================================

    public void UpdateBossWaterStatus()
    {
        if (bossLobster == null)
            bossLobster = FindFirstObjectByType<BossLobsterBrain>();

        if (bossLobster != null)
            bossLobster.RefreshWaterStatus();
    }

    // ========================================================
    // LAND / WATER CHECKS
    // ========================================================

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

    // With no land tilemap assigned nothing counts as water, the
    // same as before.
    public bool IsGridPositionInWater(Vector2Int gridPosition)
    {
        return landTilemap != null &&
               !IsGridPositionOnLand(gridPosition);
    }

    private bool IsLandTile(TileBase tile)
    {
        return tile != null &&
               (landTile == null || tile == landTile);
    }

    // ========================================================
    // TIDE COMES IN
    //
    // Takes away every land tile that touches water or the edge
    // of the tilemap, and remembers them.
    // ========================================================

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

                if (!bounds.Contains(neighbor) ||
                    !landTilemap.HasTile(neighbor))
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

    // ========================================================
    // TIDE GOES OUT
    //
    // Puts back the tiles of the most recent step.
    // ========================================================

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
