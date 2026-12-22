using UnityEngine;

public class BarrelBehav : MonoBehaviour
{
    [Header("Spawn Enemy")]
    [SerializeField] private GameObject enemyPrefab;

    [SerializeField, Range(0f, 1f)]
    private float spawnChance = 0.5f;

    [Header("Spawn Position")]
    [SerializeField] private Vector3 spawnOffset = Vector3.zero;

    private void OnEnable()
    {
        HealthManager.OnDie += HandleUnitDeath;
    }

    private void OnDisable()
    {
        HealthManager.OnDie -= HandleUnitDeath;
    }

    private void HandleUnitDeath(HealthManager deadUnit)
    {
        if (deadUnit == null)
            return;

        // Only react when this barrel dies.
        if (deadUnit.gameObject != gameObject)
            return;

        // Capture the ID before the barrel is deactivated.
        long killingAttackId = deadUnit.LastDamageAttackId;

        SpawnEnemy(killingAttackId);
    }

    private void SpawnEnemy(long killingAttackId)
    {
        if (enemyPrefab == null)
        {
            return;
        }

        if (Random.value > spawnChance)
            return;

        // Spawned like any wave enemy: placed on the grid, counted for
        // victory, kills and the tally. A plain Instantiate left it off
        // the grid (it could be walked through and never counted).
        GameObject spawnedEnemy = SpawnOnGrid();

        if (spawnedEnemy == null)
        {
            Vector3 spawnPosition =
                transform.position + spawnOffset;

            spawnedEnemy = Instantiate(
                enemyPrefab,
                spawnPosition,
                Quaternion.identity
            );
        }

        if (spawnedEnemy == null)
            return;

        // Protect the spawned enemy from the attack
        // that destroyed this barrel.
        HealthManager spawnedHealth =
            spawnedEnemy.GetComponent<HealthManager>();

        if (spawnedHealth != null)
        {
            spawnedHealth.SetProtectedAttackId(killingAttackId);
        }
    }

    private static readonly Vector2Int[] SpawnOffsets =
    {
        Vector2Int.zero,
        Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        new Vector2Int(1, 1), new Vector2Int(-1, 1),
        new Vector2Int(1, -1), new Vector2Int(-1, -1)
    };

    // On the barrel's tile, or the first free tile next to it.
    private GameObject SpawnOnGrid()
    {
        EncounterSpawner spawner = FindFirstObjectByType<EncounterSpawner>();
        GridManager grid = FindFirstObjectByType<GridManager>();

        if (spawner == null || grid == null)
            return null;

        AttackUnit unit = GetComponent<AttackUnit>();

        Vector2Int tile = unit != null
            ? unit.GetLogicalGridPosition()
            : grid.WorldToGridPosition(transform.position);

        // The barrel is still on its tile while it dies: free it first
        // (Die removes it again, which is harmless).
        grid.RemoveUnit(gameObject);

        for (int i = 0; i < SpawnOffsets.Length; i++)
        {
            Vector2Int cell = tile + SpawnOffsets[i];

            if (!grid.IsInsideGrid(cell) || grid.IsCellOccupied(cell))
                continue;

            GameObject spawned = spawner.SpawnUnitDuringFight(
                enemyPrefab,
                null,
                cell,
                null,
                false);

            if (spawned != null)
                return spawned;
        }

        return null;
    }
}
