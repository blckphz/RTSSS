using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "Shotgun",
    menuName = "Combat/Abilities/Shotgun"
)]
public class ShotgunBehav : AbilitySO
{
    [Header("Shotgun Damage Falloff")]

    [Tooltip(
        "Damage multiplier at the maximum shotgun range. " +
        "For example, 0.8 means the furthest enemies take 80% damage."
    )]
    [SerializeField, Range(0f, 1f)]
    private float minimumDamageMultiplier = 0.8f;

    public override bool Use(
        GameObject user,
        GameObject target
    )
    {
        if (user == null)
        {
            return false;
        }

        if (!CanUseAfterMovement(user))
        {
            return false;
        }

        GridManager gridManager =
            FindGrid();

        if (gridManager == null)
        {
            return false;
        }

        List<GameObject> enemies =
            GetAffectedEnemies(
                gridManager,
                user,
                target
            );

        if (enemies.Count == 0)
        {
            return false;
        }

        // One crit roll per shot; the falloff is applied after it.
        int baseDamage = CalculateDamage(
            user,
            GetEffectiveDamage(user),
            out _);

        Vector2Int userTile =
            GetUserGridPosition(gridManager, user);

        int maxRange =
            Mathf.Max(
                1,
                GetEffectiveRange(user)
            );

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null)
            {
                continue;
            }

            HealthManager healthManager =
                enemy.GetComponent<HealthManager>();

            if (healthManager == null)
            {
                continue;
            }

            if (healthManager.IsDead())
            {
                continue;
            }

            Vector2Int enemyTile =
                GetUserGridPosition(gridManager, enemy);

            // Calculate distance
            //
            // Uses Manhattan/grid distance.
            //
            // 1 tile away = 1
            // 2 tiles away = 2
            // 3 tiles away = 3
            // etc.

            int distance =
                Mathf.Abs(
                    enemyTile.x - userTile.x
                )
                +
                Mathf.Abs(
                    enemyTile.y - userTile.y
                );

            // Damage falloff
            //
            // The falloff ALWAYS goes from:
            //
            // Near = 100%
            // Far  = minimumDamageMultiplier
            //
            // Example with minimum = 0.8:
            //
            // Range 3:
            // 100%
            // 90%
            // 80%
            //
            // Range 5:
            // 100%
            // 95%
            // 90%
            // 85%
            // 80%
            //

            float t =
                (float)(distance - 1)
                /
                Mathf.Max(
                    1,
                    maxRange - 1
                );

            t =
                Mathf.Clamp01(t);

            float damageMultiplier =
                Mathf.Lerp(
                    1f,
                    minimumDamageMultiplier,
                    t
                );

            int finalDamage =
                Mathf.RoundToInt(
                    baseDamage *
                    damageMultiplier
                );

            healthManager.TakeDamage(
                finalDamage,
                GetDamageType(),
                GetAttackType(),
                user
            );
        }

        return true;
    }

    public List<GameObject> GetAffectedEnemies(
        GridManager gridManager,
        GameObject user,
        GameObject target = null
    )
    {
        List<GameObject> enemies =
            new List<GameObject>();

        if (
            gridManager == null ||
            user == null
        )
        {
            return enemies;
        }

        // Get shotgun affected tiles
        //
        // AbilitySO.GetHitboxTiles() handles:
        //
        // - Aim direction (mouse for the player, the target for AI)
        // - Shotgun width
        // - Range
        // - Minimum distance

        List<Vector2Int> affectedTiles =
            GetHitboxTiles(
                gridManager,
                user,
                target
            );

        if (affectedTiles == null)
        {
            return enemies;
        }

        foreach (Vector2Int tile in affectedTiles)
        {
            GameObject unit =
                gridManager.GetUnitAt(tile);

            if (unit == null)
            {
                continue;
            }

            if (unit == user)
            {
                continue;
            }

            if (!unit.activeInHierarchy)
            {
                continue;
            }

            AttackUnit attackUnit =
                unit.GetComponent<AttackUnit>();

            if (attackUnit == null)
            {
                continue;
            }

            if (attackUnit.IsDead())
            {
                continue;
            }

            if (!CanTargetObject(user, unit))
            {
                continue;
            }

            if (!enemies.Contains(unit))
            {
                enemies.Add(unit);
            }
        }

        return enemies;
    }

    public override bool IsDirectional => true;
}
