using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// What ground is each square?
//
// Simple rule: a square is a terrain when ANY tilemap in the scene has
// one of that terrain's tiles on it. So a unit is in water when any
// tilemap under it has one of the water tiles assigned on Water.asset.
// Exception: land on top hides it. Where the Earth tilemap (the one the
// tide shrinks) has a tile, terrains on the tilemaps below don't count,
// so the water layer under the whole map only counts where the earth
// is gone.
//
// Units touching a terrain (any tile of their body) get its status, and
// lose it when they leave.
public class TerrainManager : MonoBehaviour
{
    public static TerrainManager Instance { get; private set; }

    [Tooltip("The terrains to check. The first match wins.")]
    [SerializeField] private List<TerrainSO> terrains = new List<TerrainSO>();

    [SerializeField] private GridManager gridManager;

    // Every tilemap in the scene, found once.
    private Tilemap[] tilemaps;

    // Statuses never run out on their own: taken away when the unit leaves.
    private const int StatusDuration = StatusEffectManager.UntilRemoved;
    private const float CheckInterval = 0.25f;

    private float nextCheck;
    private readonly List<Vector2Int> cells = new List<Vector2Int>();
    private readonly List<TerrainSO> under = new List<TerrainSO>();

    private void Awake()
    {
        Instance = this;

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();
    }

    private void OnEnable() => TideManager.TideChanged += RefreshStatuses;
    private void OnDisable() => TideManager.TideChanged -= RefreshStatuses;

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Update()
    {
        if (Time.time < nextCheck)
            return;

        nextCheck = Time.time + CheckInterval;
        RefreshStatuses();
    }

    // ------------------------------------------------------------
    // Queries
    // ------------------------------------------------------------

    // The terrain on this square, or null for plain land.
    public TerrainSO GetTerrainAt(Vector2Int gridPosition)
    {
        if (gridManager == null)
            return null;

        Vector3 world = gridManager.GridToWorldPosition(gridPosition);

        if (tilemaps == null)
            // Inactive ones too: biomes are switched with SetActive, so a biome
            // turned on later must still be found. Disabled maps are skipped below.
            tilemaps = FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        // Earth on this square hides everything on the other tilemaps.
        Tilemap land = TideManager.Instance != null
            ? TideManager.Instance.LandTilemap
            : null;

        bool landOnTop = land != null &&
            land.GetTile(land.WorldToCell(world)) != null;

        for (int t = 0; t < terrains.Count; t++)
        {
            TerrainSO terrain = terrains[t];

            if (terrain == null)
                continue;

            for (int i = 0; i < tilemaps.Length; i++)
            {
                Tilemap map = tilemaps[i];

                if (map == null || !map.isActiveAndEnabled)
                    continue;

                if (landOnTop && map != land)
                    continue;

                if (terrain.MatchesTile(map.GetTile(map.WorldToCell(world))))
                    return terrain;
            }
        }

        return null;
    }

    public bool IsWaterAt(Vector2Int gridPosition)
    {
        TerrainSO terrain = GetTerrainAt(gridPosition);
        return terrain != null && terrain.IsWater();
    }

    // True when any tile of the unit's body is water.
    public bool IsUnitInWater(AttackUnit unit)
    {
        FillTerrainsUnder(unit);

        for (int i = 0; i < under.Count; i++)
        {
            if (under[i].IsWater())
                return true;
        }

        return false;
    }

    // True when the unit touches any terrain.
    public static bool IsOnAnyTerrain(AttackUnit unit)
    {
        if (Instance == null)
            return false;

        Instance.FillTerrainsUnder(unit);
        return Instance.under.Count > 0;
    }

    // ------------------------------------------------------------
    // Statuses
    // ------------------------------------------------------------

    public void RefreshStatuses()
    {
        IReadOnlyList<AttackUnit> units = AttackUnit.Registry;

        for (int u = 0; u < units.Count; u++)
        {
            AttackUnit unit = units[u];

            if (!CombatUtility.IsAlive(unit))
                continue;

            FillTerrainsUnder(unit);

            for (int i = 0; i < terrains.Count; i++)
            {
                TerrainSO terrain = terrains[i];
                StatusEffectSO status = terrain != null ? terrain.GetStatus() : null;

                if (status == null)
                    continue;

                bool should = under.Contains(terrain) && terrain.Affects(unit);
                bool has = StatusEffectManager.Has(unit.gameObject, status);

                if (should && !has)
                    StatusEffectManager.Apply(unit.gameObject, status, StatusDuration, gameObject);
                else if (!should && has)
                    StatusEffectManager.Remove(unit.gameObject, status);
            }
        }
    }

    // ------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------

    // Every terrain any tile of the unit's body touches, into "under".
    private void FillTerrainsUnder(AttackUnit unit)
    {
        under.Clear();

        if (unit == null || unit.IsDead() || gridManager == null)
            return;

        gridManager.GetFootprintCells(unit.gameObject, GetUnitTile(unit), cells);

        for (int i = 0; i < cells.Count; i++)
        {
            TerrainSO terrain = GetTerrainAt(cells[i]);

            if (terrain != null && !under.Contains(terrain))
                under.Add(terrain);
        }
    }

    // The tile the unit is on (or walking to).
    private static Vector2Int GetUnitTile(AttackUnit unit)
    {
        UnitTilePin pin = unit.GetComponent<UnitTilePin>();

        if (pin != null && pin.HasTile())
            return pin.GetTile();

        UnitMoveBrain move = unit.GetComponent<UnitMoveBrain>();

        if (move != null && move.TryGetCurrentTile(out Vector2Int tile))
            return tile;

        return unit.GetLogicalGridPosition();
    }
}
