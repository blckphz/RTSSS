using System.Collections;

// Hooks a component on a unit can implement to take part in the round
// without the shared systems (RoundManager, HealthManager) knowing what
// kind of unit it is.
//
// Put the component on the same GameObject as the unit's AttackUnit,
// or on one of its children.

// Called once for every living unit when the player presses Next Round,
// right after cooldowns tick.
public interface IRoundStartListener
{
    void OnRoundStart();
}

// Called once for every living unit after the enemy turn is over.
public interface IRoundEndListener
{
    void OnRoundEnd();
}

// Marks an enemy that never takes a turn of its own (the lobster egg).
public interface ISkipsEnemyTurn
{
}

// Lets an enemy replace the normal "attack, move, attack" turn while it
// wants to (the lobster boss retreating to the water).
public interface ICustomEnemyTurn
{
    // Asked every enemy turn. Return false to take a normal turn.
    bool WantsCustomTurn();

    IEnumerator RunCustomTurn();
}

// Changes damage on its way into a unit, after passives.
public interface IIncomingDamageModifier
{
    int ModifyIncomingDamage(int damage, AbilitySO.DamageType damageType);
}

// Adds to the unit's stats while some state of its own is active
// (a charged turret, a druid in bear form). Counted in
// AttackUnit.GetStat together with rings and status effects.
// Do not call GetStat from inside it.
public interface IStatBonusSource
{
    float GetStatBonus(string stat, AbilitySO ability);
}

// A unit (usually a boss) that falls back to a home spot now and then:
// the lobster to its pond. Abilities and the AI ask this instead of
// knowing the boss's own script, so a new boss only implements it.
public interface IRetreatingUnit
{
    bool IsRetreating();

    // Where it falls back to (its spawn tile, for the lobster).
    UnityEngine.Vector2Int GetHomeTile();
}

// A unit whose own turn walks somewhere else than the normal enemy AI
// (the lobster retreating to the water). The move preview asks it.
public interface ICustomMovePreview
{
    bool OverridesMovePreview();

    // Where it will stand after walking "steps" tiles. False = no move.
    bool TryGetPredictedMoveTile(int steps, out UnityEngine.Vector2Int tile);
}