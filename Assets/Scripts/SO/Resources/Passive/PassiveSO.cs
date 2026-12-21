using UnityEngine;

// A passive is an asset shared by every unit that has it.
// Do not store per-unit runtime state in these fields.
public abstract class PassiveSO : ScriptableObject
{
    public enum AttackTypeFilter
    {
        Any,
        Melee,
        Ranged
    }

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

    public virtual int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType attackType)
    {
        return damage;
    }

    public virtual int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        if (attackType.HasValue)
        {
            return ModifyIncomingDamage(
                damage,
                damageType,
                attackType.Value
            );
        }

        return damage;
    }

    // Same as above, but also tells the passive which unit it is on.
    // Override this one when the passive depends on the unit (for
    // example where it stands). By default it ignores the owner.
    public virtual int ModifyIncomingDamage(
        AttackUnit owner,
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        return ModifyIncomingDamage(
            damage,
            damageType,
            attackType
        );
    }

    public virtual int ModifyOutgoingDamage(
        AttackUnit owner,
        HealthManager target,
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType attackType)
    {
        return damage;
    }

    public virtual int ModifyOutgoingDamage(
        AttackUnit owner,
        HealthManager target,
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        if (attackType.HasValue)
        {
            return ModifyOutgoingDamage(
                owner,
                target,
                damage,
                damageType,
                attackType.Value
            );
        }

        return damage;
    }

    public virtual void OnRoundStart(AttackUnit owner) { }

    public virtual void OnRoundEnd(AttackUnit owner) { }

    public virtual void OnDamageTaken(
        AttackUnit owner,
        int damage,
        GameObject source)
    { }

    public virtual void OnDamageDealt(
        AttackUnit owner,
        HealthManager target,
        int damage)
    { }

    public virtual void OnKill(
        AttackUnit owner,
        HealthManager victim)
    { }

    public virtual void OnDeath(
        AttackUnit owner,
        GameObject killer)
    { }
}
