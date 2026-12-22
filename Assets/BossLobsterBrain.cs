using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class BossLobsterBrain : MonoBehaviour,
    ICustomEnemyTurn,
    ICustomMovePreview,
    IRetreatingUnit
{
    [Header("References")]
    [SerializeField] private UnitMoveBrain moveBrain;
    [SerializeField] private AttackUnit attackUnit;
    [SerializeField] private HealthManager healthManager;
    [UnityEngine.Serialization.FormerlySerializedAs("waterManager")]
    [SerializeField] private TideManager tideManager;

    [Header("Low Health Retreat")]
    [SerializeField, Range(0.01f, 1f)]
    private float retreatHealthThreshold = 0.25f;

    [Tooltip("Back in the water, it stays and heals until its health " +
             "is at least this much, then it goes back to fighting " +
             "(and can retreat again later).")]
    [SerializeField, Range(0.01f, 1f)]
    private float returnHealthThreshold = 0.5f;

    [Header("Retreat")]
    [SerializeField] private bool retreating;

    [SerializeField, Min(0)]
    private int retreatArrivalDistance = 0;

    private Vector2Int spawnTile;
    private bool spawnTileCached;
    private bool lowHealthRetreatTriggered;
    private bool retreatRoutineRunning;

    public bool isOnLand;

    private Coroutine retreatCoroutine;
    private EncounterManager encounterManager;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        HealthManager.OnHealthChanged += HandleHealthChanged;
        TideManager.TideChanged += RefreshWaterStatus;
    }

    private void OnDisable()
    {
        HealthManager.OnHealthChanged -= HandleHealthChanged;
        TideManager.TideChanged -= RefreshWaterStatus;

        if (retreatCoroutine != null)
        {
            StopCoroutine(retreatCoroutine);
            retreatCoroutine = null;
        }

        retreatRoutineRunning = false;
    }

    private void Start()
    {
        CacheReferences();
        CacheSpawnTile();

        RefreshWaterStatus();
        CheckCurrentHealth();
    }

    private void CacheReferences()
    {
        if (moveBrain == null)
            moveBrain = GetComponent<UnitMoveBrain>();

        if (attackUnit == null)
            attackUnit = GetComponent<AttackUnit>();

        if (healthManager == null)
            healthManager = GetComponent<HealthManager>();

        if (tideManager == null)
            tideManager = FindFirstObjectByType<TideManager>();
    }

    private void CacheSpawnTile()
    {
        if (spawnTileCached)
            return;

        CacheReferences();

        if (moveBrain == null)
        {
            return;
        }

        if (moveBrain.TryGetCurrentTile(out Vector2Int initialTile))
        {
            spawnTile = initialTile;
            spawnTileCached = true;
        }
    }

    public Vector2Int GetSpawnTile()
    {
        CacheSpawnTile();
        return spawnTile;
    }

    // IRetreatingUnit: home is the pond it came out of.
    public Vector2Int GetHomeTile() => GetSpawnTile();

    private void HandleHealthChanged(HealthManager changedHealth)
    {
        if (changedHealth == null)
            return;

        if (changedHealth.gameObject != gameObject)
            return;

        CheckHealthForRetreat(changedHealth);
        CheckHealthForReturn(changedHealth);
    }

    private void CheckCurrentHealth()
    {
        CacheReferences();

        if (healthManager != null)
            CheckHealthForRetreat(healthManager);
    }

    private void CheckHealthForRetreat(HealthManager currentHealth)
    {
        if (currentHealth == null || lowHealthRetreatTriggered)
            return;

        int currentHP = currentHealth.GetHealth();
        int maxHP = Mathf.Max(1, currentHealth.GetMaxHealth());

        float healthFraction = (float)currentHP / maxHP;

        if (healthFraction <= retreatHealthThreshold)
        {
            lowHealthRetreatTriggered = true;

            BeginRetreat();
        }
    }

    // Healed enough while retreating: back to the fight.
    private void CheckHealthForReturn(HealthManager currentHealth)
    {
        if (currentHealth == null || !retreating || !lowHealthRetreatTriggered)
            return;

        float healthFraction =
            (float)currentHealth.GetHealth() / Mathf.Max(1, currentHealth.GetMaxHealth());

        if (healthFraction >= Mathf.Max(returnHealthThreshold, retreatHealthThreshold + 0.01f))
        {
            EndRetreat();
            lowHealthRetreatTriggered = false;
        }
    }

    // Called when the tide moves (TideManager.TideChanged) and after
    // each retreat step. Uses the same water check as everything else.
    public void RefreshWaterStatus()
    {
        CacheReferences();

        // No water in this level = on land. (Before, a level without
        // water showed the boss as "On Water".)
        isOnLand = !TideManager.IsUnitInWater(attackUnit);
    }

    // Only used for the "On Water" status in the unit panel. The water
    // damage reduction and healing are now the Water Affinity passive.
    public bool IsOnWater()
    {
        RefreshWaterStatus();

        return !isOnLand;
    }

    public void SetOnWater(bool value)
    {
        RefreshWaterStatus();
    }

    public bool IsRetreating()
    {
        return retreating;
    }

    public void BeginRetreat()
    {
        CacheReferences();
        CacheSpawnTile();

        retreating = true;
    }

    public void EndRetreat()
    {
        retreating = false;

        if (retreatCoroutine != null)
        {
            StopCoroutine(retreatCoroutine);
            retreatCoroutine = null;
        }

        retreatRoutineRunning = false;
    }

    // ICustomEnemyTurn: while retreating, the boss runs its own turn
    // (use every ability, then walk toward the pond) instead of the
    // standard enemy turn.
    public bool WantsCustomTurn()
    {
        return IsRetreating();
    }

    public IEnumerator RunCustomTurn()
    {
        CacheReferences();

        UnitAttackBrain attackBrain = GetComponent<UnitAttackBrain>();

        if (attackBrain != null &&
            attackUnit != null &&
            !attackUnit.IsDead())
        {
            yield return attackBrain.UseAllAvailableAbilitiesCoroutine();
        }

        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (encounterManager != null && encounterManager.IsFinished())
            yield break;

        if ((attackUnit != null && attackUnit.IsDead()) ||
            !IsRetreating() ||
            moveBrain == null)
        {
            yield break;
        }

        yield return StartCoroutine(TryRetreat());

        while (moveBrain != null && moveBrain.IsMoving())
            yield return null;
    }

    // Walks toward the water one step at a time until it stands in it or
    // runs out of steps. The goal is picked again every step:
    //  - the closest tile (by walking) where its body touches water;
    //  - no water it can reach: as close to its spawn tile as it can get.
    // Before, it only ever aimed for its exact spawn tile, so it froze
    // for the rest of the fight when that tile was taken (one of its own
    // eggs, the hero) or the tide had taken it off the board.
    public IEnumerator TryRetreat()
    {
        CacheReferences();
        CacheSpawnTile();

        UnitMoveBrainManager pathManager = UnitMoveBrainManager.Instance;

        if (moveBrain == null || pathManager == null)
            yield break;

        retreatRoutineRunning = true;

        List<Vector2Int> path = new List<Vector2Int>();

        try
        {
            while (retreating)
            {
                while (moveBrain != null && moveBrain.IsMoving())
                    yield return null;

                if (moveBrain == null || !retreating)
                    yield break;

                // In the water: stay and heal (see CheckHealthForReturn).
                if (TideManager.IsUnitInWater(attackUnit))
                    yield break;

                if (moveBrain.GetStepsRemaining() <= 0)
                    yield break;

                Vector2Int currentTile = moveBrain.GetCurrentTile();

                if (!FindRetreatPath(currentTile, path, out bool reachesWater))
                {
                    // Nowhere better to go. With no water at all, the old
                    // rule: arriving at the spawn ends the retreat.
                    if (!reachesWater && !HasAnyWaterOnBoard())
                        retreating = false;

                    yield break;
                }

                if (!moveBrain.TryMoveTo(path[1]))
                    yield break;

                while (moveBrain != null && moveBrain.IsMoving())
                    yield return null;

                if (moveBrain == null || !retreating)
                    yield break;

                RefreshWaterStatus();

                yield return null;
            }
        }
        finally
        {
            retreatRoutineRunning = false;
            retreatCoroutine = null;
        }
    }

    private readonly Dictionary<Vector2Int, int> retreatReach = new Dictionary<Vector2Int, int>(256);
    private readonly List<Vector2Int> footprintCells = new List<Vector2Int>(9);

    // The path (path[0] = where it stands) to the best retreat tile.
    // False when it should not move.
    private bool FindRetreatPath(Vector2Int currentTile, List<Vector2Int> path, out bool reachesWater)
    {
        path.Clear();
        reachesWater = false;

        UnitMoveBrainManager pathManager = UnitMoveBrainManager.Instance;
        GridManager grid = moveBrain != null ? moveBrain.GetGridManager() : null;

        if (pathManager == null || grid == null)
            return false;

        bool diagonal = moveBrain.CanWalkDiagonally();

        // Every tile it can walk to, however far.
        pathManager.GetReachableCellDistances(currentTile, 999, diagonal, retreatReach, gameObject);

        Vector2Int best = currentTile;
        int bestSteps = int.MaxValue;

        foreach (KeyValuePair<Vector2Int, int> entry in retreatReach)
        {
            if (entry.Value < bestSteps && IsWaterUnderBody(grid, entry.Key))
            {
                bestSteps = entry.Value;
                best = entry.Key;
                reachesWater = true;
            }
        }

        if (!reachesWater)
        {
            if (!spawnTileCached)
                return false;

            // As close to the spawn as it can get; fewer steps on a tie.
            int bestDistance = pathManager.GetMovementDistance(currentTile, spawnTile, diagonal);

            if (bestDistance <= retreatArrivalDistance)
                return false;

            foreach (KeyValuePair<Vector2Int, int> entry in retreatReach)
            {
                int distance = pathManager.GetMovementDistance(entry.Key, spawnTile, diagonal);

                if (distance < bestDistance ||
                    (distance == bestDistance && entry.Value < bestSteps && best != currentTile))
                {
                    bestDistance = distance;
                    bestSteps = entry.Value;
                    best = entry.Key;
                }
            }
        }

        if (best == currentTile)
            return false;

        return pathManager.FindPath(currentTile, best, diagonal, path, gameObject) &&
               path.Count >= 2;
    }

    private bool IsWaterUnderBody(GridManager grid, Vector2Int anchor)
    {
        TerrainManager terrain = TerrainManager.Instance;

        if (terrain == null)
            return false;

        grid.GetFootprintCells(gameObject, anchor, footprintCells);

        for (int i = 0; i < footprintCells.Count; i++)
        {
            if (terrain.IsWaterAt(footprintCells[i]))
                return true;
        }

        return false;
    }

    private bool HasAnyWaterOnBoard()
    {
        TerrainManager terrain = TerrainManager.Instance;
        GridManager grid = moveBrain != null ? moveBrain.GetGridManager() : null;

        if (terrain == null || grid == null)
            return false;

        for (int x = grid.GetMinX(); x <= grid.GetMaxX(); x++)
        {
            for (int y = grid.GetMinY(); y <= grid.GetMaxY(); y++)
            {
                if (terrain.IsWaterAt(new Vector2Int(x, y)))
                    return true;
            }
        }

        return false;
    }

    // ICustomMovePreview: while retreating, the move preview shows the
    // walk to the water instead of the normal walk toward the hero.
    public bool OverridesMovePreview() => IsRetreating();

    public bool TryGetPredictedMoveTile(int steps, out Vector2Int tile)
    {
        tile = moveBrain != null ? moveBrain.GetCurrentTile() : Vector2Int.zero;

        if (moveBrain == null || steps <= 0 || TideManager.IsUnitInWater(attackUnit))
            return false;

        List<Vector2Int> path = new List<Vector2Int>();

        if (!FindRetreatPath(tile, path, out _))
            return false;

        tile = path[Mathf.Min(steps, path.Count - 1)];
        return true;
    }
}