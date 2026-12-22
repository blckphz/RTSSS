using System.Collections.Generic;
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

    public override bool Use(GameObject user, GameObject target)
    {
        if (user == null || target == null)
            return false;

        AttackUnit userUnit = FindComponent<AttackUnit>(user);
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (userUnit == null || targetUnit == null)
            return false;

        if (userUnit != targetUnit)
        {
            return false;
        }

        if (userUnit.IsDead() || drinkEffect == null)
            return false;

        StatusEffectManager.Apply(
            userUnit.gameObject,
            drinkEffect,
            effectDuration,
            user
        );

        return true;
    }

    // The panel showed nothing about what the drink does: list the
    // effect's name, turns and bonuses as a behaviour.
    public override void AddBehaviours(
        List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        if (drinkEffect == null)
            return;

        string description = drinkEffect.GetDescription();

        AbilityBehaviour behaviour = new AbilityBehaviour(
            drinkEffect.GetEffectName(),
            string.IsNullOrEmpty(description) ? "Drink to gain:" : description);

        int moveBonus = Mathf.RoundToInt(
            drinkEffect.GetStatBonus(StatKeys.MoveRange, null, 1));

        if (moveBonus != 0)
            behaviour.AddStat("Steps", moveBonus > 0 ? $"+{moveBonus}" : moveBonus.ToString());

        behaviour.AddStat("Turns", effectDuration);
        behaviours.Add(behaviour);
    }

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

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        if (user == null || gridManager == null || bottlePrefab == null)
        {
            return false;
        }

        if (!CanHitTile(gridManager, user, targetTile))
        {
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

        return true;
    }
}
