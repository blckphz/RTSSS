using System.Collections.Generic;
using UnityEngine;

public class EncounterSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private CombatManager combatManager;

    [Header("Survival")]
    [SerializeField] private int currentWave = 0;

    [Header("Spawn Effects")]
    [SerializeField] private GameObject enemySpawnParticlePrefab;
    [SerializeField] private Vector3 spawnParticleOffset = Vector3.zero;
    [SerializeField] private bool initialParticleSpawn = true;

    [Header("Enemy Placement")]
    [Tooltip(
        "How much enemies favour the middle of the board. " +
        "0 = anywhere equally, 0.5 = the centre is 1.5x as likely " +
        "as the edge, 2 = 3x. Edges always stay possible. " +
        "Not used in fights with a boss.")]
    [SerializeField, Min(0f)] private float centreWeight = 0.5f;

    [Header("Bushes")]
    [SerializeField, Min(1)] private int minimumBushSpacing = 3;
    [SerializeField, Min(1)] private int bushSpawnAttempts = 50;

    private readonly List<Vector2Int> spawnedBushPositions =
        new List<Vector2Int>();

    private readonly List<GameObject> spawnedProps =
        new List<GameObject>();

    private void Awake()
    {
        FindReferences();
    }

    private void FindReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (combatManager == null)
            combatManager = FindFirstObjectByType<CombatManager>();
    }

    public void ResetWaves()
    {
        currentWave = 0;
    }

    public int GetCurrentWave()
    {
        return currentWave;
    }

    private void SpawnEnemyParticle(Vector3 spawnPosition)
    {
        if (enemySpawnParticlePrefab == null)
            return;

        Vector3 effectPosition =
            spawnPosition + spawnParticleOffset;

        Instantiate(
            enemySpawnParticlePrefab,
            effectPosition,
            Quaternion.identity
        );
    }

    public void SpawnEncounter(EncounterDefinition encounter)
    {
        if (encounter == null)
            return;

        FindReferences();

        if (gridManager == null)
            return;

        ResetWaves();
        spawnedBushPositions.Clear();

        // Spawn the protected object first so its tile is reserved.
        SpawnProtectedObject(encounter);

        SpawnBosses(encounter, false, initialParticleSpawn);
        SpawnObstacles(encounter);
        SpawnBushes(encounter);

        SpawnWave(encounter, false, initialParticleSpawn);
    }

    private void SpawnProtectedObject(EncounterDefinition encounter)
    {
        if (encounter == null ||
            encounter.victoryCondition != VictoryCondition.ProtectObject)
            return;

        if (encounter.protectedObjectPrefab == null)
        {
            return;
        }

        if (gridManager == null)
            return;

        // Always spawn the protected object at the centre of the grid.
        Vector2Int position = Vector2Int.zero;

        GameObject beacon = Instantiate(
            encounter.protectedObjectPrefab
        );

        if (beacon == null)
            return;

        beacon.name = string.IsNullOrWhiteSpace(
            encounter.protectedObjectName
        )
            ? "ProtectedObject"
            : encounter.protectedObjectName;

        BeaconBehav beaconBehaviour =
            beacon.GetComponent<BeaconBehav>();

        if (beaconBehaviour == null)
            beaconBehaviour = beacon.AddComponent<BeaconBehav>();

        HealthManager healthManager =
            beacon.GetComponent<HealthManager>();

        if (healthManager == null)
        {
            Destroy(beacon);
            return;
        }

        UnitTilePin tilePin =
            beacon.GetComponent<UnitTilePin>();

        if (tilePin == null)
            tilePin = beacon.AddComponent<UnitTilePin>();

        tilePin.SetTile(position);

        beacon.transform.position =
            gridManager.GridToWorldPosition(position);

        bool placed = gridManager.PlaceUnit(beacon, position);

        if (!placed)
        {
            Destroy(beacon);
            return;
        }

        spawnedProps.Add(beacon);
    }

    private int SpawnBosses(
        EncounterDefinition encounter,
        bool lockForCurrentRound,
        bool spawnParticles)
    {
        if (encounter == null ||
            encounter.bosses == null ||
            gridManager == null)
        {
            return 0;
        }

        Vector2Int centre = Vector2Int.zero;
        int spawnedCount = 0;

        for (int i = 0; i < encounter.bosses.Count; i++)
        {
            EnemySpawnData bossData = encounter.bosses[i];

            if (bossData == null || bossData.prefab == null)
                continue;

            bool spawned = SpawnUnitAtPosition(
                bossData,
                lockForCurrentRound,
                centre,
                spawnParticles
            );

            if (spawned)
                spawnedCount++;
        }

        return spawnedCount;
    }

    public int SpawnWave(
        EncounterDefinition encounter,
        bool lockForCurrentRound = false,
        bool spawnParticles = true)
    {
        if (encounter == null || encounter.enemies == null)
            return 0;

        FindReferences();

        if (gridManager == null)
            return 0;

        gridManager.CleanupDeadUnits();

        currentWave++;

        int spawnedCount = 0;

        float weight = HasBoss(encounter) ? 0f : centreWeight;

        for (int i = 0; i < encounter.enemies.Count; i++)
        {
            EnemySpawnData enemyData = encounter.enemies[i];

            if (enemyData == null || enemyData.prefab == null)
                continue;

            int amount = Mathf.Max(1, enemyData.amount);

            for (int j = 0; j < amount; j++)
            {
                bool spawned = SpawnRandomUnit(
                    enemyData,
                    lockForCurrentRound,
                    spawnParticles,
                    weight
                );

                if (spawned)
                    spawnedCount++;
            }
        }

        return spawnedCount;
    }

    public void SpawnObstacles(EncounterDefinition encounter)
    {
        if (encounter == null || encounter.obstacles == null)
            return;

        for (int i = 0; i < encounter.obstacles.Count; i++)
        {
            ObstacleSpawnData obstacleData = encounter.obstacles[i];

            if (obstacleData == null || obstacleData.prefab == null)
                continue;

            int amount = Mathf.Max(1, obstacleData.amount);

            for (int j = 0; j < amount; j++)
            {
                SpawnRandomObstacle(
                    obstacleData.prefab,
                    i,
                    j
                );
            }
        }
    }

    public void ClearSpawnedProps()
    {
        for (int i = 0; i < spawnedProps.Count; i++)
        {
            GameObject prop = spawnedProps[i];

            if (prop == null)
                continue;

            if (gridManager != null)
                gridManager.RemoveUnit(prop);

            Destroy(prop);
        }

        spawnedProps.Clear();
        spawnedBushPositions.Clear();
    }

    public void SpawnBushes(EncounterDefinition encounter)
    {
        if (encounter == null || encounter.bushes == null)
            return;

        spawnedBushPositions.Clear();

        for (int i = 0; i < encounter.bushes.Count; i++)
        {
            ObstacleSpawnData bushData = encounter.bushes[i];

            if (bushData == null || bushData.prefab == null)
                continue;

            int amount = Mathf.Max(1, bushData.amount);

            for (int j = 0; j < amount; j++)
            {
                SpawnRandomBush(
                    bushData.prefab,
                    i,
                    j
                );
            }
        }
    }

    private void SpawnRandomObstacle(
        GameObject prefab,
        int obstacleIndex,
        int instanceIndex)
    {
        if (prefab == null || gridManager == null)
            return;

        if (!gridManager.TryGetRandomFreeCell(out Vector2Int position))
            return;

        GameObject obstacle = Instantiate(prefab);

        if (obstacle == null)
            return;

        spawnedProps.Add(obstacle);

        UnitTilePin tilePin =
            obstacle.GetComponent<UnitTilePin>();

        if (tilePin == null)
            tilePin = obstacle.AddComponent<UnitTilePin>();

        tilePin.SetTile(position);

        obstacle.transform.position =
            gridManager.GridToWorldPosition(position);

        BushBehav bush = obstacle.GetComponent<BushBehav>();

        if (bush != null)
            tilePin.SetWalkable(true);

        if (tilePin.IsWalkable)
        {
            gridManager.RegisterWalkableObstacle(position);
            return;
        }

        bool placed = gridManager.PlaceUnit(obstacle, position);

        if (!placed)
            Destroy(obstacle);
    }

    private void SpawnRandomBush(
        GameObject prefab,
        int bushIndex,
        int instanceIndex)
    {
        if (prefab == null || gridManager == null)
            return;

        if (!TryGetRandomBushPosition(out Vector2Int position))
            return;

        GameObject bush = Instantiate(prefab);

        if (bush == null)
            return;

        bush.name = $"Bush_{bushIndex}_{instanceIndex}";

        spawnedProps.Add(bush);

        UnitTilePin tilePin =
            bush.GetComponent<UnitTilePin>();

        if (tilePin == null)
            tilePin = bush.AddComponent<UnitTilePin>();

        tilePin.SetWalkable(true);
        tilePin.SetTile(position);

        bush.transform.position =
            gridManager.GridToWorldPosition(position);

        gridManager.RegisterWalkableObstacle(position);

        spawnedBushPositions.Add(position);
    }

    private bool TryGetRandomBushPosition(out Vector2Int position)
    {
        position = default;

        if (gridManager == null)
            return false;

        int attempts = Mathf.Max(1, bushSpawnAttempts);

        for (int i = 0; i < attempts; i++)
        {
            if (!gridManager.TryGetRandomFreeCell(out Vector2Int candidate))
                return false;

            if (IsFarEnoughFromOtherBushes(candidate))
            {
                position = candidate;
                return true;
            }
        }

        return false;
    }

    private bool IsFarEnoughFromOtherBushes(Vector2Int candidate)
    {
        if (spawnedBushPositions.Count == 0)
            return true;

        float minimumDistance = Mathf.Max(1, minimumBushSpacing);

        float minimumDistanceSquared =
            minimumDistance * minimumDistance;

        for (int i = 0; i < spawnedBushPositions.Count; i++)
        {
            Vector2Int bushPosition = spawnedBushPositions[i];

            int deltaX = candidate.x - bushPosition.x;
            int deltaY = candidate.y - bushPosition.y;

            float distanceSquared =
                deltaX * deltaX + deltaY * deltaY;

            if (distanceSquared < minimumDistanceSquared)
                return false;
        }

        return true;
    }

    private static bool HasBoss(EncounterDefinition encounter)
    {
        if (encounter == null || encounter.bosses == null)
            return false;

        for (int i = 0; i < encounter.bosses.Count; i++)
        {
            if (encounter.bosses[i] != null &&
                encounter.bosses[i].prefab != null)
            {
                return true;
            }
        }

        return false;
    }

    private bool SpawnRandomUnit(
        EnemySpawnData spawnData,
        bool lockForCurrentRound,
        bool spawnParticles,
        float spawnCentreWeight)
    {
        if (spawnData == null ||
            spawnData.prefab == null ||
            gridManager == null)
        {
            return false;
        }

        if (!gridManager.TryGetCentreWeightedFreeCell(
                out Vector2Int position,
                spawnCentreWeight))
        {
            return false;
        }

        return SpawnUnitAtPosition(
            spawnData,
            lockForCurrentRound,
            position,
            spawnParticles
        );
    }

    private void InitializeUnitPassives(
        GameObject unit,
        CharacterSO character)
    {
        if (unit == null)
            return;

        PassiveManager passiveManager =
            unit.GetComponent<PassiveManager>();

        if (passiveManager == null)
        {
            return;
        }

        passiveManager.InitializePassives(
            character != null ? character.GetPassives() : null
        );
    }

    // Spawns one unit on a tile during a fight, set up exactly like a
    // wave enemy: character, passives, encounter id, particles. It then
    // counts as a normal unit (turns, kills, victory, tally). Used by
    // SpawnUnitAbility. Returns null when the tile can't take it.
    // ownerPlayer: in local co-op, the player a summoned unit belongs to
    // (the summoner's), so it gets that player's upgrades.
    public GameObject SpawnUnitDuringFight(
        GameObject prefab,
        CharacterSO character,
        Vector2Int position,
        string enemyId,
        bool lockForCurrentRound,
        int ownerPlayer = 0)
    {
        FindReferences();
        spawnOwner = ownerPlayer;

        EnemySpawnData spawnData = new EnemySpawnData
        {
            prefab = prefab,
            character = character,
            enemyId = enemyId
        };

        bool made = SpawnUnitAtPosition(
            spawnData,
            lockForCurrentRound,
            position,
            true,
            out GameObject unit);

        spawnOwner = 0;

        return made ? unit : null;
    }

    private int spawnOwner;

    private bool SpawnUnitAtPosition(
        EnemySpawnData spawnData,
        bool lockForCurrentRound,
        Vector2Int position,
        bool spawnParticles)
    {
        return SpawnUnitAtPosition(
            spawnData,
            lockForCurrentRound,
            position,
            spawnParticles,
            out _);
    }

    private bool SpawnUnitAtPosition(
        EnemySpawnData spawnData,
        bool lockForCurrentRound,
        Vector2Int position,
        bool spawnParticles,
        out GameObject spawnedUnit)
    {
        spawnedUnit = null;

        if (spawnData == null ||
            spawnData.prefab == null ||
            gridManager == null)
        {
            return false;
        }

        GameObject prefab = spawnData.prefab;
        CharacterSO character = spawnData.character;
        string enemyId = spawnData.enemyId;

        if (encounterManager != null &&
            encounterManager.IsFinished())
        {
            return false;
        }

        GameObject unit = Instantiate(prefab);

        if (unit == null)
            return false;

        unit.name = string.IsNullOrWhiteSpace(enemyId)
            ? "EncounterEnemy"
            : enemyId + "_Enemy";

        UnitData unitData = unit.GetComponent<UnitData>();

        if (unitData == null)
            unitData = unit.AddComponent<UnitData>();

        // Set before the character is applied: max health reads the
        // owner's upgrades.
        if (spawnOwner != 0 && unit.TryGetComponent(out AttackUnit ownedUnit))
            ownedUnit.SetOwnerPlayer(spawnOwner);

        // The character decides health, team, abilities and movement.
        if (character != null)
            AttackUnit.ApplyCharacter(unit, character);
        else
            character = unitData.GetCharacter();

        InitializeUnitPassives(unit, character);

        EncounterUnit encounterUnit =
            unit.GetComponent<EncounterUnit>();

        if (encounterUnit == null)
            encounterUnit = unit.AddComponent<EncounterUnit>();

        encounterUnit.SetEncounterUnitId(enemyId);

        bool placed = gridManager.PlaceUnit(unit, position);

        if (!placed)
        {
            Destroy(unit);
            return false;
        }

        if (spawnParticles)
            SpawnEnemyParticle(unit.transform.position);

        if (lockForCurrentRound && combatManager != null)
        {
            AttackUnit attackUnit =
                unit.GetComponent<AttackUnit>();

            if (attackUnit != null)
            {
                combatManager.LockEnemyForCurrentRound(
                    attackUnit
                );
            }
        }

        spawnedUnit = unit;

        return true;
    }
}
