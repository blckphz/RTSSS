using System.Collections.Generic;
using UnityEngine;

// Spawns a unit on the closest free tile(s) next to the user.
// The unit is set up exactly like a wave enemy (EncounterSpawner):
// its CharacterSO decides team, health, abilities, movement and
// passives. It stays until it dies, takes turns, counts for victory
// and shows up in the kill tally like any other unit.
//
// Player: click your own tile.
// Enemy AI: used like an attack when a target is within Range.
[CreateAssetMenu(
    fileName = "SpawnUnitAbility",
    menuName = "Combat/Abilities/Spawn Unit"
)]
public class SpawnUnitAbility : AbilitySO
{
    [Header("Spawn Unit")]

    [Tooltip("The unit prefab to spawn (like the prefab of a wave enemy).")]
    [SerializeField]
    private GameObject unitPrefab;

    [Tooltip("Sets team, health, abilities, movement and passives. Empty = the character on the prefab.")]
    [SerializeField]
    private CharacterSO character;

    [Tooltip("Optional encounter id (Defeat Specific Enemy).")]
    [SerializeField]
    private string enemyId;

    [Tooltip("How many units one use spawns.")]
    [SerializeField, Min(1)]
    private int spawnCount = 1;

    [Tooltip("How far from the user a free tile may be. 0 = anywhere on the board.")]
    [SerializeField, Min(0)]
    private int maxSpawnDistance = 0;

    [Tooltip("Most units from this user alive at once. 0 = no limit.")]
    [SerializeField, Min(0)]
    private int maxAlive = 3;

    [Tooltip("Spawned units wait until the next round before they act.")]
    [SerializeField]
    private bool waitUntilNextRound = true;

    // Who spawned what, to keep to maxAlive.
    private static readonly List<KeyValuePair<GameObject, GameObject>> spawned =
        new List<KeyValuePair<GameObject, GameObject>>();

    public GameObject GetUnitPrefab() => unitPrefab;
    public CharacterSO GetCharacter() => character;

    // Click your own tile.
    public override ClickTileTargeting TileTargeting =>
        ClickTileTargeting.AlwaysTile;

    public override List<Vector2Int> GetRangeTiles(
        GridManager gridManager,
        GameObject user)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (gridManager == null || user == null)
            return tiles;

        Vector2Int origin = GetUserGridPosition(gridManager, user);

        if (gridManager.IsInsideGrid(origin))
            tiles.Add(origin);

        return tiles;
    }

    // ------------------------------------------------------------
    // Player: own tile
    // ------------------------------------------------------------

    public override bool CanHitTile(
        GridManager gridManager,
        GameObject user,
        Vector2Int targetPosition)
    {
        if (!CanSpawnNow(gridManager, user))
            return false;

        return targetPosition == GetUserGridPosition(gridManager, user);
    }

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        if (!CanHitTile(gridManager, user, targetTile))
            return false;

        return SpawnUnits(gridManager, user) > 0;
    }

    // ------------------------------------------------------------
    // Enemy AI: "attacks" a target in range by summoning
    // ------------------------------------------------------------

    public override bool CanHit(
        GridManager gridManager,
        GameObject user,
        GameObject target)
    {
        if (!CanSpawnNow(gridManager, user) || target == null)
            return false;

        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (targetUnit == null || !CanTargetObject(user, target))
            return false;

        int distance = gridManager.GetDistance(
            GetUserGridPosition(gridManager, user),
            targetUnit.GetLogicalGridPosition());

        return distance <= Mathf.Max(1, GetEffectiveRange(user));
    }

    public override bool Use(GameObject user, GameObject target)
    {
        GridManager gridManager = FindGrid();

        if (!CanSpawnNow(gridManager, user))
            return false;

        return SpawnUnits(gridManager, user) > 0;
    }

    // ------------------------------------------------------------
    // Spawning
    // ------------------------------------------------------------

    private bool CanSpawnNow(GridManager gridManager, GameObject user)
    {
        if (gridManager == null || user == null || unitPrefab == null)
            return false;

        if (!CanUseDuringCurrentTime() || !CanUseAfterMovement(user))
            return false;

        if (maxAlive > 0 && CountAlive(user) >= maxAlive)
            return false;

        return FindClosestFreeTiles(gridManager, user, 1).Count > 0;
    }

    private int SpawnUnits(GridManager gridManager, GameObject user)
    {
        EncounterSpawner spawner = FindFirstObjectByType<EncounterSpawner>();

        if (spawner == null)
            return 0;

        int amount = spawnCount;

        if (maxAlive > 0)
            amount = Mathf.Min(amount, maxAlive - CountAlive(user));

        List<Vector2Int> tiles = FindClosestFreeTiles(gridManager, user, amount);
        int made = 0;

        for (int i = 0; i < tiles.Count; i++)
        {
            GameObject unit = spawner.SpawnUnitDuringFight(
                unitPrefab,
                character,
                tiles[i],
                enemyId,
                waitUntilNextRound,
                user != null && user.TryGetComponent(out AttackUnit owner) ? owner.GetOwnerPlayer() : 0);

            if (unit == null)
                continue;

            spawned.Add(new KeyValuePair<GameObject, GameObject>(user, unit));
            made++;
        }

        return made;
    }

    private static int CountAlive(GameObject user)
    {
        int count = 0;

        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            GameObject unit = spawned[i].Value;

            if (spawned[i].Key == null || unit == null)
            {
                spawned.RemoveAt(i);
                continue;
            }

            AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

            if (attackUnit != null && attackUnit.IsDead())
            {
                spawned.RemoveAt(i);
                continue;
            }

            if (spawned[i].Key == user)
                count++;
        }

        return count;
    }

    // Free tiles, closest to the user first (ties broken at random).
    private List<Vector2Int> FindClosestFreeTiles(
        GridManager gridManager,
        GameObject user,
        int amount)
    {
        List<Vector2Int> result = new List<Vector2Int>();

        if (gridManager == null || user == null || amount <= 0)
            return result;

        Vector2Int origin = GetUserGridPosition(gridManager, user);
        List<Vector2Int> free = new List<Vector2Int>();
        int size = GetSpawnFootprintSize();

        for (int x = gridManager.GetMinX(); x <= gridManager.GetMaxX(); x++)
        {
            for (int y = gridManager.GetMinY(); y <= gridManager.GetMaxY(); y++)
            {
                Vector2Int cell = new Vector2Int(x, y);

                // Big units (3x3) need their whole body to fit.
                if (cell == origin ||
                    !gridManager.IsAreaFree(cell, size))
                {
                    continue;
                }

                int distance = gridManager.GetDistance(origin, cell);

                if (maxSpawnDistance > 0 && distance > maxSpawnDistance)
                    continue;

                free.Add(cell);
            }
        }

        // Shuffle first so equal distances pick a random side.
        for (int i = free.Count - 1; i > 0; i--)
        {
            int j = GameRandom.Range(0, i + 1);
            (free[i], free[j]) = (free[j], free[i]);
        }

        free.Sort((a, b) =>
            gridManager.GetDistance(origin, a)
                .CompareTo(gridManager.GetDistance(origin, b)));

        for (int i = 0; i < free.Count && result.Count < amount; i++)
            result.Add(free[i]);

        return result;
    }

    // How many tiles wide the spawned unit is (3 for a 3x3 boss).
    private int GetSpawnFootprintSize()
    {
        CharacterSO shown = character;

        if (shown == null && unitPrefab != null)
        {
            UnitData data = unitPrefab.GetComponent<UnitData>();
            shown = data != null ? data.GetCharacter() : null;
        }

        return shown != null ? Mathf.Max(1, shown.GetFootprintSize()) : 1;
    }

    public override void AddBehaviours(
        List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        CharacterSO shown = character;

        if (shown == null && unitPrefab != null)
        {
            UnitData data = unitPrefab.GetComponent<UnitData>();
            shown = data != null ? data.GetCharacter() : null;
        }

        AbilityBehaviour behaviour = AbilityBehaviour.Summon();

        if (shown != null)
        {
            behaviour.AddStat("Summons", shown.characterName)
                     .AddStat("Max Health", shown.maxHealth);
        }

        if (spawnCount > 1)
            behaviour.AddStat("Amount", spawnCount);

        if (maxAlive > 0)
        {
            behaviour.AddStat(
                "Alive",
                user != null
                    ? $"{CountAlive(user.gameObject)} / {maxAlive}"
                    : $"max {maxAlive}");
        }

        behaviours.Add(behaviour);
    }
}
