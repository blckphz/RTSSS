using UnityEngine;

// A passive is an asset, shared by every unit that has it, so it must
// not keep per-unit state in its own fields. Everything it needs comes
// in through the hook arguments; per-unit numbers belong in the unit's
// stats (UnitData.AddStat) or in a status effect.
public abstract class PassiveSO : ScriptableObject
{
    [Header("Passive")]
    [SerializeField] private string passiveName;
    [SerializeField] private Sprite passiveIcon;

    [TextArea]
    [SerializeField] private string description;

    public string GetPassiveName() => passiveName;
    public Sprite GetPassiveIcon() => passiveIcon;
    public string GetDescription() => description;

    public virtual string GetTooltipDetails()
    {
        return string.Empty;
    }

    // ============================================================
    // HOOKS
    // ============================================================
    // Override only the ones a passive needs.

    // Damage about to hit the owner.
    public virtual int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType)
    {
        return damage;
    }

    // Damage the owner is about to deal. Runs before the target's
    // own resistances.
    public virtual int ModifyOutgoingDamage(
        AttackUnit owner,
        HealthManager target,
        int damage,
        AbilitySO.DamageType damageType)
    {
        return damage;
    }

    // The player pressed Next Round.
    public virtual void OnRoundStart(AttackUnit owner)
    {
    }

    // The enemy turn is over.
    public virtual void OnRoundEnd(AttackUnit owner)
    {
    }

    // The owner lost health. source is the attacking unit, or null
    // when the damage has no attacker.
    public virtual void OnDamageTaken(
        AttackUnit owner,
        int damage,
        GameObject source)
    {
    }

    // The owner damaged a unit.
    public virtual void OnDamageDealt(
        AttackUnit owner,
        HealthManager target,
        int damage)
    {
    }

    // The owner's damage killed a unit. The victim is still in the
    // scene at this point.
    public virtual void OnKill(AttackUnit owner, HealthManager victim)
    {
    }

    // The owner is about to die.
    public virtual void OnDeath(AttackUnit owner, GameObject killer)
    {
    }
}
