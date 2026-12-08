using System;
using System.Collections.Generic;
using UnityEngine;

// Holds the status effects on one unit and runs them.
//
// It is added to a unit the first time an effect is applied, so prefabs
// do not need it. Use the static methods:
//
//     StatusEffectManager.Apply(target, effect, duration, user);
//     StatusEffectManager.Has(target, effect);
//     StatusEffectManager.Remove(target, effect);
[DisallowMultipleComponent]
public class StatusEffectManager : MonoBehaviour,
    IRoundStartListener,
    IRoundEndListener,
    IIncomingDamageModifier
{
    public class ActiveEffect
    {
        public StatusEffectSO effect;
        public int remainingTurns;
        public int stacks;
        public GameObject source;

        // Set when the effect is applied during the enemy turn, so
        // that turn does not already use up one turn of duration.
        public bool skipNextCountdown;
    }

    // Raised when a unit gains, refreshes or loses an effect.
    public static event Action<AttackUnit> OnEffectsChanged;

    private static RoundManager roundManager;

    private readonly List<ActiveEffect> active = new List<ActiveEffect>();

    private AttackUnit owner;

    // ============================================================
    // LOOKUP
    // ============================================================

    private static AttackUnit ResolveUnit(GameObject target)
    {
        if (target == null)
            return null;

        AttackUnit unit = target.GetComponent<AttackUnit>();

        if (unit == null)
            unit = target.GetComponentInParent<AttackUnit>();

        if (unit == null)
            unit = target.GetComponentInChildren<AttackUnit>();

        return unit;
    }

    private static StatusEffectManager Find(AttackUnit unit)
    {
        return unit != null ? unit.StatusEffects : null;
    }

    private static StatusEffectManager GetOrAdd(AttackUnit unit)
    {
        if (unit == null)
            return null;

        if (unit.StatusEffects != null)
            return unit.StatusEffects;

        StatusEffectManager manager =
            unit.GetComponent<StatusEffectManager>();

        if (manager == null)
            manager = unit.gameObject.AddComponent<StatusEffectManager>();

        manager.owner = unit;
        unit.StatusEffects = manager;

        return manager;
    }

    private void Awake()
    {
        // Covers a manager placed on a prefab by hand.
        if (owner == null)
            owner = GetComponent<AttackUnit>();

        if (owner != null && owner.StatusEffects == null)
            owner.StatusEffects = this;
    }

    private ActiveEffect FindActive(StatusEffectSO effect)
    {
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i].effect == effect)
                return active[i];
        }

        return null;
    }

    // ============================================================
    // APPLY / REMOVE
    // ============================================================

    // duration 0 or less uses the effect's own default duration.
    public static bool Apply(
        GameObject target,
        StatusEffectSO effect,
        int duration = 0,
        GameObject source = null)
    {
        if (effect == null)
            return false;

        AttackUnit unit = ResolveUnit(target);

        if (unit == null || unit.IsDead())
            return false;

        StatusEffectManager manager = GetOrAdd(unit);

        if (manager == null)
            return false;

        manager.ApplyInternal(effect, duration, source);

        return true;
    }

    private void ApplyInternal(
        StatusEffectSO effect,
        int duration,
        GameObject source)
    {
        int turns = duration > 0 ? duration : effect.GetDefaultDuration();

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        bool duringEnemyTurn =
            roundManager != null && roundManager.IsEnemyTurn();

        ActiveEffect existing = FindActive(effect);

        if (existing != null)
        {
            if (effect.GetStackingMode() ==
                    StatusEffectSO.StackingMode.AddStacks)
            {
                existing.stacks = Mathf.Min(
                    existing.stacks + 1,
                    effect.GetMaxStacks()
                );
            }

            existing.remainingTurns =
                Mathf.Max(existing.remainingTurns, turns);

            existing.skipNextCountdown = duringEnemyTurn;

            if (source != null)
                existing.source = source;
        }
        else
        {
            active.Add(new ActiveEffect
            {
                effect = effect,
                remainingTurns = turns,
                stacks = 1,
                source = source,
                skipNextCountdown = duringEnemyTurn
            });

            effect.OnApplied(owner, source);
        }

        OnEffectsChanged?.Invoke(owner);
    }

    public static bool Remove(GameObject target, StatusEffectSO effect)
    {
        StatusEffectManager manager = Find(ResolveUnit(target));

        return manager != null && manager.RemoveInternal(effect);
    }

    private bool RemoveInternal(StatusEffectSO effect)
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].effect != effect)
                continue;

            active.RemoveAt(i);
            effect.OnRemoved(owner);

            OnEffectsChanged?.Invoke(owner);
            return true;
        }

        return false;
    }

    public static void RemoveAll(GameObject target)
    {
        StatusEffectManager manager = Find(ResolveUnit(target));

        if (manager == null)
            return;

        for (int i = manager.active.Count - 1; i >= 0; i--)
        {
            StatusEffectSO effect = manager.active[i].effect;

            manager.active.RemoveAt(i);

            if (effect != null)
                effect.OnRemoved(manager.owner);
        }

        OnEffectsChanged?.Invoke(manager.owner);
    }

    // ============================================================
    // QUERIES
    // ============================================================

    public static bool Has(GameObject target, StatusEffectSO effect)
    {
        return GetStacks(target, effect) > 0;
    }

    public static int GetStacks(GameObject target, StatusEffectSO effect)
    {
        StatusEffectManager manager = Find(ResolveUnit(target));

        if (manager == null)
            return 0;

        ActiveEffect found = manager.FindActive(effect);

        return found != null ? found.stacks : 0;
    }

    public static bool PreventsActing(AttackUnit unit)
    {
        StatusEffectManager manager = Find(unit);

        if (manager == null)
            return false;

        for (int i = 0; i < manager.active.Count; i++)
        {
            if (manager.active[i].effect.PreventsActing())
                return true;
        }

        return false;
    }

    public static bool PreventsMoving(AttackUnit unit)
    {
        StatusEffectManager manager = Find(unit);

        if (manager == null)
            return false;

        for (int i = 0; i < manager.active.Count; i++)
        {
            if (manager.active[i].effect.PreventsMoving())
                return true;
        }

        return false;
    }

    public static bool HidesUnit(AttackUnit unit)
    {
        StatusEffectManager manager = Find(unit);

        if (manager == null)
            return false;

        for (int i = 0; i < manager.active.Count; i++)
        {
            if (manager.active[i].effect.HidesUnit())
                return true;
        }

        return false;
    }

    public static float GetStatBonus(
        AttackUnit unit,
        string stat,
        AbilitySO ability)
    {
        StatusEffectManager manager = Find(unit);

        if (manager == null)
            return 0f;

        float total = 0f;

        for (int i = 0; i < manager.active.Count; i++)
        {
            ActiveEffect entry = manager.active[i];

            total += entry.effect.GetStatBonus(
                stat,
                ability,
                entry.stacks
            );
        }

        return total;
    }

    public IReadOnlyList<ActiveEffect> GetActiveEffects()
    {
        return active;
    }

    // Adds one line per effect, in the format the unit info panel
    // already uses for conditions: "Name (turns)".
    public static void AppendConditionLabels(
        GameObject target,
        List<string> labels)
    {
        StatusEffectManager manager = Find(ResolveUnit(target));

        if (manager == null || labels == null)
            return;

        for (int i = 0; i < manager.active.Count; i++)
        {
            ActiveEffect entry = manager.active[i];

            string stacks = entry.stacks > 1 ? $" x{entry.stacks}" : "";

            labels.Add(
                $"{entry.effect.GetEffectName()}{stacks} " +
                $"({entry.remainingTurns})"
            );
        }
    }

    // ============================================================
    // ROUND HOOKS
    // ============================================================

    public void OnRoundStart()
    {
        // Backwards: an effect can kill the unit or remove itself.
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (i >= active.Count)
                continue;

            ActiveEffect entry = active[i];

            entry.effect.OnRoundStart(owner, entry.stacks, entry.source);
        }
    }

    public void OnRoundEnd()
    {
        bool changed = false;

        for (int i = active.Count - 1; i >= 0; i--)
        {
            ActiveEffect entry = active[i];

            if (entry.skipNextCountdown)
            {
                entry.skipNextCountdown = false;
                continue;
            }

            entry.remainingTurns--;
            changed = true;

            if (entry.remainingTurns > 0)
                continue;

            active.RemoveAt(i);
            entry.effect.OnRemoved(owner);
        }

        if (changed)
            OnEffectsChanged?.Invoke(owner);
    }

    public int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType)
    {
        for (int i = 0; i < active.Count; i++)
        {
            damage = active[i].effect.ModifyIncomingDamage(
                damage,
                damageType,
                active[i].stacks
            );
        }

        return Mathf.Max(0, damage);
    }
}
