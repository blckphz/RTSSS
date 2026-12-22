using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class StatusStatModifier
{
    [Tooltip(
        "Optional. When filled, the bonus applies to this ability only.")]
    public AbilitySO ability;

    [Tooltip("Stat name, see StatKeys.cs. Example: damage, move_range.")]
    public string stat = StatKeys.Damage;

    [Tooltip("Bonus per stack. Negative values are penalties.")]
    public float amount = 1f;
}

// A timed effect on a unit: root, stealth, a damage buff, a weakness.
//
// This base class covers everything that is plain data, so most effects
// are just an asset with a few boxes ticked. Effects that do something
// each round derive from it (see DamageOverTimeEffect).
//
// Apply one from an ability with:
//     StatusEffectManager.Apply(target, effect, duration, user);
//
// Like passives, this is a shared asset: it must not store per-unit
// state in its own fields.
[CreateAssetMenu(
    fileName = "NewStatusEffect",
    menuName = "Status Effects/Status Effect"
)]
public class StatusEffectSO : ScriptableObject
{
    public enum StackingMode
    {
        // Applying it again only resets the duration.
        RefreshDuration,

        // Applying it again adds a stack (up to Max Stacks) and
        // resets the duration.
        AddStacks
    }

    [Header("Status Effect")]
    [SerializeField] private string effectName;
    [SerializeField] private Sprite icon;

    [TextArea]
    [SerializeField] private string description;

    [Header("Duration")]
    [Tooltip(
        "How many enemy turns the effect lasts. It counts down after " +
        "each enemy turn; an effect applied during the enemy turn " +
        "does not count that turn.")]
    [SerializeField, Min(1)] private int defaultDuration = 1;

    [SerializeField]
    private StackingMode stackingMode = StackingMode.RefreshDuration;

    [SerializeField, Min(1)] private int maxStacks = 1;

    [Header("Restrictions")]
    [Tooltip("The unit cannot use abilities.")]
    [SerializeField] private bool preventsActing;

    [Tooltip("The unit cannot move.")]
    [SerializeField] private bool preventsMoving;

    [Tooltip("Units on other teams cannot target the unit.")]
    [SerializeField] private bool hidesUnit;

    [Tooltip(
        "Share of its steps the unit keeps. 0.5 = half the steps " +
        "(Crippled), rounded down but never below 1. 1 = no change.")]
    [SerializeField, Range(0f, 1f)] private float moveRangeMultiplier = 1f;

    [Header("Incoming Damage")]
    [Tooltip(
        "Change to damage the unit takes, in percent per stack. " +
        "50 = takes 50% more, -30 = takes 30% less.")]
    [SerializeField, Range(-100f, 500f)]
    private float incomingDamagePercent = 0f;

    [Header("Stat Bonuses")]
    [SerializeField]
    private List<StatusStatModifier> statModifiers =
        new List<StatusStatModifier>();

    public string GetEffectName() =>
        string.IsNullOrEmpty(effectName) ? name : effectName;

    public Sprite GetIcon() => icon;
    public string GetDescription() => description;
    public int GetDefaultDuration() => Mathf.Max(1, defaultDuration);
    public StackingMode GetStackingMode() => stackingMode;
    public int GetMaxStacks() => Mathf.Max(1, maxStacks);

    public bool PreventsActing() => preventsActing;
    public bool PreventsMoving() => preventsMoving;
    public bool HidesUnit() => hidesUnit;
    public float GetMoveRangeMultiplier() => Mathf.Clamp01(moveRangeMultiplier);

    public float GetStatBonus(string stat, AbilitySO ability, int stacks)
    {
        float total = 0f;

        for (int i = 0; i < statModifiers.Count; i++)
        {
            StatusStatModifier modifier = statModifiers[i];

            if (modifier == null || modifier.stat != stat)
                continue;

            if (modifier.ability != null && modifier.ability != ability)
                continue;

            total += modifier.amount * stacks;
        }

        return total;
    }

    public virtual int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        int stacks)
    {
        if (Mathf.Approximately(incomingDamagePercent, 0f))
            return damage;

        float multiplier = 1f + incomingDamagePercent * stacks / 100f;

        return Mathf.Max(0, Mathf.RoundToInt(damage * multiplier));
    }

    // The effect was put on the unit (not called when it only
    // refreshes or gains a stack).
    public virtual void OnApplied(AttackUnit owner, GameObject source)
    {
    }

    // The player pressed Next Round while the unit has the effect.
    public virtual void OnRoundStart(
        AttackUnit owner,
        int stacks,
        GameObject source)
    {
    }

    // The effect ran out or was removed.
    public virtual void OnRemoved(AttackUnit owner)
    {
    }
}
