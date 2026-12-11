
using System;
using System.Collections.Generic;
using UnityEngine;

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
        public bool skipNextCountdown;
    }

    public static event Action<AttackUnit> OnEffectsChanged;

    private static RoundManager roundManager;

    // Assign the Stun asset here through SetStunEffect.
    private static StunEffect stunEffect;

    private readonly List<ActiveEffect> active =
        new List<ActiveEffect>();

    private AttackUnit owner;


    // ============================================================
    // STUN ASSET
    // ============================================================

    public static void SetStunEffect(StunEffect effect)
    {
        stunEffect = effect;
    }


    // ============================================================
    // LOOKUP
    // ============================================================

    private static AttackUnit ResolveUnit(GameObject target)
    {
        if (target == null)
            return null;

        AttackUnit unit =
            target.GetComponent<AttackUnit>();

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
        {
            manager =
                unit.gameObject.AddComponent<StatusEffectManager>();
        }

        manager.owner = unit;
        unit.StatusEffects = manager;

        return manager;
    }


    private void Awake()
    {
        if (owner == null)
            owner = GetComponent<AttackUnit>();

        if (owner != null && owner.StatusEffects == null)
            owner.StatusEffects = this;
    }


    private ActiveEffect FindActive(StatusEffectSO effect)
    {
        if (effect == null)
            return null;

        for (int i = 0; i < active.Count; i++)
        {
            if (active[i].effect == effect)
                return active[i];
        }

        return null;
    }


    // ============================================================
    // APPLY
    // ============================================================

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

        StatusEffectManager manager =
            GetOrAdd(unit);

        if (manager == null)
            return false;

        manager.ApplyInternal(
            effect,
            duration,
            source
        );

        return true;
    }


    private void ApplyInternal(
        StatusEffectSO effect,
        int duration,
        GameObject source)
    {
        int turns =
            duration > 0
                ? duration
                : effect.GetDefaultDuration();

        if (roundManager == null)
        {
            roundManager =
                FindFirstObjectByType<RoundManager>();
        }

        bool duringEnemyTurn =
            roundManager != null &&
            roundManager.IsEnemyTurn();

        ActiveEffect existing =
            FindActive(effect);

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

            existing.skipNextCountdown =
                duringEnemyTurn;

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


    // ============================================================
    // REMOVE
    // ============================================================

    public static bool Remove(
        GameObject target,
        StatusEffectSO effect)
    {
        StatusEffectManager manager =
            Find(ResolveUnit(target));

        return manager != null &&
               manager.RemoveInternal(effect);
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

            NotifyConditionRemoval();

            return true;
        }

        return false;
    }


    public static void RemoveAll(GameObject target)
    {
        StatusEffectManager manager =
            Find(ResolveUnit(target));

        if (manager == null)
            return;

        bool removedStun = false;

        for (int i = manager.active.Count - 1; i >= 0; i--)
        {
            StatusEffectSO effect =
                manager.active[i].effect;

            if (effect == stunEffect)
                removedStun = true;

            manager.active.RemoveAt(i);

            if (effect != null)
                effect.OnRemoved(manager.owner);
        }

        OnEffectsChanged?.Invoke(manager.owner);

        if (removedStun)
            manager.NotifyConditionRemoval();
    }


    // ============================================================
    // CONDITION REMOVAL
    // ============================================================

    private void NotifyConditionRemoval()
    {
        if (owner == null)
            return;

        ConditionManager condition =
            owner.GetComponent<ConditionManager>();

        if (condition != null)
            condition.TriggerRemovalShake();
    }


    // ============================================================
    // QUERIES
    // ============================================================

    public static bool Has(
        GameObject target,
        StatusEffectSO effect)
    {
        return GetStacks(target, effect) > 0;
    }


    public static int GetStacks(
        GameObject target,
        StatusEffectSO effect)
    {
        StatusEffectManager manager =
            Find(ResolveUnit(target));

        if (manager == null)
            return 0;

        ActiveEffect found =
            manager.FindActive(effect);

        return found != null ? found.stacks : 0;
    }


    public static int GetRemainingDuration(
        GameObject target,
        StatusEffectSO effect)
    {
        StatusEffectManager manager =
            Find(ResolveUnit(target));

        if (manager == null)
            return 0;

        ActiveEffect entry =
            manager.FindActive(effect);

        return entry != null
            ? entry.remainingTurns
            : 0;
    }


    // ============================================================
    // STUN COMPATIBILITY
    // ============================================================

    public static bool ApplyStun(
        GameObject target,
        int duration)
    {
        if (stunEffect == null)
        {
            Debug.LogError(
                "[StatusEffectManager] StunEffect has not been assigned."
            );

            return false;
        }

        return Apply(target, stunEffect, duration);
    }


    public static bool ApplyStun(
        AttackUnit target,
        int duration)
    {
        return target != null &&
               ApplyStun(target.gameObject, duration);
    }


    public static bool IsStunned(GameObject target)
    {
        return stunEffect != null &&
               Has(target, stunEffect);
    }


    public static bool IsStunned(AttackUnit target)
    {
        return target != null &&
               IsStunned(target.gameObject);
    }


    public static int GetStunRemaining(GameObject target)
    {
        return stunEffect != null
            ? GetRemainingDuration(target, stunEffect)
            : 0;
    }


    public static int GetStunRemaining(AttackUnit target)
    {
        return target != null
            ? GetStunRemaining(target.gameObject)
            : 0;
    }


    public static void ClearStun(GameObject target)
    {
        if (stunEffect != null)
            Remove(target, stunEffect);
    }


    public static void ClearStun(AttackUnit target)
    {
        if (target != null)
            ClearStun(target.gameObject);
    }


    public static bool ConsumeStunTurn(GameObject target)
    {
        // Compatibility only.
        // Duration is now automatically consumed by OnRoundEnd.
        Debug.LogWarning(
            "[StatusEffectManager] ConsumeStunTurn is deprecated. " +
            "Stun duration is handled automatically."
        );

        return IsStunned(target);
    }


    public static bool ConsumeStunTurn(AttackUnit target)
    {
        return target != null &&
               ConsumeStunTurn(target.gameObject);
    }


    // ============================================================
    // ACTING / MOVEMENT / VISIBILITY
    // ============================================================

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


    // ============================================================
    // STAT BONUSES
    // ============================================================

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


    // ============================================================
    // ACTIVE EFFECTS
    // ============================================================

    public IReadOnlyList<ActiveEffect> GetActiveEffects()
    {
        return active;
    }


    public static void AppendConditionLabels(
        GameObject target,
        List<string> labels)
    {
        StatusEffectManager manager =
            Find(ResolveUnit(target));

        if (manager == null || labels == null)
            return;

        for (int i = 0; i < manager.active.Count; i++)
        {
            ActiveEffect entry = manager.active[i];

            string stacks =
                entry.stacks > 1
                    ? $" x{entry.stacks}"
                    : "";

            labels.Add(
                $"{entry.effect.GetEffectName()}{stacks} " +
                $"({entry.remainingTurns})"
            );
        }
    }


    // ============================================================
    // ROUND START
    // ============================================================

    public void OnRoundStart()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (i >= active.Count)
                continue;

            ActiveEffect entry = active[i];

            if (entry.effect == null)
                continue;

            entry.effect.OnRoundStart(
                owner,
                entry.stacks,
                entry.source
            );
        }
    }


    // ============================================================
    // ROUND END
    // ============================================================

    public void OnRoundEnd()
    {
        bool changed = false;
        bool removedStun = false;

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

            if (entry.effect == stunEffect)
                removedStun = true;

            active.RemoveAt(i);

            if (entry.effect != null)
                entry.effect.OnRemoved(owner);
        }

        if (changed)
            OnEffectsChanged?.Invoke(owner);

        if (removedStun)
            NotifyConditionRemoval();
    }


    // ============================================================
    // INCOMING DAMAGE
    // ============================================================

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
