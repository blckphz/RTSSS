using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public static class CombatUtility
{
    private static bool playerInputLocked;

    // Locked during the enemy turn and while the game is paused.
    public static bool IsPlayerInputLocked()
    {
        return playerInputLocked || EscManager.isPaused;
    }

    public static void SetPlayerInputLocked(bool locked)
    {
        playerInputLocked = locked;
    }

    public static bool IsPlayerTurnInputAllowed(
        AttackUnit unit
    )
    {
        if (unit == null)
        {
            return false;
        }

        if (IsPlayerInputLocked())
        {
            return false;
        }

        Team team = unit.GetTeam();

        return team == Team.Player ||
               team == Team.Ally;
    }

    public static List<AttackUnit> GetAllUnits()
    {
        return CollectUnits(false);
    }

    public static List<AttackUnit> GetAllAliveUnits()
    {
        return CollectUnits(true);
    }

    // Reads AttackUnit.Registry instead of searching the scene.
    // Sorted by instance id, the same order FindObjectsOfType gave,
    // so the turn order of units doesn't change.
    private static List<AttackUnit> CollectUnits(bool aliveOnly)
    {
        IReadOnlyList<AttackUnit> registry = AttackUnit.Registry;

        List<AttackUnit> units =
            new List<AttackUnit>(registry.Count);

        for (int i = 0; i < registry.Count; i++)
        {
            AttackUnit unit = registry[i];

            if (!IsValidUnit(unit))
                continue;

            if (aliveOnly && unit.IsDead())
                continue;

            units.Add(unit);
        }

        units.Sort(CompareInstanceId);

        return units;
    }

    private static readonly System.Comparison<AttackUnit> CompareInstanceId =
        (a, b) => a.GetEntityId().CompareTo(b.GetEntityId());

    public static List<GameObject> GetAllUnitObjects()
    {
        List<GameObject> objects =
            new List<GameObject>();

        List<AttackUnit> units =
            GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null)
            {
                objects.Add(
                    units[i].gameObject
                );
            }
        }

        return objects;
    }

    public static List<AttackUnit> GetUnitsByTeam(
        Team team
    )
    {
        List<AttackUnit> units =
            new List<AttackUnit>();

        List<AttackUnit> allUnits =
            GetAllAliveUnits();

        for (int i = 0; i < allUnits.Count; i++)
        {
            AttackUnit unit =
                allUnits[i];

            if (unit == null)
            {
                continue;
            }

            if (unit.GetTeam() == team)
            {
                units.Add(unit);
            }
        }

        return units;
    }

    public static List<GameObject> GetObjectsByTeam(
        Team team
    )
    {
        List<GameObject> objects =
            new List<GameObject>();

        List<AttackUnit> units =
            GetUnitsByTeam(team);

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null)
            {
                objects.Add(
                    units[i].gameObject
                );
            }
        }

        return objects;
    }

    public static int GetUnitCount(
        Team team
    )
    {
        return GetUnitsByTeam(team).Count;
    }

    public static bool IsValidUnit(
        AttackUnit unit
    )
    {
        if (unit == null)
        {
            return false;
        }

        if (!unit.gameObject.activeInHierarchy)
        {
            return false;
        }

        return true;
    }

    public static bool IsAlive(
        AttackUnit unit
    )
    {
        return IsValidUnit(unit) &&
               !unit.IsDead();
    }

    public static List<AttackUnit> GetEnemiesFor(
        AttackUnit attacker
    )
    {
        List<AttackUnit> enemies =
            new List<AttackUnit>();

        if (attacker == null)
        {
            return enemies;
        }

        List<AttackUnit> allUnits =
            GetAllAliveUnits();

        Team attackerTeam =
            attacker.GetTeam();

        for (int i = 0; i < allUnits.Count; i++)
        {
            AttackUnit candidate =
                allUnits[i];

            if (
                candidate == null ||
                candidate == attacker
            )
            {
                continue;
            }

            if (
                candidate.GetTeam() ==
                attackerTeam
            )
            {
                continue;
            }

            enemies.Add(
                candidate
            );
        }

        return enemies;
    }

    public static GameObject FindNearestEnemy(
        AttackUnit attacker,
        GridManager gridManager
    )
    {
        if (attacker == null)
        {
            return null;
        }

        List<AttackUnit> enemies =
            GetEnemiesFor(attacker);

        if (enemies.Count == 0)
        {
            return null;
        }

        AttackUnit closest = null;
        int closestDistance = int.MaxValue;

        Vector2Int attackerPosition =
            gridManager != null
                ? gridManager.WorldToGridPosition(
                    attacker.transform.position
                )
                : Vector2Int.zero;

        for (int i = 0; i < enemies.Count; i++)
        {
            AttackUnit candidate =
                enemies[i];

            if (candidate == null)
            {
                continue;
            }

            int distance;

            if (gridManager != null)
            {
                Vector2Int candidatePosition =
                    gridManager.WorldToGridPosition(
                        candidate.transform.position
                    );

                distance =
                    gridManager.GetDistance(
                        attackerPosition,
                        candidatePosition
                    );
            }
            else
            {
                distance =
                    Mathf.RoundToInt(
                        Vector3.Distance(
                            attacker.transform.position,
                            candidate.transform.position
                        )
                    );
            }

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = candidate;
            }
        }

        return closest != null
            ? closest.gameObject
            : null;
    }

    public static bool CanAttackTarget(
        AttackUnit attacker,
        GameObject target
    )
    {
        if (
            attacker == null ||
            target == null
        )
        {
            return false;
        }

        if (attacker.IsDead())
        {
            return false;
        }

        return attacker.IsValidTarget(
            target
        );
    }

    public static int ExecuteAllAvailableAttacks(
        AttackUnit attacker
    )
    {
        if (attacker == null)
        {
            return 0;
        }

        UnitAttackBrain brain =
            attacker.GetComponent<UnitAttackBrain>();

        if (brain == null)
        {
            return 0;
        }

        return brain.UseAllAvailableAbilities();
    }

    public static IEnumerator ExecuteUnitTurnCoroutine(
        AttackUnit unit,
        GridManager gridManager
    )
    {
        if (
            unit == null ||
            unit.IsDead()
        )
        {
            yield break;
        }

        if (unit.GetTeam() == Team.Player)
        {
            yield break;
        }

        UnitAttackBrain attackBrain =
            unit.GetComponent<UnitAttackBrain>();

        UnitMoveBrain moveBrain =
            unit.GetComponent<UnitMoveBrain>();

        if (
            attackBrain != null &&
            !unit.IsDead()
        )
        {
            yield return attackBrain
                .UseAllAvailableAbilitiesCoroutine();
        }

        if (
            moveBrain != null &&
            !unit.IsDead() &&
            moveBrain.CanMoveThisTurn()
        )
        {
            yield return moveBrain.MoveTowardsEnemy();
        }

        if (
            attackBrain != null &&
            !unit.IsDead()
        )
        {
            yield return attackBrain
                .UseAllAvailableAbilitiesCoroutine();
        }
    }

    public static string ExecuteUnitTurn(
        AttackUnit unit,
        GridManager gridManager
    )
    {
        if (
            unit == null ||
            unit.IsDead()
        )
        {
            return string.Empty;
        }

        if (unit.GetTeam() == Team.Player)
        {
            return string.Empty;
        }

        UnitAttackBrain attackBrain =
            unit.GetComponent<UnitAttackBrain>();

        if (attackBrain != null)
        {
            int attacks =
                attackBrain.UseAllAvailableAbilities();

            if (attacks > 0)
            {
                return attackBrain.GetPrimaryAbilityName();
            }
        }

        return string.Empty;
    }

    public static IEnumerator ExecuteEnemyTurn(
        AttackUnit enemy,
        bool moveFirst
    )
    {
        if (
            enemy == null ||
            enemy.IsDead()
        )
        {
            yield break;
        }

        if (enemy.GetTeam() == Team.Player)
        {
            yield break;
        }

        UnitAttackBrain attackBrain =
            enemy.GetComponent<UnitAttackBrain>();

        UnitMoveBrain moveBrain =
            enemy.GetComponent<UnitMoveBrain>();

        if (attackBrain == null)
        {
            yield break;
        }

        if (
            !moveFirst &&
            !enemy.IsDead()
        )
        {
            yield return attackBrain
                .UseAllAvailableAbilitiesCoroutine();
        }

        if (
            moveBrain != null &&
            !enemy.IsDead() &&
            moveBrain.CanMoveThisTurn()
        )
        {
            yield return moveBrain.MoveTowardsEnemy();
        }

        if (!enemy.IsDead())
        {
            bool hasPostMoveAbility =
                attackBrain.HasAbilityUsableAfterMovement();

            bool shouldAttackAfterMoving =
                hasPostMoveAbility;

            if (shouldAttackAfterMoving)
            {
                yield return attackBrain
                    .UseAllAvailableAbilitiesCoroutine();
            }
        }
    }

    public static GridManager FindGridManager()
    {
        return Object.FindObjectOfType<GridManager>();
    }

    public static Vector2Int GetGridPosition(
        AttackUnit unit,
        GridManager gridManager
    )
    {
        if (
            unit == null ||
            gridManager == null
        )
        {
            return Vector2Int.zero;
        }

        return gridManager.WorldToGridPosition(
            unit.transform.position
        );
    }

    public static bool HasTeamAlive(
        Team team
    )
    {
        return GetUnitCount(team) > 0;
    }

    public static bool AreEnemiesDefeated()
    {
        return !HasTeamAlive(
            Team.Enemy
        );
    }

    public static bool ArePlayerUnitsDefeated()
    {
        bool playerAlive =
            HasTeamAlive(
                Team.Player
            );

        bool allyAlive =
            HasTeamAlive(
                Team.Ally
            );

        return !playerAlive &&
               !allyAlive;
    }
}