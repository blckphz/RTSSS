using TMPro;
using UnityEngine;

// ISkipsEnemyTurn: an egg is on the enemy team but never takes a turn.
//
// The hatchling is spawned through EncounterSpawner.SpawnUnitDuringFight,
// the same setup as wave enemies and Spawn Unit: character, passives,
// encounter id, spawn particles. Killing the egg stops the hatch.
public class EggBehav : MonoBehaviour, ISkipsEnemyTurn
{
    [Header("Flight")]
    [Tooltip("Seconds every egg is in the air, near or far, so a volley " +
             "of eggs flies and lands together. 0 = use the ability's " +
             "Projectile Speed instead (far eggs take longer).")]
    [SerializeField, Min(0f)] private float flightDuration = 1f;

    [Tooltip("Height of the arc at its top (world units).")]
    [SerializeField, Min(0f)] private float arcHeight = 4f;

    [Tooltip("Extra arc height per tile thrown, so long throws arc higher.")]
    [SerializeField, Min(0f)] private float arcHeightPerTile = 0.35f;

    [Tooltip("Follow the egg with the camera while it flies " +
             "(only when the camera is not in free mode).")]
    [SerializeField] private bool cameraFollowsEgg = true;

    [Tooltip("Grows with its height in the air and casts a shadow on the ground, so it looks like it comes up towards the camera.")]
    [SerializeField] private FlightShadow.Settings heightJuice = new FlightShadow.Settings();

    private readonly FlightShadow flightShadow = new FlightShadow();

    [Header("Landing")]
    [SerializeField] private AudioClip landingClip;
    [SerializeField, Range(0f, 1f)] private float landingVolume = 0.8f;

    [Header("Hatching")]
    [SerializeField] private int roundsToHatch = 3;
    [SerializeField] private GameObject hatchEnemyPrefab;
    [SerializeField] private CharacterSO hatchCharacter;

    [Tooltip("The hatchling waits until the next round before it acts.")]
    [SerializeField] private bool hatchlingWaitsARound = false;

    [Tooltip("Optional text that shows the rounds left until it hatches.")]
    [SerializeField] private TMP_Text countdownText;

    [Header("References")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private RoundManager roundManager;

    private Vector3 startPosition;
    private Vector3 targetPosition;
    private Quaternion originalRotation;

    private float flightTime;
    private float elapsedTime;
    private float currentArcHeight;

    private bool initialized;
    private bool hasLanded;
    private bool hasHatched;

    // Tracks whether this egg currently owns a registered obstacle.
    private bool obstacleRegistered;

    private int roundsRemaining;
    private Vector2Int landedGridPosition;

    private AttackUnit attacker;

    public void Initialize(
        Vector3 targetPosition,
        float speed,
        AttackUnit attacker)
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        this.targetPosition = targetPosition;
        this.attacker = attacker;

        startPosition = transform.position;
        originalRotation = transform.rotation;

        elapsedTime = 0f;

        hasLanded = false;
        hasHatched = false;
        obstacleRegistered = false;
        initialized = true;

        float distance = Vector2.Distance(startPosition, targetPosition);
        float tileSize = gridManager != null
            ? Mathf.Max(0.01f, Vector3.Distance(
                gridManager.GridToWorldPosition(Vector2Int.zero),
                gridManager.GridToWorldPosition(Vector2Int.right)))
            : 1f;

        currentArcHeight = arcHeight + arcHeightPerTile * (distance / tileSize);

        // Same air time for every egg; or, with no duration set, the
        // ability's speed over the ground.
        flightTime = flightDuration > 0f
            ? flightDuration
            : Mathf.Max(0.05f, distance / Mathf.Max(0.01f, speed));

        if (cameraFollowsEgg && CanvasJuiceManager.Instance != null)
            CanvasJuiceManager.Instance.FollowWhile(transform, IsInFlight);

        flightShadow.Begin(transform, startPosition, heightJuice);
    }

    // A real throw: steady over the ground, up and down like a ball.
    private Vector3 GetArcPosition(float t)
    {
        Vector3 position = Vector3.Lerp(startPosition, targetPosition, t);

        position.y += 4f * t * (1f - t) * currentArcHeight;

        return position;
    }

    private void Update()
    {
        if (!initialized || hasLanded)
            return;

        elapsedTime += Time.deltaTime;

        float t = Mathf.Clamp01(elapsedTime / flightTime);

        transform.position = GetArcPosition(t);
        transform.rotation = originalRotation;

        // 0 on the ground, 1 at the top; the shadow stays on the ground.
        flightShadow.Update(4f * t * (1f - t), Vector3.Lerp(startPosition, targetPosition, t));

        if (t >= 1f)
            Land();
    }

    private void Land()
    {
        flightShadow.End();

        if (hasLanded)
            return;

        hasLanded = true;
        initialized = false;

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        landedGridPosition =
            gridManager != null
                ? gridManager.WorldToGridPosition(targetPosition)
                : Vector2Int.zero;

        // Something moved onto the tile while the egg was in the air:
        // roll onto the closest free tile next to it instead of
        // stacking on top of a unit.
        if (gridManager != null &&
            !IsFreeTile(landedGridPosition) &&
            TryGetFreeTileNear(landedGridPosition, out Vector2Int freeTile))
        {
            landedGridPosition = freeTile;
        }

        if (gridManager != null)
        {
            transform.position =
                gridManager.GridToWorldPosition(
                    landedGridPosition
                );

            if (gridManager.IsInsideGrid(landedGridPosition))
            {
                gridManager.RegisterWalkableObstacle(
                    landedGridPosition
                );

                obstacleRegistered = true;
            }
        }
        else
        {
            transform.position = targetPosition;
        }

        GameAudio.PlaySfxAtPoint(landingClip, transform.position, landingVolume);

        if (attacker != null)
            attacker.OnEggLanded();

        StartHatchCountdown();
    }

    private void StartHatchCountdown()
    {
        roundsRemaining = Mathf.Max(1, roundsToHatch);
        UpdateCountdownText();

        if (hatchEnemyPrefab == null)
        {
            Debug.LogWarning(
                $"{name}: no Hatch Enemy Prefab set, this egg will never hatch.",
                this);
        }

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        if (roundManager == null)
            return;

        roundManager.OnRoundChanged += HandleRoundChanged;
        TideManager.TideChanged += HandleTideChanged;
    }

    private void HandleRoundChanged(int currentRound)
    {
        if (!hasLanded || hasHatched)
            return;

        // A killed egg is only switched off, not destroyed: it must
        // not hatch any more.
        if (IsEggDead())
        {
            ReleaseEgg();
            return;
        }

        roundsRemaining--;
        UpdateCountdownText();

        if (roundsRemaining <= 0)
            Hatch();
    }

    public bool IsInFlight() => initialized && !hasLanded;

    public Vector3 GetTargetPosition() => targetPosition;

    private bool IsEggDead()
    {
        HealthManager health = GetComponent<HealthManager>();

        return !gameObject.activeInHierarchy ||
               (health != null && health.IsDead());
    }

    private void UpdateCountdownText()
    {
        if (countdownText == null)
            return;

        countdownText.text = Mathf.Max(0, roundsRemaining).ToString();
    }

    private bool IsFreeTile(Vector2Int cell)
    {
        if (gridManager == null || !gridManager.IsInsideGrid(cell))
            return false;

        return !gridManager.IsWalkableObstacle(cell) &&
               !gridManager.IsCellOccupied(cell) &&
               !gridManager.HasHealthManagerObstacle(cell, gameObject);
    }

    private bool TryGetFreeTileNear(Vector2Int center, out Vector2Int tile)
    {
        return TryGetFreeTileNear(center, 1, out tile);
    }

    // "size" = how many tiles wide the unit that goes there is.
    private bool TryGetFreeTileNear(Vector2Int center, int size, out Vector2Int tile)
    {
        tile = center;

        // Sides first, then corners.
        Vector2Int[] offsets =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
            new Vector2Int(1, 1), new Vector2Int(-1, 1),
            new Vector2Int(1, -1), new Vector2Int(-1, -1)
        };

        int start = GameRandom.Range(0, 4);

        for (int i = 0; i < offsets.Length; i++)
        {
            // Random start among the sides so eggs don't all roll the same way.
            int index = i < 4 ? (start + i) % 4 : i;
            Vector2Int candidate = center + offsets[index];

            bool free = size <= 1
                ? IsFreeTile(candidate)
                : gridManager.IsAreaFree(candidate, size, gameObject);

            if (free)
            {
                tile = candidate;
                return true;
            }
        }

        return false;
    }

    private void Hatch()
    {
        if (hasHatched)
            return;

        if (hatchEnemyPrefab == null)
        {
            return;
        }

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager == null)
            return;

        if (!gridManager.IsInsideGrid(landedGridPosition))
        {
            return;
        }

        // Temporarily remove this egg's obstacle to make room
        // for the hatchling.
        if (obstacleRegistered)
        {
            gridManager.UnregisterWalkableObstacle(
                landedGridPosition
            );

            obstacleRegistered = false;
        }

        // The egg's own health counts as an obstacle on its tile, which
        // made PlaceUnit refuse the hatchling. Switch it off while hatching.
        HealthManager eggHealth = GetComponent<HealthManager>();
        bool eggHealthWasEnabled = eggHealth != null && eggHealth.enabled;

        if (eggHealthWasEnabled)
            eggHealth.enabled = false;

        // Own tile first; if a unit stands there, the closest free side.
        GameObject hatchling = SpawnHatchling(landedGridPosition);

        if (hatchling == null &&
            TryGetFreeTileNear(landedGridPosition, GetHatchlingSize(), out Vector2Int sideTile))
        {
            hatchling = SpawnHatchling(sideTile);
        }

        if (hatchling == null)
        {
            if (eggHealthWasEnabled)
                eggHealth.enabled = true;

            // Keep the egg blocking the tile and retry next round.
            RestoreEggObstacle();

            return;
        }

        hasHatched = true;

        UnsubscribeFromRoundManager();

        Destroy(gameObject);
    }

    // How many tiles wide the hatchling is (big hatchlings need room).
    private int GetHatchlingSize()
    {
        CharacterSO character = hatchCharacter;

        if (character == null && hatchEnemyPrefab != null)
        {
            UnitData data = hatchEnemyPrefab.GetComponent<UnitData>();

            if (data != null)
                character = data.GetCharacter();
        }

        return character != null ? Mathf.Max(1, character.GetFootprintSize()) : 1;
    }

    private GameObject SpawnHatchling(Vector2Int tile)
    {
        EncounterSpawner spawner = FindFirstObjectByType<EncounterSpawner>();

        // Same setup as wave enemies: kills, tally and victory all count it.
        if (spawner != null)
        {
            return spawner.SpawnUnitDuringFight(
                hatchEnemyPrefab,
                hatchCharacter,
                tile,
                null,
                hatchlingWaitsARound);
        }

        // No spawner in the scene (test scenes): set it up by hand.
        GameObject enemy = Instantiate(
            hatchEnemyPrefab,
            gridManager.GridToWorldPosition(tile),
            Quaternion.identity);

        if (hatchCharacter != null)
            AttackUnit.ApplyCharacter(enemy, hatchCharacter);

        PassiveManager passives = enemy.GetComponent<PassiveManager>();

        if (passives != null)
        {
            CharacterSO character = hatchCharacter;

            if (character == null)
            {
                UnitData data = enemy.GetComponent<UnitData>();

                if (data != null)
                    character = data.GetCharacter();
            }

            passives.InitializePassives(
                character != null ? character.GetPassives() : null);
        }

        if (!gridManager.PlaceUnit(enemy, tile))
        {
            Destroy(enemy);
            return null;
        }

        return enemy;
    }

    // The egg was killed: stop counting and free its tile.
    private void ReleaseEgg()
    {
        UnsubscribeFromRoundManager();

        if (obstacleRegistered && !hasHatched && gridManager != null)
        {
            gridManager.UnregisterWalkableObstacle(landedGridPosition);
            obstacleRegistered = false;
        }
    }

    private void OnDisable()
    {
        // HealthManager.Die switches the egg off instead of destroying
        // it, so OnDestroy never ran and the tile stayed blocked.
        if (hasLanded && !hasHatched)
            ReleaseEgg();

        // Gone while still in the air: the thrower waits for the landing
        // to end its attack, so tell it, or its turn never finishes.
        if (initialized && !hasLanded)
        {
            initialized = false;

            if (attacker != null)
                attacker.OnEggLanded();
        }
    }

    private void RestoreEggObstacle()
    {
        if (gridManager == null ||
            hasHatched ||
            !hasLanded ||
            obstacleRegistered)
        {
            return;
        }

        if (!gridManager.IsInsideGrid(landedGridPosition))
            return;

        gridManager.RegisterWalkableObstacle(
            landedGridPosition
        );

        obstacleRegistered = true;
    }

    // The tide shrank the board and this egg's tile is gone: roll it to
    // the closest free tile that is still on the board (units are
    // pushed the same way by the GridManager).
    private void HandleTideChanged()
    {
        if (!hasLanded || hasHatched || gridManager == null)
            return;

        if (gridManager.IsInsideGrid(landedGridPosition))
            return;

        // The grid already dropped the old obstacle cell.
        obstacleRegistered = false;

        if (!TryGetClosestFreeTileOnBoard(landedGridPosition, out Vector2Int tile))
            return;

        Vector3 from = transform.position;

        landedGridPosition = tile;
        transform.position = gridManager.GridToWorldPosition(tile);

        RestoreEggObstacle();

        TidePushEffect.Play(gameObject, from, new TidePushEffect.Settings());
    }

    private bool TryGetClosestFreeTileOnBoard(Vector2Int from, out Vector2Int result)
    {
        result = from;
        int best = int.MaxValue;

        for (int x = gridManager.GetMinX(); x <= gridManager.GetMaxX(); x++)
        {
            for (int y = gridManager.GetMinY(); y <= gridManager.GetMaxY(); y++)
            {
                Vector2Int cell = new Vector2Int(x, y);

                if (!IsFreeTile(cell))
                    continue;

                int distance = (cell - from).sqrMagnitude;

                if (distance < best)
                {
                    best = distance;
                    result = cell;
                }
            }
        }

        return best != int.MaxValue;
    }

    private void UnsubscribeFromRoundManager()
    {
        TideManager.TideChanged -= HandleTideChanged;

        if (roundManager != null)
            roundManager.OnRoundChanged -= HandleRoundChanged;
    }

    private void OnDestroy()
    {
        flightShadow.End();
        UnsubscribeFromRoundManager();

        // If the egg is destroyed before hatching,
        // free the tile so it doesn't remain permanently blocked.
        if (obstacleRegistered && !hasHatched && gridManager != null)
        {
            gridManager.UnregisterWalkableObstacle(
                landedGridPosition
            );

            obstacleRegistered = false;
        }
    }
}
