using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(
    fileName = "EggAttack",
    menuName = "Combat/Abilities/EggAttack"
)]
public class EggAbil : AbilitySO
{
    [Header("Egg Projectile")]
    [SerializeField] private GameObject eggPrefab;

    [SerializeField, Min(0.01f)]
    private float projectileSpeed = 8f;

    [Header("Barricade Targeting")]
    [Tooltip("How much the egg prefers extending an existing barricade.")]
    [SerializeField, Min(0f)]
    private float barricadeBonus = 12f;

    [Tooltip("How strongly the egg prefers the side facing the pond when retreating.")]
    [SerializeField, Min(0f)]
    private float pondDirectionWeight = 100f;

    [Header("Ensnare Pattern")]
    [Tooltip("Bonus for landing behind the player.")]
    [SerializeField, Min(0f)]
    private float behindPlayerBonus = 100f;

    [Tooltip("Bonus for landing beside the player.")]
    [SerializeField, Min(0f)]
    private float sidePlayerBonus = 75f;

    [Tooltip("Penalty for landing between the lobster and player.")]
    [SerializeField, Min(0f)]
    private float frontPlayerPenalty = 100f;

    public GameObject GetEggPrefab() => eggPrefab;

    public float GetProjectileSpeed() => projectileSpeed;

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        if (user == null || gridManager == null)
        {
            return false;
        }

        if (eggPrefab == null)
        {
            return false;
        }

        IRetreatingUnit boss =
            user.GetComponent<IRetreatingUnit>();

        bool isRetreating =
            boss != null && boss.IsRetreating();

        if (!TryGetBarricadeTile(
            gridManager,
            user,
            out targetTile))
        {
            return false;
        }

        Transform spawnPoint =
            user.transform.Find("AbilitySpawnPoint");

        Vector3 spawnPosition = spawnPoint != null
            ? spawnPoint.position
            : user.transform.position;

        Vector3 targetPosition =
            gridManager.GridToWorldPosition(targetTile);

        targetPosition.z = spawnPosition.z;

        GameObject egg = Instantiate(
            eggPrefab,
            spawnPosition,
            Quaternion.identity
        );

        if (egg == null)
        {
            return false;
        }

        EggBehav eggBehaviour =
            egg.GetComponent<EggBehav>();

        if (eggBehaviour == null)
        {
            Destroy(egg);
            return false;
        }

        AttackUnit attacker =
            user.GetComponent<AttackUnit>();

        if (attacker == null)
        {
            Destroy(egg);
            return false;
        }

        eggBehaviour.Initialize(
            targetPosition,
            projectileSpeed,
            attacker
        );

        return true;
    }

    public override bool Use(
        GameObject user,
        GameObject target)
    {
        if (user == null)
        {
            return false;
        }

        GridManager gridManager =
            FindGrid();

        if (gridManager == null)
        {
            return false;
        }

        return UseAtTile(
            user,
            gridManager,
            Vector2Int.zero
        );
    }

    private bool TryGetBarricadeTile(
        GridManager gridManager,
        GameObject lobster,
        out Vector2Int selectedTile)
    {
        selectedTile = Vector2Int.zero;

        List<AttackUnit> players =
            CombatUtility.GetUnitsByTeam(Team.Player);

        if (players == null || players.Count == 0)
        {
            return false;
        }

        // Any boss with a home spot (IRetreatingUnit), not only the lobster.
        IRetreatingUnit boss =
            lobster.GetComponent<IRetreatingUnit>();

        bool isRetreating =
            boss != null && boss.IsRetreating();

        Vector2Int pondTile = Vector2Int.zero;

        if (boss != null)
            pondTile = boss.GetHomeTile();

        Vector2Int lobsterTile =
            gridManager.WorldToGridPosition(
                lobster.transform.position
            );

        Vector2Int[] directions =
        {
            new Vector2Int( 0,  1),
            new Vector2Int( 0, -1),
            new Vector2Int(-1,  0),
            new Vector2Int( 1,  0),
            new Vector2Int(-1,  1),
            new Vector2Int( 1,  1),
            new Vector2Int(-1, -1),
            new Vector2Int( 1, -1)
        };

        HashSet<Vector2Int> checkedTiles =
            new HashSet<Vector2Int>();

        List<Vector2Int> candidates =
            new List<Vector2Int>();

        List<float> scores =
            new List<float>();

        float bestScore = float.NegativeInfinity;

        for (int p = 0; p < players.Count; p++)
        {
            AttackUnit player = players[p];

            if (player == null ||
                !player.gameObject.activeInHierarchy)
            {
                continue;
            }

            HealthManager health =
                player.GetComponent<HealthManager>();

            if (health != null && !health.IsAlive())
            {
                continue;
            }

            // The tile the player is on (or walking to), not where the
            // sprite happens to be mid-step.
            Vector2Int playerTile =
                player.GetLogicalGridPosition();

            Vector2 directionToPlayer = new Vector2(
                playerTile.x - lobsterTile.x,
                playerTile.y - lobsterTile.y
            );

            if (directionToPlayer.sqrMagnitude > 0.001f)
                directionToPlayer.Normalize();

            Vector2 directionToPond = new Vector2(
                pondTile.x - playerTile.x,
                pondTile.y - playerTile.y
            );

            if (directionToPond.sqrMagnitude > 0.001f)
                directionToPond.Normalize();

            for (int d = 0; d < directions.Length; d++)
            {
                Vector2Int offset = directions[d];

                Vector2Int candidate =
                    playerTile + offset;

                if (!checkedTiles.Add(candidate))
                {
                    continue;
                }

                if (!gridManager.IsInsideGrid(candidate))
                {
                    continue;
                }

                if (gridManager.IsWalkableObstacle(candidate))
                {
                    continue;
                }

                if (gridManager.IsCellOccupied(candidate))
                {
                    continue;
                }

                // Barrels, props, and eggs still in the air.
                if (gridManager.HasHealthManagerObstacle(candidate) ||
                    IsEggHeadingTo(gridManager, candidate))
                {
                    continue;
                }

                Vector2 candidateDirection =
                    new Vector2(offset.x, offset.y).normalized;

                float score = 0f;

                if (isRetreating)
                {
                    float directionScore = Vector2.Dot(
                        candidateDirection,
                        directionToPond
                    );

                    score +=
                        directionScore * pondDirectionWeight;
                }

                else
                {
                    float forwardDot = Vector2.Dot(
                        candidateDirection,
                        directionToPlayer
                    );

                    if (forwardDot > 0.5f)
                    {
                        score += behindPlayerBonus;
                    }
                    else if (Mathf.Abs(forwardDot) <= 0.5f)
                    {
                        score += sidePlayerBonus;
                    }
                    else
                    {
                        score -= frontPlayerPenalty;
                    }
                }

                int nearbyEggObstacles =
                    CountAdjacentObstacles(
                        gridManager,
                        candidate
                    );

                score +=
                    nearbyEggObstacles * barricadeBonus;

                candidates.Add(candidate);
                scores.Add(score);

                if (score > bestScore)
                    bestScore = score;
            }
        }

        if (candidates.Count == 0)
        {
            return false;
        }

        List<int> bestCandidates =
            new List<int>();

        const float scoreTolerance = 0.01f;

        for (int i = 0; i < candidates.Count; i++)
        {
            if (scores[i] >= bestScore - scoreTolerance)
                bestCandidates.Add(i);
        }

        int selectedIndex = bestCandidates[
            GameRandom.Range(0, bestCandidates.Count)
        ];

        selectedTile = candidates[selectedIndex];

        return true;
    }

    private static bool IsEggHeadingTo(GridManager gridManager, Vector2Int tile)
    {
        EggBehav[] eggs = FindObjectsByType<EggBehav>(FindObjectsSortMode.None);

        for (int i = 0; i < eggs.Length; i++)
        {
            if (eggs[i] != null &&
                eggs[i].IsInFlight() &&
                gridManager.WorldToGridPosition(eggs[i].GetTargetPosition()) == tile)
            {
                return true;
            }
        }

        return false;
    }

    private int CountAdjacentObstacles(
        GridManager gridManager,
        Vector2Int position)
    {
        int count = 0;

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0)
                    continue;

                Vector2Int neighbour =
                    position + new Vector2Int(x, y);

                if (gridManager.IsWalkableObstacle(neighbour))
                    count++;
            }
        }

        return count;
    }

    // The attack is finished when the egg lands, not when the throw
    // animation ends.
    public override bool FinishesOnExternalSignal => true;
}
