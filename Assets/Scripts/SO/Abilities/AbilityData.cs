using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class AbilityData
{
    private AbilitySO abilitySO;

    // One cooldown per charge.
    // 0 = ready.
    private List<int> chargeCooldowns =
        new List<int>();

    public AbilityData(AbilitySO ability)
    {
        abilitySO = ability;

        InitializeCharges();
    }

    public void InitializeCharges()
    {
        chargeCooldowns.Clear();

        if (abilitySO == null)
        {
            return;
        }

        int maxUses =
            abilitySO.GetUsesPerTurn();

        // 0 or less = unlimited.
        if (maxUses <= 0)
        {
            return;
        }

        for (int i = 0; i < maxUses; i++)
        {
            chargeCooldowns.Add(0);
        }
    }

    public AbilitySO GetAbilitySO()
    {
        return abilitySO;
    }

    public int GetCooldownRemaining()
    {
        if (abilitySO == null)
        {
            return 0;
        }

        // Unlimited abilities don't have a cooldown
        // between charges.
        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return 0;
        }

        if (chargeCooldowns.Count == 0)
        {
            return 0;
        }

        int lowestCooldown =
            int.MaxValue;

        foreach (int cooldown
                 in chargeCooldowns)
        {
            if (cooldown < lowestCooldown)
            {
                lowestCooldown = cooldown;
            }
        }

        if (lowestCooldown ==
            int.MaxValue)
        {
            return 0;
        }

        return lowestCooldown;
    }

    public void SetCooldown(int value)
    {
        value = Mathf.Max(0, value);

        for (int i = 0;
             i < chargeCooldowns.Count;
             i++)
        {
            chargeCooldowns[i] = value;
        }
    }

    public void ReduceCooldown()
    {
        for (int i = 0;
             i < chargeCooldowns.Count;
             i++)
        {
            chargeCooldowns[i] =
                Mathf.Max(
                    0,
                    chargeCooldowns[i] - 1
                );
        }
    }

    public bool IsOnCooldown()
    {
        if (abilitySO == null)
        {
            return false;
        }

        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return false;
        }

        foreach (int cooldown
                 in chargeCooldowns)
        {
            if (cooldown > 0)
            {
                return true;
            }
        }

        return false;
    }

    public int GetUsesRemaining()
    {
        if (abilitySO == null)
        {
            return 0;
        }

        // 0 = unlimited.
        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return 0;
        }

        int readyCharges = 0;

        foreach (int cooldown
                 in chargeCooldowns)
        {
            if (cooldown <= 0)
            {
                readyCharges++;
            }
        }

        return readyCharges;
    }

    public void AddUse()
    {
        if (abilitySO == null)
        {
            return;
        }

        // Unlimited abilities don't need additional charges.
        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return;
        }

        // Add one immediately available use.
        chargeCooldowns.Add(0);
    }

    // Takes back one use given with AddUse (never below the ability's
    // normal uses per turn). A ready charge is removed first.
    public void RemoveExtraUse()
    {
        if (abilitySO == null)
        {
            return;
        }

        int baseUses = abilitySO.GetUsesPerTurn();

        if (baseUses <= 0 || chargeCooldowns.Count <= baseUses)
        {
            return;
        }

        int index = chargeCooldowns.FindIndex(c => c <= 0);

        if (index < 0)
        {
            index = chargeCooldowns.Count - 1;
        }

        chargeCooldowns.RemoveAt(index);
    }

    public void ResetUses()
    {
        if (abilitySO == null)
        {
            return;
        }

        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return;
        }

        for (int i = 0;
             i < chargeCooldowns.Count;
             i++)
        {
            chargeCooldowns[i] = 0;
        }
    }

    public bool CanUse()
    {
        if (abilitySO == null)
        {
            return false;
        }

        // Unlimited.
        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return true;
        }

        return GetUsesRemaining() > 0;
    }

    public bool ConsumeUse()
    {
        if (abilitySO == null)
        {
            return false;
        }

        // Unlimited ability.
        // This is a successful use.
        if (abilitySO.GetUsesPerTurn() <= 0)
        {
            return true;
        }

        // At least 1: a used charge comes back next round. With 0 the
        // charge stayed ready, so the unit could use it again and again
        // in the same turn (an enemy kept attacking until its target
        // died).
        int abilityCooldown =
            Mathf.Max(
                1,
                abilitySO.GetCooldown()
            );

        for (int i = 0;
             i < chargeCooldowns.Count;
             i++)
        {
            if (chargeCooldowns[i] <= 0)
            {
                chargeCooldowns[i] =
                    abilityCooldown;

                return true;
            }
        }

        return false;
    }

    public override string ToString()
    {
        if (abilitySO == null)
        {
            return "AbilityData: NULL";
        }

        return
            abilitySO.GetAbilityName()
            + " | Uses: "
            + GetUsesRemaining()
            + " | Cooldown: "
            + GetCooldownRemaining();
    }
}
