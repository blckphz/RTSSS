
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

    // ============================================================
    // START
    // ============================================================

    private void Start()
    {
        UpdateChargeParticles();
    }

    // ============================================================
    // UNLOCK CHAIN LIGHTNING
    // ============================================================

    public bool UnlockChainLightning()
    {
        if (chainLightningUnlocked)
            return false;

        chainLightningUnlocked = true;

        Debug.Log(
            gameObject.name +
            " unlocked Chain Lightning."
        );

        UpdateChargeParticles();

        return true;
    }

    // ============================================================
    // CHECK IF UNLOCKED
    // ============================================================

    public bool IsChainLightningUnlocked()
    {
        return chainLightningUnlocked;
    }

    // ============================================================
    // CHECK IF CHARGED
    // ============================================================

    public bool IsChainLightningCharged()
    {
        return chainLightningUnlocked &&
               chainLightningCharges > 0;
    }

    // ============================================================
    // DAMAGE BONUS
    // ============================================================

    public int GetChainLightningDamageBonus()
    {
        if (!IsChainLightningCharged())
            return 0;

        return chargedDamageBonus;
    }

    // ============================================================
    // MAX TARGETS BONUS
    // ============================================================

    public int GetChainLightningMaxTargetsBonus()
    {
        if (!IsChainLightningCharged())
            return 0;

        return chargedMaxTargetsBonus;
    }

    // ============================================================
    // STAT BONUSES
    //
    // While charged, the turret deals more damage and its projectiles
    // pierce more targets. Abilities get this through the normal stat
    // lookup, so they do not need to know what a turret is.
    // ============================================================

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

    // ============================================================
    // ADD ONE CHARGE
    // ============================================================

    public void AddChainLightningCharge()
    {
        AddChainLightningCharges(1);
    }

    // ============================================================
    // ADD MULTIPLE CHARGES
    // ============================================================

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

        Debug.Log(
            gameObject.name +
            " gained " +
            amount +
            " Chain Lightning charge(s). " +
            "Total charges: " +
            chainLightningCharges
        );

        UpdateChargeParticles();
    }

    // ============================================================
    // ADD USE TO FIRST ABILITY
    // ============================================================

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
            Debug.LogWarning(
                gameObject.name +
                " could not add Chain Lightning ability use: " +
                "no AttackUnit found."
            );

            return;
        }

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null ||
            runtimeAbilities.Count == 0)
        {
            Debug.LogWarning(
                gameObject.name +
                " has no runtime abilities."
            );

            return;
        }

        AbilityData firstAbility =
            runtimeAbilities[0];

        if (firstAbility == null)
            return;

        firstAbility.AddUse();

        Debug.Log(
            gameObject.name +
            " added 1 use to its first ability. " +
            "Remaining uses: " +
            firstAbility.GetUsesRemaining()
        );
    }

    // ============================================================
    // GET CHARGES
    // ============================================================

    public int GetChainLightningCharges()
    {
        return chainLightningCharges;
    }

    // ============================================================
    // CONSUME ONE CHARGE
    // ============================================================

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

        Debug.Log(
            gameObject.name +
            " lost 1 Chain Lightning charge. " +
            "Remaining charges: " +
            chainLightningCharges
        );

        UpdateChargeParticles();
    }

    // ============================================================
    // CLEAR CHARGES
    // ============================================================

    public void ClearChainLightningCharges()
    {
        chainLightningCharges = 0;

        UpdateChargeParticles();
    }

    // ============================================================
    // CONDITIONS
    // ============================================================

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

    // ============================================================
    // UPDATE PARTICLES
    // ============================================================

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
