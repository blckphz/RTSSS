using System.Collections.Generic;
using UnityEngine;

// "Smart enemy" helpers for explosive barrels.
//
// A barrel is worth shooting for a unit when its blast would hit the
// other side (the hero, allies, turrets, the beacon) and NOT the unit
// itself. Other enemies in the blast count against it.
// Used by UnitAttackBrain (what to shoot) and UnitMoveBrain (where to
// stand: a tile to shoot from, out of every blast).
public static class BarrelTactics
{
    private static readonly List<Vector2Int> blast = new List<Vector2Int>();
    private static readonly List<Vector2Int> footprint = new List<Vector2Int>();

    // Positive = good for "user" to blow up. 0 or less = don't.
    public static int ScoreBarrel(AttackUnit user, ExplosiveBarrel barrel, GridManager grid)
    {
        if (user == null || barrel == null || grid == null || barrel.HasExploded())
            return 0;

        barrel.GetBlastTiles(grid, blast);

        if (blast.Count == 0)
            return 0;

        Team userTeam = user.GetTeam();
        int score = 0;
        bool hitsFoe = false;

        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null || unit.GetComponent<ExplosiveBarrel>() != null)
                continue;

            if (!IsInBlast(unit, grid))
                continue;

            // Never blow yourself up.
            if (unit == user)
                return 0;

            if (unit.GetTeam() == userTeam)
            {
                score -= 1;
                continue;
            }

            hitsFoe = true;

            HealthManager health = unit.GetHealthManager();

            bool important =
                (health != null && health.IsPlayerCharacter()) ||
                unit.GetComponent<BeaconBehav>() != null;

            score += important ? 3 : 2;
        }

        return hitsFoe ? score : 0;
    }

    private static bool IsInBlast(AttackUnit unit, GridManager grid)
    {
        grid.GetFootprintCells(unit.gameObject, unit.GetLogicalGridPosition(), footprint);

        for (int i = 0; i < footprint.Count; i++)
        {
            if (blast.Contains(footprint[i]))
                return true;
        }

        return false;
    }

    // True when standing on "tile" (with "size" x "size" body) would be
    // inside the blast of any barrel that can still explode.
    public static bool IsTileInAnyBlast(GridManager grid, Vector2Int tile, int size)
    {
        if (grid == null)
            return false;

        IReadOnlyList<ExplosiveBarrel> barrels = ExplosiveBarrel.Armed;

        if (barrels.Count == 0)
            return false;

        grid.GetFootprintCells(Mathf.Max(1, size), tile, footprint);

        for (int b = 0; b < barrels.Count; b++)
        {
            ExplosiveBarrel barrel = barrels[b];

            if (barrel == null || barrel.HasExploded())
                continue;

            barrel.GetBlastTiles(grid, blast);

            for (int i = 0; i < footprint.Count; i++)
            {
                if (blast.Contains(footprint[i]))
                    return true;
            }
        }

        return false;
    }

    // The ready (or nearly ready) ability of "user" that shoots barrels.
    public static AbilitySO GetBarrelAbility(AttackUnit user, bool mustBeReadyNow)
    {
        if (user == null)
            return null;

        List<AbilitySO> abilities = user.GetAbilities();

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null || !ability.AIShootsExplosiveBarrels)
                continue;

            if (mustBeReadyNow
                ? user.IsAbilityReady(ability)
                : user.GetAbilityCooldown(ability) <= 1)
            {
                return ability;
            }
        }

        return null;
    }

    // Barrels worth shooting right now for "user".
    public static void GetWorthyBarrels(AttackUnit user, GridManager grid, List<ExplosiveBarrel> result)
    {
        result.Clear();

        IReadOnlyList<ExplosiveBarrel> barrels = ExplosiveBarrel.Armed;

        for (int i = 0; i < barrels.Count; i++)
        {
            if (ScoreBarrel(user, barrels[i], grid) > 0)
                result.Add(barrels[i]);
        }
    }

    // True when "user" standing on "origin" could hit one of "barrels"
    // with "ability", and that spot is out of every blast.
    public static bool IsFiringSpot(
        AbilitySO ability,
        AttackUnit user,
        GridManager grid,
        Vector2Int origin,
        List<ExplosiveBarrel> barrels)
    {
        if (ability == null || user == null || grid == null || barrels.Count == 0)
            return false;

        List<Vector2Int> range = ability.GetRangeTilesFrom(grid, user.gameObject, origin);

        for (int i = 0; i < barrels.Count; i++)
        {
            if (barrels[i] != null && range.Contains(barrels[i].GetTile(grid)))
                return true;
        }

        return false;
    }
}