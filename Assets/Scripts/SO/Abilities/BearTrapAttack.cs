using UnityEngine;

[CreateAssetMenu(
    fileName = "BearTrapAttack",
    menuName = "Combat/Abilities/Bear Trap"
)]
public class BearTrapAttack : AbilitySO
{
    [Header("Bear Trap")]

    [SerializeField]
    private GameObject bearTrapPrefab;

    [SerializeField]
    private bool destroyAfterTrigger = true;

    [Header("Trap Limit")]

    [Tooltip("How many armed traps one unit can have on the board at once. 0 = no limit.")]
    [SerializeField, Min(0)]
    private int maxActiveTraps = 3;

    [Tooltip("At the limit: on, a new trap removes that unit's oldest one. Off, no new trap can be placed until one is sprung.")]
    [SerializeField]
    private bool replaceOldestWhenFull = true;

    public int GetMaxActiveTraps() => maxActiveTraps;

    public bool IsAtTrapLimit(GameObject user)
    {
        return maxActiveTraps > 0 &&
               trapbehav.CountArmedTraps(user) >= maxActiveTraps;
    }

    public GameObject GetBearTrapPrefab()
    {
        return bearTrapPrefab;
    }

    public bool GetDestroyAfterTrigger()
    {
        return destroyAfterTrigger;
    }

    // Every click places the trap on the clicked tile.
    public override ClickTileTargeting TileTargeting =>
        ClickTileTargeting.AlwaysTile;

    // A trap can only be placed on an empty tile inside the range.

    public override bool CanHitTile(
        GridManager gridManager,
        GameObject user,
        Vector2Int targetPosition
    )
    {
        if (gridManager == null || user == null)
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        if (!gridManager.IsInsideGrid(targetPosition))
            return false;

        if (gridManager.IsCellOccupied(targetPosition))
            return false;

        // Traps are not on the grid, so two could be stacked on one tile.
        if (trapbehav.HasArmedTrapAt(targetPosition))
            return false;

        // At the limit, and not allowed to replace the oldest trap.
        if (!replaceOldestWhenFull && IsAtTrapLimit(user))
            return false;

        return base.CanHitTile(
            gridManager,
            user,
            targetPosition
        );
    }

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile
    )
    {
        if (user == null || gridManager == null)
            return false;

        if (bearTrapPrefab == null)
        {
            return false;
        }

        if (!CanHitTile(gridManager, user, targetTile))
            return false;

        // Make room: remove this unit's oldest armed trap(s).
        if (maxActiveTraps > 0)
        {
            while (trapbehav.CountArmedTraps(user) >= maxActiveTraps)
            {
                if (!trapbehav.RemoveOldestArmedTrap(user))
                    break;
            }
        }

        GameObject trapObject =
            Instantiate(
                bearTrapPrefab,
                gridManager.GridToWorldPosition(targetTile),
                Quaternion.identity
            );

        if (trapObject == null)
            return false;

        trapbehav trap =
            trapObject.GetComponent<trapbehav>();

        if (trap == null)
        {
            Destroy(trapObject);

            return false;
        }

        trap.Initialize(
            user,
            this,
            targetTile,
            GetEffectiveDamage(user),
            destroyAfterTrigger
        );

        return true;
    }

    public override void AddBehaviours(
        System.Collections.Generic.List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        if (maxActiveTraps <= 0)
            return;

        int placed = user != null
            ? trapbehav.CountArmedTraps(user.gameObject)
            : 0;

        behaviours.Add(AbilityBehaviour.Limited()
            .AddStat("Max Traps", maxActiveTraps)
            .AddStat("Placed", $"{placed}/{maxActiveTraps}")
            .AddStat("When Full", replaceOldestWhenFull
                ? "Oldest trap is removed"
                : "Can't place more"));
    }

    // A bear trap is placed on a tile, never used on a unit.

    public override bool Use(
        GameObject user,
        GameObject target
    )
    {
        return false;
    }
}
