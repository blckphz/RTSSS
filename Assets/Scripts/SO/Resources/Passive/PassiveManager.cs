
using System.Collections.Generic;
using UnityEngine;

public class PassiveManager : MonoBehaviour,
    IRoundStartListener,
    IRoundEndListener
{
    [Header("Equipped Passives")]
    [SerializeField]
    private List<PassiveSO> passives = new();

    private AttackUnit owner;

    public void InitializePassives(List<PassiveSO> characterPassives)
    {
        passives.Clear();

        if (characterPassives == null)
            return;

        foreach (PassiveSO passive in characterPassives)
        {
            AddPassive(passive);
        }
    }

    public void AddPassive(PassiveSO passive)
    {
        if (passive == null || passives.Contains(passive))
            return;

        passives.Add(passive);
    }

    public void RemovePassive(PassiveSO passive)
    {
        if (passive == null)
            return;

        passives.Remove(passive);
    }

    public List<PassiveSO> GetPassives()
    {
        return passives;
    }

    private AttackUnit GetOwner()
    {
        if (owner == null)
            owner = GetComponent<AttackUnit>();

        if (owner == null)
            owner = GetComponentInParent<AttackUnit>();

        if (owner == null)
            owner = GetComponentInChildren<AttackUnit>();

        return owner;
    }

    public static PassiveManager FindOn(GameObject unit)
    {
        if (unit == null)
            return null;

        PassiveManager manager = unit.GetComponent<PassiveManager>();

        if (manager == null)
            manager = unit.GetComponentInParent<PassiveManager>();

        if (manager == null)
            manager = unit.GetComponentInChildren<PassiveManager>();

        return manager;
    }

    // ============================================================
    // DAMAGE
    // ============================================================

    public int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        for (int i = 0; i < passives.Count && damage > 0; i++)
        {
            PassiveSO passive = passives[i];

            if (passive == null)
                continue;

            damage = passive.ModifyIncomingDamage(
                damage,
                damageType,
                attackType
            );
        }

        return Mathf.Max(0, damage);
    }

    public int ModifyOutgoingDamage(
        HealthManager target,
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count && damage > 0; i++)
        {
            PassiveSO passive = passives[i];

            if (passive == null)
                continue;

            damage = passive.ModifyOutgoingDamage(
                unit,
                target,
                damage,
                damageType,
                attackType
            );
        }

        return Mathf.Max(0, damage);
    }

    // ============================================================
    // EVENTS
    // ============================================================

    public void OnRoundStart()
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnRoundStart(unit);
        }
    }

    public void OnRoundEnd()
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnRoundEnd(unit);
        }
    }

    public void NotifyDamageTaken(int damage, GameObject source)
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnDamageTaken(unit, damage, source);
        }
    }

    public void NotifyDamageDealt(HealthManager target, int damage)
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnDamageDealt(unit, target, damage);
        }
    }

    public void NotifyKill(HealthManager victim)
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnKill(unit, victim);
        }
    }

    public void NotifyDeath(GameObject killer)
    {
        AttackUnit unit = GetOwner();

        foreach (PassiveSO passive in passives)
        {
            if (passive != null)
                passive.OnDeath(unit, killer);
        }
    }
}
