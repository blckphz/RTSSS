using System.Collections.Generic;
using UnityEngine;

public class UnitData : MonoBehaviour
{
    [SerializeField] private CharacterSO character;

    // Runtime bonuses for this unit: one table instead of one field per
    // upgrade. Upgrades, artifacts and buffs all write into it, keyed
    // by a stat name (see StatKeys) and optionally by an ability.
    private readonly StatTable stats = new StatTable();

    // Cached reference
    private AttackUnit cachedAttackUnit;

    // Boss settings
    [Header("Boss Settings")]
    [SerializeField] private bool isBoss = false;

    // ============================================================
    // INITIALIZATION
    // ============================================================

    public void Initialize(CharacterSO characterData)
    {
        character = characterData;
    }

    public CharacterSO GetCharacter()
    {
        return character;
    }


    // ============================================================
    // BOSS SETTINGS
    // ============================================================

    public bool IsBoss()
    {
        return isBoss;
    }

    public void SetIsBoss(bool value)
    {
        isBoss = value;
    }


    // ============================================================
    // REFERENCES
    // ============================================================

    private AttackUnit GetAttackUnit()
    {
        if (cachedAttackUnit != null)
            return cachedAttackUnit;

        cachedAttackUnit = GetComponent<AttackUnit>();

        if (cachedAttackUnit == null)
            cachedAttackUnit = GetComponentInParent<AttackUnit>();

        if (cachedAttackUnit == null)
            cachedAttackUnit = GetComponentInChildren<AttackUnit>();

        return cachedAttackUnit;
    }


    // ============================================================
    // ABILITY DATA
    // ============================================================

    public AbilityData GetAbilityData(AbilitySO ability)
    {
        if (ability == null)
            return null;

        AttackUnit attackUnit = GetAttackUnit();

        if (attackUnit == null)
            return null;

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null)
            return null;

        for (int i = 0; i < runtimeAbilities.Count; i++)
        {
            AbilityData data = runtimeAbilities[i];

            if (data != null && data.GetAbilitySO() == ability)
                return data;
        }

        return null;
    }

    public bool HasAbilityData(AbilitySO ability)
    {
        return GetAbilityData(ability) != null;
    }

    public int GetAbilityCooldown(AbilitySO ability)
    {
        AbilityData data = GetAbilityData(ability);

        return data != null ? data.GetCooldownRemaining() : 0;
    }

    public void SetAbilityCooldown(AbilitySO ability, int cooldown)
    {
        AbilityData data = GetAbilityData(ability);

        if (data != null)
            data.SetCooldown(cooldown);
    }

    public void ReduceAbilityCooldowns()
    {
        AttackUnit attackUnit = GetAttackUnit();

        if (attackUnit == null)
            return;

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null)
            return;

        for (int i = 0; i < runtimeAbilities.Count; i++)
        {
            AbilityData data = runtimeAbilities[i];

            if (data != null)
                data.ReduceCooldown();
        }
    }

    public int GetAbilityUsesRemaining(AbilitySO ability)
    {
        AbilityData data = GetAbilityData(ability);

        if (data == null)
            return 0;

        if (ability.GetUsesPerTurn() <= 0)
            return 0;

        return data.GetUsesRemaining();
    }

    public bool CanUseAbility(AbilitySO ability)
    {
        AbilityData data = GetAbilityData(ability);

        return data != null && data.CanUse();
    }

    public bool ConsumeAbilityUse(AbilitySO ability)
    {
        AbilityData data = GetAbilityData(ability);

        return data != null && data.ConsumeUse();
    }

    public void ResetAbilityUses()
    {
        AttackUnit attackUnit = GetAttackUnit();

        if (attackUnit == null)
            return;

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null)
            return;

        for (int i = 0; i < runtimeAbilities.Count; i++)
        {
            AbilityData data = runtimeAbilities[i];

            if (data != null)
                data.ResetUses();
        }
    }


    // ============================================================
    // STATS
    // ============================================================
    //
    // This is the one place bonuses live. A new class does not add
    // fields here: its upgrades write a stat name, and its abilities
    // read the same name.

    // Adds to a bonus stored on this unit. Leave ability null for a
    // bonus that applies to the whole unit.
    public void AddStat(string stat, float amount, AbilitySO ability = null)
    {
        stats.Add(stat, amount, ability);
    }

    // Replaces a bonus stored on this unit.
    public void SetStat(string stat, float value, AbilitySO ability = null)
    {
        stats.Set(stat, value, ability);
    }

    // The total bonus for a stat, from every source:
    // what is stored on this unit, purchased rings (Stat Bonuses) that
    // apply to this character, and active status effects.
    public float GetStat(string stat, AbilitySO ability = null)
    {
        float total = stats.Get(stat, ability);

        if (UpdateManager.Instance != null)
        {
            // Rings are matched by character. Fall back to the
            // AttackUnit's character if this component has none yet.
            CharacterSO ringCharacter = character;

            if (ringCharacter == null)
            {
                AttackUnit unit = GetAttackUnit();

                if (unit != null)
                    ringCharacter = unit.GetCharacterData();
            }

            total += UpdateManager.Instance.GetStatUpgradeBonus(
                ringCharacter,
                stat,
                ability
            );
        }

        AttackUnit owner = GetAttackUnit();

        total += StatusEffectManager.GetStatBonus(
            owner,
            stat,
            ability
        );

        // The unit's own state (a charged turret, ...).
        if (owner != null)
            total += owner.GetStatSourceBonus(stat, ability);

        return total;
    }

    // True when a stat used as an on/off switch is on.
    public bool HasStat(string stat, AbilitySO ability = null)
    {
        return GetStat(stat, ability) > 0f;
    }


    // ============================================================
    // RUSTYMANCER SHORTCUTS
    // ============================================================
    //
    // Kept so Rusty's abilities and upgrades read the same as before.
    // Each one is a thin wrapper around the stat table.

    public void AddBonusJumps(AbilitySO ability, int amount)
    {
        if (ability == null || amount <= 0)
            return;

        stats.Add(StatKeys.Jumps, amount, ability);
    }

    public int GetBonusJumps(AbilitySO ability)
    {
        if (ability == null)
            return 0;

        return Mathf.RoundToInt(GetStat(StatKeys.Jumps, ability));
    }

    public void AddBonusBounceRange(AbilitySO ability, float amount)
    {
        if (ability == null || amount <= 0f)
            return;

        stats.Add(StatKeys.BounceRange, amount, ability);
    }

    public float GetBonusBounceRange(AbilitySO ability)
    {
        if (ability == null)
            return 0f;

        return GetStat(StatKeys.BounceRange, ability);
    }

    // Chain lightning stun chance, in percent.
    public void AddBonusStunChance(AbilitySO ability, float amount)
    {
        if (ability == null || amount <= 0f)
            return;

        stats.Add(StatKeys.StunChancePercent, amount, ability);
    }

    public float GetBonusStunChance(AbilitySO ability)
    {
        if (ability == null)
            return 0f;

        return GetStat(StatKeys.StunChancePercent, ability);
    }

    // Bomb explosion stun chance from rings, 0-1.
    public void AddBonusBombStunChance(float amount)
    {
        if (amount <= 0f)
            return;

        stats.Add(StatKeys.BombStunBonusChance, amount);
    }

    public float GetBonusBombStunChance()
    {
        return GetStat(StatKeys.BombStunBonusChance);
    }

    public void SetMeleeTurretHealPercentage(float percentage)
    {
        stats.Set(
            StatKeys.MeleeTurretHealPercent,
            Mathf.Max(0f, percentage)
        );
    }

    public float GetMeleeTurretHealPercentage()
    {
        return Mathf.Max(0f, GetStat(StatKeys.MeleeTurretHealPercent));
    }

    public int GetMeleeTurretHealAmount(int turretMaxHealth)
    {
        float bonus =
            Mathf.Max(0, turretMaxHealth) *
            GetMeleeTurretHealPercentage() / 100f;

        return Mathf.RoundToInt(bonus);
    }

    public void SetMeleeTurretDamageHealPercentage(float percentage)
    {
        stats.Set(
            StatKeys.MeleeTurretDamageHealPercent,
            Mathf.Max(0f, percentage)
        );
    }

    public float GetMeleeTurretDamageHealPercentage()
    {
        return Mathf.Max(
            0f,
            GetStat(StatKeys.MeleeTurretDamageHealPercent)
        );
    }

    public int GetMeleeTurretDamageHealAmount(int meleeDamage)
    {
        float bonus =
            Mathf.Max(0, meleeDamage) *
            GetMeleeTurretDamageHealPercentage() / 100f;

        return Mathf.RoundToInt(bonus);
    }

    public bool HasMeleeTurretHealUpgrade()
    {
        return GetMeleeTurretHealPercentage() > 0f ||
               GetMeleeTurretDamageHealPercentage() > 0f;
    }

    public void UnlockExplosionKnockback()
    {
        stats.Set(StatKeys.ExplosionKnockback, 1f);
    }

    public bool HasExplosionKnockbackUpgrade()
    {
        return HasStat(StatKeys.ExplosionKnockback);
    }

    public void UnlockBombStunUpgrade(
        float chance,
        int duration)
    {
        stats.Set(StatKeys.BombStunUnlocked, 1f);
        stats.Set(StatKeys.BombStunBaseChance, Mathf.Clamp01(chance));
        stats.Set(StatKeys.BombStunDuration, Mathf.Max(1, duration));
    }

    public bool HasBombStunUpgrade()
    {
        return HasStat(StatKeys.BombStunUnlocked);
    }

    public float GetBombStunChance()
    {
        return GetStat(StatKeys.BombStunBaseChance);
    }

    public int GetBombStunDuration()
    {
        return Mathf.RoundToInt(GetStat(StatKeys.BombStunDuration));
    }


    // ============================================================
    // RESET RUNTIME UPGRADES
    // ============================================================

    public void ResetRuntimeUpgrades()
    {
        stats.Clear();
    }


    // ============================================================
    // RESET EVERYTHING
    // ============================================================

    public void ResetRuntimeData()
    {
        ResetRuntimeUpgrades();
    }
}
