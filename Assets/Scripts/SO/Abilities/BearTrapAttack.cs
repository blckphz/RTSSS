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

    // A bear trap is placed on a tile, never used on a unit.

    public override bool Use(
        GameObject user,
        GameObject target
    )
    {
        return false;
    }
}
