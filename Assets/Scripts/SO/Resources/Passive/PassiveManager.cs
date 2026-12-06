
using System.Collections.Generic;
using UnityEngine;

public class PassiveManager : MonoBehaviour
{
    [Header("Equipped Passives")]
    [SerializeField]
    private List<PassiveSO> passives = new();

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

    public List<PassiveSO> GetPassives()
    {
        return passives;
    }
}
