
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDrink",
    menuName = "Combat/Abilities/Drink"
)]
public class DrinkSO : AbilitySO
{
    [Header("Drink Effect")]
    [SerializeField] private StatusEffectSO drinkEffect;
    [SerializeField] private int effectDuration = 2;

    [Header("Bottle Placement")]
    [SerializeField] private GameObject bottlePrefab;
    [SerializeField] private Vector3 bottleOffset;

    public override bool CanTargetFriendlyUnits => true;

    // You can only drink yourself; CanHit checks that, not range tiles.
    public override bool RequiresTargetInRangeTiles => false;

    // =========================================================
    // USE ON FRIENDLY UNIT
    // =========================================================

    public override bool Use(GameObject user, GameObject target)
    {
        Debug.Log("[DrinkSO] Self-drink Use() called!");

        if (user == null || target == null)
            return false;

        AttackUnit userUnit = FindComponent<AttackUnit>(user);
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (userUnit == null || targetUnit == null)
            return false;

        if (userUnit != targetUnit)
        {
            Debug.LogWarning("[DrinkSO] You can only drink yourself!");
            return false;
        }

        if (userUnit.IsDead() || drinkEffect == null)
            return false;

        Debug.Log(
            $"[DrinkSO] Applying {drinkEffect.GetEffectName()} " +
            $"to {userUnit.name} for {effectDuration} turns."
        );

        StatusEffectManager.Apply(
            userUnit.gameObject,
            drinkEffect,
            effectDuration,
            user
        );

        Debug.Log("[DrinkSO] Self-drink successful!");

        return true;
    }

    // =========================================================
    // VALID EMPTY TILE
    // =========================================================

    public override bool CanHit(
        GridManager gridManager,
        GameObject user,
        GameObject target)
    {
        if (user == null || target == null || gridManager == null)
            return false;

        if (!CanUseDuringCurrentTime() || !CanUseAfterMovement(user))
            return false;

        AttackUnit userUnit = FindComponent<AttackUnit>(user);
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (userUnit == null || targetUnit == null)
            return false;

        // Drink can only be used on yourself.
        if (userUnit != targetUnit)
            return false;

        if (userUnit.IsDead())
            return false;

        return true;
    }

    // =========================================================
    // SPAWN BOTTLE ON TILE
    // =========================================================

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        Debug.Log($"[DrinkSO] UseAtTile() called at {targetTile}");

        if (user == null || gridManager == null || bottlePrefab == null)
        {
            Debug.LogError(
                "[DrinkSO] Missing user, GridManager, or bottle prefab!"
            );
            return false;
        }

        if (!CanHitTile(gridManager, user, targetTile))
        {
            Debug.LogWarning("[DrinkSO] Cannot place bottle on this tile.");
            return false;
        }

        Vector3 spawnPosition =
            gridManager.GridToWorldPosition(targetTile) + bottleOffset;

        GameObject bottle = Instantiate(
            bottlePrefab,
            spawnPosition,
            Quaternion.identity
        );

        // Cleared with the board when the level ends.
        EncounterLeftovers.Register(bottle);

        Debug.Log($"[DrinkSO] Bottle spawned at {spawnPosition}");

        return true;
    }
}
