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

    [Header("Tesla Coil Passive")]
    [Tooltip("Set by the Tesla Coil artifact. Holds the charged bonuses and the melee stun.")]
    [SerializeField]
    private TeslaCoilPassive teslaPassive;

    [Header("Charge Visual")]
    [SerializeField]
    private ParticleSystem chargeParticles;

    [Header("Charge System")]
    [SerializeField]
    private bool chainLightningUnlocked = false;

    // The extra shot a charged turret gets. Given once when it becomes
    // charged and taken back when the charge runs out (before, every
    // charge-up added one more shot per turn forever).
    private bool extraUseGranted;

    private void Start()
    {
        EnsurePassiveListed();
        UpdateChargeParticles();
    }

    public bool UnlockChainLightning()
    {
        return UnlockChainLightning(teslaPassive);
    }

    public bool UnlockChainLightning(TeslaCoilPassive passive)
    {
        if (passive != null)
            teslaPassive = passive;

        EnsurePassiveListed();

        if (chainLightningUnlocked)
            return false;

        chainLightningUnlocked = true;

        UpdateChargeParticles();

        return true;
    }

    public TeslaCoilPassive GetTeslaPassive()
    {
        return teslaPassive;
    }

    // Shows the Tesla Coil in the turret's passives (perks). Safe to call
    // again: the card that places the turret may reset its passives after
    // the artifact was applied, so this also runs in Start and each round.
    private void EnsurePassiveListed()
    {
        if (!chainLightningUnlocked || teslaPassive == null)
            return;

        PassiveManager passives = PassiveManager.FindOn(gameObject);

        if (passives != null)
            passives.AddPassive(teslaPassive);
    }

    private int ChargedDamageBonus =>
        teslaPassive != null ? teslaPassive.GetChargedDamageBonus() : 0;

    private int ChargedMaxTargetsBonus =>
        teslaPassive != null ? teslaPassive.GetChargedMaxTargetsBonus() : 0;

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

        return ChargedDamageBonus;
    }

    public int GetChainLightningMaxTargetsBonus()
    {
        if (!IsChainLightningCharged())
            return 0;

        return ChargedMaxTargetsBonus;
    }

    public float GetStatBonus(string stat, AbilitySO ability)
    {
        if (!IsChainLightningCharged())
            return 0f;

        if (stat == StatKeys.Damage)
            return ChargedDamageBonus;

        if (stat == StatKeys.Pierce)
            return ChargedMaxTargetsBonus;

        return 0f;
    }

    public void TryStunAttacker(GameObject attacker)
    {
        // The turret must currently have Chain Lightning charges.
        if (!IsChainLightningCharged())
            return;

        if (attacker == null || teslaPassive == null ||
            teslaPassive.GetMeleeStunEffect() == null)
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
            teslaPassive.GetMeleeStunChance(),
            0f,
            100f
        );

        if (GameRandom.Range(0f, 100f) >= chance)
            return;

        int duration = teslaPassive.GetMeleeStunDuration();

        bool applied = StatusEffectManager.Apply(
            attackerUnit.gameObject,
            teslaPassive.GetMeleeStunEffect(),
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

        if (wasUncharged && !extraUseGranted)
        {
            extraUseGranted = AddUseToFirstAbility();
        }

        UpdateChargeParticles();
    }

    private bool AddUseToFirstAbility()
    {
        AbilityData firstAbility = GetFirstAbility();

        if (firstAbility == null)
            return false;

        firstAbility.AddUse();
        return true;
    }

    private void RemoveExtraUse()
    {
        if (!extraUseGranted)
            return;

        extraUseGranted = false;

        AbilityData firstAbility = GetFirstAbility();

        if (firstAbility != null)
            firstAbility.RemoveExtraUse();
    }

    private AbilityData GetFirstAbility()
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
            return null;
        }

        List<AbilityData> runtimeAbilities =
            attackUnit.GetRuntimeAbilities();

        if (runtimeAbilities == null ||
            runtimeAbilities.Count == 0)
        {
            return null;
        }

        return runtimeAbilities[0];
    }

    public int GetChainLightningCharges()
    {
        return chainLightningCharges;
    }

    // IRoundStartListener: a charge is used up at the start of a round.
    public void OnRoundStart()
    {
        EnsurePassiveListed();
        ConsumeChainLightningCharge();
    }

    public void ConsumeChainLightningCharge()
    {
        if (!chainLightningUnlocked ||
            chainLightningCharges <= 0)
            return;

        chainLightningCharges--;

        if (chainLightningCharges <= 0)
            RemoveExtraUse();

        UpdateChargeParticles();
    }

    public void ClearChainLightningCharges()
    {
        chainLightningCharges = 0;

        RemoveExtraUse();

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
