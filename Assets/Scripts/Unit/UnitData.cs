using System.Collections.Generic;
using UnityEngine;

public class UnitData : MonoBehaviour
{
    [SerializeField] private CharacterSO character;

    // Runtime upgrades
    private readonly Dictionary<AbilitySO, int> abilityBonusJumps = new();

    private readonly Dictionary<AbilitySO, float> abilityBonusBounceRange = new();

    // Chain Lightning stun chance bonuses
    private readonly Dictionary<AbilitySO, float> abilityBonusStunChance = new();

    // Bomb explosion stun chance bonus from rings
    private float bonusBombStunChance;

    // Cached reference
    private AttackUnit cachedAttackUnit;

    // Engineer turret heal upgrade
    private float meleeTurretHealPercentage;
    private float meleeTurretDamageHealPercentage;

    // Explosion knockback upgrade
    private bool explosionKnockbackUnlocked = false;

    // Boss settings
    [Header("Boss Settings")]
    [SerializeField] private bool isBoss = false;

    // Bomb stun upgrade
    private bool bombStunUpgradeUnlocked;
    private float bombStunChance;
    private int bombStunDuration;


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
    // BONUS CHAIN JUMPS
    // ============================================================

    public void AddBonusJumps(AbilitySO ability, int amount)
    {
        if (ability == null || amount <= 0)
            return;

        abilityBonusJumps.TryGetValue(ability, out int currentBonus);

        abilityBonusJumps[ability] = currentBonus + amount;
    }

    public int GetBonusJumps(AbilitySO ability)
    {
        if (ability == null)
            return 0;

        return abilityBonusJumps.TryGetValue(ability, out int bonus)
            ? bonus
            : 0;
    }


    // ============================================================
    // BONUS BOUNCE RANGE
    // ============================================================

    public void AddBonusBounceRange(AbilitySO ability, float amount)
    {
        if (ability == null || amount <= 0f)
            return;

        abilityBonusBounceRange.TryGetValue(ability, out float currentBonus);

        abilityBonusBounceRange[ability] = currentBonus + amount;
    }

    public float GetBonusBounceRange(AbilitySO ability)
    {
        if (ability == null)
            return 0f;

        return abilityBonusBounceRange.TryGetValue(ability, out float bonus)
            ? bonus
            : 0f;
    }


    // ============================================================
    // BONUS STUN CHANCE (CHAIN LIGHTNING RING UPGRADE)
    // ============================================================

    public void AddBonusStunChance(AbilitySO ability, float amount)
    {
        if (ability == null || amount <= 0f)
            return;

        abilityBonusStunChance.TryGetValue(
            ability,
            out float currentBonus
        );

        abilityBonusStunChance[ability] = currentBonus + amount;

        Debug.Log(
            $"[UnitData] {gameObject.name} gained +{amount}% stun chance. " +
            $"Total bonus: {abilityBonusStunChance[ability]}%"
        );
    }

    public float GetBonusStunChance(AbilitySO ability)
    {
        if (ability == null)
            return 0f;

        return abilityBonusStunChance.TryGetValue(
            ability,
            out float bonus
        )
            ? bonus
            : 0f;
    }


    // ============================================================
    // BONUS BOMB EXPLOSION STUN CHANCE (RING UPGRADE)
    // ============================================================

    public void AddBonusBombStunChance(float amount)
    {
        if (amount <= 0f)
            return;

        bonusBombStunChance += amount;

        Debug.Log(
            $"[BOMB STUN RING] {gameObject.name} gained " +
            $"+{amount * 100f}% bomb stun chance. " +
            $"Total ring bonus: +{bonusBombStunChance * 100f}%"
        );
    }

    public float GetBonusBombStunChance()
    {
        return bonusBombStunChance;
    }


    // ============================================================
    // ENGINEER TURRET HEAL UPGRADE
    // ============================================================

    public void SetMeleeTurretHealPercentage(float percentage)
    {
        meleeTurretHealPercentage = Mathf.Max(0f, percentage);
    }

    public float GetMeleeTurretHealPercentage()
    {
        return Mathf.Max(0f, meleeTurretHealPercentage);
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
        meleeTurretDamageHealPercentage = Mathf.Max(0f, percentage);
    }

    public float GetMeleeTurretDamageHealPercentage()
    {
        return Mathf.Max(0f, meleeTurretDamageHealPercentage);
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


    // ============================================================
    // EXPLOSION KNOCKBACK UPGRADE
    // ============================================================

    public void UnlockExplosionKnockback()
    {
        explosionKnockbackUnlocked = true;

        Debug.Log(
            $"[UnitData] {gameObject.name} unlocked explosion knockback."
        );
    }

    public bool HasExplosionKnockbackUpgrade()
    {
        return explosionKnockbackUnlocked;
    }


    // ============================================================
    // BOMB STUN UPGRADE
    // ============================================================

    public void UnlockBombStunUpgrade(
        float chance,
        int duration)
    {
        bombStunUpgradeUnlocked = true;

        bombStunChance = Mathf.Clamp01(chance);

        bombStunDuration = Mathf.Max(1, duration);

        Debug.Log(
            $"[BOMB STUN UNLOCKED] {gameObject.name} | " +
            $"Base chance: {bombStunChance * 100f}% | " +
            $"Duration: {bombStunDuration}"
        );
    }

    public bool HasBombStunUpgrade()
    {
        return bombStunUpgradeUnlocked;
    }

    public float GetBombStunChance()
    {
        return bombStunChance;
    }

    public int GetBombStunDuration()
    {
        return bombStunDuration;
    }


    // ============================================================
    // DEBUG
    // ============================================================

    public void DebugBonusJumps(AbilitySO ability)
    {
        if (ability == null)
            return;

        int bonus = GetBonusJumps(ability);
    }


    // ============================================================
    // RESET RUNTIME UPGRADES
    // ============================================================

    public void ResetRuntimeUpgrades()
    {
        abilityBonusJumps.Clear();
        abilityBonusBounceRange.Clear();
        abilityBonusStunChance.Clear();

        bonusBombStunChance = 0f;

        meleeTurretHealPercentage = 0f;
        meleeTurretDamageHealPercentage = 0f;

        explosionKnockbackUnlocked = false;

        bombStunUpgradeUnlocked = false;
        bombStunChance = 0f;
        bombStunDuration = 0;
    }


    // ============================================================
    // RESET EVERYTHING
    // ============================================================

    public void ResetRuntimeData()
    {
        ResetRuntimeUpgrades();
    }
}