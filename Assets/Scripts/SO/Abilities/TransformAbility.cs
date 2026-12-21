using System.Collections.Generic;
using UnityEngine;

// Turns the unit into another unit type by giving it the Transformed
// status effect (TransformEffect). The form, its look and the health
// rules live on that status effect; this ability decides how long.
//
// Target: the unit's own tile. Used again while transformed (for example
// when the form's CharacterSO has this ability too), it turns back early.
[CreateAssetMenu(
    fileName = "TransformAbility",
    menuName = "Combat/Abilities/Transform"
)]
public class TransformAbility : AbilitySO
{
    [Header("Transform")]

    [Tooltip("The Transformed status effect to give. It holds the unit type to turn into.")]
    [SerializeField]
    private TransformEffect transformEffect;

    [Tooltip("Rounds the form lasts (enemy turns). 0 = the status effect's default duration.")]
    [SerializeField, Min(0)]
    private int durationRounds = 0;

    public TransformEffect GetTransformEffect() => transformEffect;

    public int GetDurationRounds() =>
        durationRounds > 0
            ? durationRounds
            : transformEffect != null ? transformEffect.GetDefaultDuration() : 1;

    // Click your own tile.
    public override ClickTileTargeting TileTargeting =>
        ClickTileTargeting.AlwaysTile;

    public override List<Vector2Int> GetRangeTiles(
        GridManager gridManager,
        GameObject user)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (gridManager == null || user == null)
            return tiles;

        Vector2Int origin = GetUserGridPosition(gridManager, user);

        if (gridManager.IsInsideGrid(origin))
            tiles.Add(origin);

        return tiles;
    }

    public override bool CanHitTile(
        GridManager gridManager,
        GameObject user,
        Vector2Int targetPosition)
    {
        if (gridManager == null || user == null)
            return false;

        if (!CanUseDuringCurrentTime())
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        if (targetPosition != GetUserGridPosition(gridManager, user))
            return false;

        UnitTransformState state = user.GetComponent<UnitTransformState>();

        // Turning back is always allowed; turning needs a form.
        if (state != null && state.IsTransformed())
            return true;

        return transformEffect != null &&
               transformEffect.GetTransformInto() != null;
    }

    public override bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        if (!CanHitTile(gridManager, user, targetTile))
            return false;

        UnitTransformState state = user.GetComponent<UnitTransformState>();

        if (state != null && state.IsTransformed())
        {
            state.Revert();
            return true;
        }

        return StatusEffectManager.Apply(
            user,
            transformEffect,
            GetDurationRounds(),
            user);
    }

    // Used on a tile, never on another unit.
    public override bool Use(GameObject user, GameObject target)
    {
        return false;
    }

    public override void AddBehaviours(
        List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        CharacterSO form = transformEffect != null
            ? transformEffect.GetTransformInto()
            : null;

        if (form == null)
            return;

        int rounds = GetDurationRounds();

        AbilityBehaviour behaviour = AbilityBehaviour.Transform()
            .AddStat("Becomes", form.characterName)
            .AddStat("Max Health", form.maxHealth)
            .AddStat("Duration", rounds == 1 ? "1 round" : $"{rounds} rounds");

        if (user != null &&
            StatusEffectManager.Has(user.gameObject, transformEffect))
        {
            behaviour.AddStat("Rounds Left",
                StatusEffectManager.GetRemainingDuration(
                    user.gameObject,
                    transformEffect));
        }

        behaviours.Add(behaviour);
    }
}
