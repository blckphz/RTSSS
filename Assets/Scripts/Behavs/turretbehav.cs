using System.Collections.Generic;
using UnityEngine;

public class turretbehav : MonoBehaviour,
    IconditionsPuller,
    IRoundStartListener,
    IStatBonusSource
{
    [Header("Chain Lightning")]
    [SerializeField, Min(0)]
    private int chainLightningCharges = 0;

    [Header("Chain Lightning Buffs")]
    [SerializeField]
    private int chargedDamageBonus = 10;

    [SerializeField]
    private int chargedMaxTargetsBonus = 1;

    [Header("Charge Visual")]
    [SerializeField]
    private ParticleSystem chargeParticles;

    [Header("Charge System")]
    [SerializeField]
    private bool chainLightningUnlocked = false;

    [Header("Charged Melee Defense")]
    [SerializeField, Range(0f, 100f)]
    private float meleeStunChance = 25f;

    [SerializeField, Min(1)]
    private int meleeStunDuration = 1;

    [SerializeField]
    private StatusEffectSO meleeStunEffect;

    private void Start()
    {
        UpdateChargeParticles();
    }

    public bool UnlockChainLightning()
    {
        if (chainLightningUnlocked)
            return false;

        chainLightningUnlocked = true;

        UpdateChargeParticles();

        return true;
    }

    public bool IsChainLightningUnlocked()
    {
        return chainLightningUnlocked;
    }

    public bool IsChainLightningCharged()
    {
        return chainLightningUnlocked &&
               chainLightningCharges > 0;
    }

    public int GetChainLightningDamageBonus()
    {
        if (!IsChainLightningCharged())
            return 0;

        return chargedDamageBonus;
    }

    public int GetChainLightningMaxTargetsBonus()
    {
        if (!IsChainLightningCharged())
            return 0;

        return chargedMaxTargetsBonus;
    }

    public float GetStatBonus(string stat, AbilitySO ability)
    {
        if (!IsChainLightningCharged())
            return 0f;

        if (stat == StatKeys.Damage)
            return chargedDamageBonus;

        if (stat == StatKeys.Pierce)
            return chargedMaxTargetsBonus;

        return 0f;
    }

    public void TryStunAttacker(GameObject attacker)
    {
        // The turret must currently have Chain Lightning charges.
        if (!IsChainLightningCharged())
            return;

        if (attacker == null || meleeStunEffect == null)
            return;

        // Find the attacker's AttackUnit.
        AttackUnit attackerUnit =
            attacker.GetComponent<AttackUnit>();

        if (attackerUnit == null)
        {
            attackerUnit =
                attacker.GetComponentInParent<AttackUnit>();
        }

        if (attackerUnit == null)
        {
            attackerUnit =
                attacker.GetComponentInChildren<AttackUnit>(true);
        }

        if (attackerUnit == null || attackerUnit.IsDead())
            return;

        // Find this turret's AttackUnit.
        AttackUnit turretUnit =
            GetComponent<AttackUnit>();

        if (turretUnit == null)
        {
            turretUnit =
                GetComponentInParent<AttackUnit>();
        }

        if (turretUnit == null)
        {
            turretUnit =
                GetComponentInChildren<AttackUnit>(true);
        }

        if (turretUnit == null || turretUnit.IsDead())
            return;

        HealthManager turretHealth =
            turretUnit.GetHealthManager();

        HealthManager attackerHealth =
            attackerUnit.GetHealthManager();

        if (turretHealth == null || attackerHealth == null)
            return;

        // Never stun friendly attackers.
        if (turretHealth.GetTeam() == attackerHealth.GetTeam())
            return;

        // Roll the configured percentage chance.
        float chance = Mathf.Clamp(
            meleeStunChance,
            0f,
            100f
        );

        if (Random.Range(0f, 100f) >= chance)
            return;

        int duration = Mathf.Max(1, meleeStunDuration);

        bool applied = StatusEffectManager.Apply(
            attackerUnit.gameObject,
            meleeStunEffect,
            duration,
            gameObject
        );
    }

    public void AddChainLightningCharge()
    {
        AddChainLightningCharges(1);
    }

    public void AddChainLightningCharges(int amount)
    {
        if (!chainLightningUnlocked || amount <= 0)
            return;

        bool wasUncharged =
            chainLightningCharges <= 0;

        chainLightningCharges += amount;

        RunStats.Add(RunStats.TurretCharges, amount);

        if (wasUncharged)
        {
            AddUseToFirstAbility();
        }

        UpdateChargeParticles();
    }

    private void AddUseToFirstAbility()
    {
        AttackUnit attackUnit =
            GetComponent<AttackUnit>();

        if (attackUnit == null)
        {
            attackUnit =
                GetComponentInParent<AttackUnit>();
        }

        if (attackUnit == null)
        {
            attackUnit =
                GetComponentInChildren<AttackUnit>(true);
        }

        if (attackUnit == null)
        {
            return;
        }

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null ||
            runtimeAbilities.Count == 0)
        {
            return;
        }

        AbilityData firstAbility =
            runtimeAbilities[0];

        if (firstAbility == null)
            return;

        firstAbility.AddUse();
    }

    public int GetChainLightningCharges()
    {
        return chainLightningCharges;
    }

    // IRoundStartListener: a charge is used up at the start of a round.
    public void OnRoundStart()
    {
        ConsumeChainLightningCharge();
    }

    public void ConsumeChainLightningCharge()
    {
        if (!chainLightningUnlocked ||
            chainLightningCharges <= 0)
            return;

        chainLightningCharges--;

        UpdateChargeParticles();
    }

    public void ClearChainLightningCharges()
    {
        chainLightningCharges = 0;

        UpdateChargeParticles();
    }

    public List<string> GetConditions()
    {
        List<string> conditions =
            new List<string>();

        if (IsChainLightningCharged())
        {
            conditions.Add(
                $"Chain Lightning Charged ({chainLightningCharges})"
            );
        }

        return conditions;
    }

    private void UpdateChargeParticles()
    {
        if (chargeParticles == null)
            return;

        bool charged =
            IsChainLightningCharged();

        if (charged)
        {
            if (!chargeParticles.isPlaying)
                chargeParticles.Play();
        }
        else
        {
            if (chargeParticles.isPlaying)
                chargeParticles.Stop();
        }
    }
}
