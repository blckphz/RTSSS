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

    // Finds the passives of whoever dealt some damage. The source can
    // be the unit itself or one of its child objects.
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
        AbilitySO.DamageType damageType)
    {
        foreach (PassiveSO passive in passives)
        {
            if (passive == null)
                continue;

            damage = passive.ModifyIncomingDamage(
                damage,
                damageType
            );
        }

        return Mathf.Max(0, damage);
    }

    public int ModifyOutgoingDamage(
        HealthManager target,
        int damage,
        AbilitySO.DamageType damageType)
    {
        AttackUnit unit = GetOwner();

        // Indexed loops below: a hook may add or remove a passive.
        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] == null)
                continue;

            damage = passives[i].ModifyOutgoingDamage(
                unit,
                target,
                damage,
                damageType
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

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnRoundStart(unit);
        }
    }

    public void OnRoundEnd()
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnRoundEnd(unit);
        }
    }

    public void NotifyDamageTaken(int damage, GameObject source)
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnDamageTaken(unit, damage, source);
        }
    }

    public void NotifyDamageDealt(HealthManager target, int damage)
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnDamageDealt(unit, target, damage);
        }
    }

    public void NotifyKill(HealthManager victim)
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnKill(unit, victim);
        }
    }

    public void NotifyDeath(GameObject killer)
    {
        AttackUnit unit = GetOwner();

        for (int i = 0; i < passives.Count; i++)
        {
            if (passives[i] != null)
                passives[i].OnDeath(unit, killer);
        }
    }
}
