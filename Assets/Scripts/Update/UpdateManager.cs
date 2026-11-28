
using System.Collections.Generic;
using UnityEngine;

public class UpdateManager : MonoBehaviour
{
    public static UpdateManager Instance { get; private set; }

    [Header("Current Player")]
    public UnitData currentUnit;
    public CharacterSO currentCharacter;

    [Header("Registered Combat Units")]
    private readonly List<UpgradeableCombatUnit> combatUnits =
        new List<UpgradeableCombatUnit>();

    private readonly Dictionary<UpgradeableCombatUnit, HashSet<UpgradeSO>>
        appliedToCombatUnits =
        new Dictionary<UpgradeableCombatUnit, HashSet<UpgradeSO>>();

    private readonly List<UpgradeSO> purchasedUpgrades =
        new List<UpgradeSO>();

    private readonly Dictionary<UnitData, HashSet<UpgradeSO>>
        appliedToUnits =
        new Dictionary<UnitData, HashSet<UpgradeSO>>();

    private readonly HashSet<UpgradeSO> appliedToCharacters =
        new HashSet<UpgradeSO>();

    private readonly Dictionary<UnitData, HashSet<RingUpgrade>>
        appliedPlayerRings =
        new Dictionary<UnitData, HashSet<RingUpgrade>>();

    private readonly Dictionary<UnitData, HashSet<RingUpgrade>>
        appliedChainBounce =
        new Dictionary<UnitData, HashSet<RingUpgrade>>();

    // UNITY

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // REGISTER PLAYER

    public void SetCurrentUnit(UnitData unit)
    {
        if (unit == null)
            return;

        CharacterSO character = unit.GetCharacter();

        if (character == null)
            return;

        if (!character.isPlayerCharacter &&
            character.team != Team.Player)
            return;

        currentUnit = unit;
        currentCharacter = character;

        ApplyStoredUnitUpgrades();
        ApplyPlayerRingUpgrades();
    }

    // REFRESH PLAYER AFTER INITIALIZATION

    public void RefreshPlayerUpgradesAfterInitialization(UnitData unit)
    {
        if (unit == null)
        {
            Debug.LogError(
                "[UpgradeManager] Cannot refresh upgrades: UnitData is NULL."
            );
            return;
        }

        CharacterSO character = unit.GetCharacter();

        if (character == null)
        {
            Debug.LogError(
                "[UpgradeManager] Cannot refresh upgrades: CharacterSO is NULL."
            );
            return;
        }

        if (!character.isPlayerCharacter &&
            character.team != Team.Player)
            return;

        currentUnit = unit;
        currentCharacter = character;

        ApplyStoredUnitUpgrades();
        ApplyStoredCharacterUpgrades();

        if (appliedPlayerRings.TryGetValue(
            unit,
            out HashSet<RingUpgrade> applied))
        {
            foreach (UpgradeSO upgrade in purchasedUpgrades)
            {
                if (upgrade is RingUpgrade ring &&
                    ring.GetTarget() == UpgradeTarget.Player &&
                    ring.GetStat() == RingStat.Health)
                {
                    applied.Remove(ring);
                }
            }
        }

        ApplyPlayerRingUpgrades();
    }

    public CharacterSO GetCurrentCharacter()
    {
        return currentCharacter;
    }

    // AVAILABLE UPGRADES

    public List<UpgradeSO> GetCurrentCharacterUpgrades()
    {
        List<UpgradeSO> result = new List<UpgradeSO>();

        if (currentCharacter == null)
            return result;

        UpgradeSO[] upgrades = currentCharacter.upgrades;

        if (upgrades == null)
            return result;

        foreach (UpgradeSO upgrade in upgrades)
        {
            if (upgrade == null)
                continue;

            if (purchasedUpgrades.Contains(upgrade))
                continue;

            result.Add(upgrade);
        }

        return result;
    }

    public List<UpgradeSO> GetPurchasedUpgrades()
    {
        return new List<UpgradeSO>(purchasedUpgrades);
    }

    // PURCHASE UPGRADE

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return;

        if (purchasedUpgrades.Contains(upgrade))
        {
            Debug.LogWarning(
                "[UpgradeManager] Upgrade already purchased: " +
                upgrade.UpgradeName
            );

            return;
        }

        purchasedUpgrades.Add(upgrade);

        // RING UPGRADES

        if (upgrade is RingUpgrade ring)
        {
            if (ring.GetTarget() == UpgradeTarget.Player)
            {
                ApplyPlayerRingUpgrade(ring);
            }
            else if (ring.GetTarget() == UpgradeTarget.Turret)
            {
                ApplyToAllCombatUnits(ring);
            }

            return;
        }

        // TURRET CHARGE

        if (upgrade is TurretChargeUpgrade chargeUpgrade)
        {
            ApplyToAllCombatUnits(chargeUpgrade);
            return;
        }

        // PLAYER UNIT

        if (currentUnit != null)
        {
            ApplyUnitUpgrade(upgrade, currentUnit);
        }
        else
        {
            Debug.Log(
                "[UpgradeManager] UnitData not registered yet. " +
                upgrade.UpgradeName +
                " will be applied when the player spawns."
            );
        }

        // PLAYER CHARACTER

        if (currentCharacter != null)
        {
            ApplyCharacterUpgrade(upgrade, currentCharacter);
        }
        else
        {
            Debug.Log(
                "[UpgradeManager] Character not registered yet. " +
                upgrade.UpgradeName +
                " will be applied when the player spawns."
            );
        }
    }

    // APPLY UPGRADE TO ALL COMBAT UNITS

    private void ApplyToAllCombatUnits(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return;

        for (int i = combatUnits.Count - 1; i >= 0; i--)
        {
            UpgradeableCombatUnit target = combatUnits[i];

            if (target == null)
            {
                combatUnits.RemoveAt(i);
                continue;
            }

            if (upgrade is RingUpgrade ring)
            {
                ApplyCombatUnitRingUpgrade(target, ring);
            }
            else if (upgrade is TurretChargeUpgrade chargeUpgrade)
            {
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
            }
        }
    }

    // REGISTER COMBAT UNIT

    public void RegisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        if (!combatUnits.Contains(target))
        {
            combatUnits.Add(target);

            Debug.Log(
                "[UpgradeManager] Combat unit registered: " +
                target.gameObject.name
            );
        }

        if (!appliedToCombatUnits.ContainsKey(target))
        {
            appliedToCombatUnits[target] =
                new HashSet<UpgradeSO>();
        }

        ApplyStoredCombatUnitUpgrades(target);
    }

    public void RegisterRingUpgradeTarget(UpgradeableCombatUnit target)
    {
        RegisterCombatUnit(target);
    }

    // UNREGISTER COMBAT UNIT

    public void UnregisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        combatUnits.Remove(target);
        appliedToCombatUnits.Remove(target);

        Debug.Log(
            "[UpgradeManager] Combat unit unregistered: " +
            target.gameObject.name
        );
    }

    // APPLY STORED COMBAT UNIT UPGRADES

    private void ApplyStoredCombatUnitUpgrades(
        UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            if (upgrade is RingUpgrade ring &&
                ring.GetTarget() == UpgradeTarget.Turret)
            {
                ApplyCombatUnitRingUpgrade(target, ring);
            }
            else if (upgrade is TurretChargeUpgrade chargeUpgrade)
            {
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
            }
        }
    }

    // APPLY RING TO COMBAT UNIT

    private void ApplyCombatUnitRingUpgrade(
        UpgradeableCombatUnit target,
        RingUpgrade ring)
    {
        if (target == null || ring == null)
            return;

        if (ring.GetTarget() != UpgradeTarget.Turret)
            return;

        if (ring.GetStat() == RingStat.ChainBounce)
            return;

        if (!appliedToCombatUnits.ContainsKey(target))
        {
            appliedToCombatUnits[target] =
                new HashSet<UpgradeSO>();
        }

        if (appliedToCombatUnits[target].Contains(ring))
            return;

        if (!target.CanApplyUpgrade(ring))
        {
            Debug.LogWarning(
                "[UpgradeManager] Combat unit rejected ring upgrade: " +
                ring.UpgradeName +
                " | Unit: " + target.gameObject.name
            );

            return;
        }

        target.ApplyUpgrade(ring);

        appliedToCombatUnits[target].Add(ring);

        Debug.Log(
            "[UpgradeManager] Combat unit ring applied: " +
            ring.UpgradeName +
            " | Unit: " + target.gameObject.name +
            " | Stat: " + ring.GetStat() +
            " | Bonus: +" + ring.GetBonusAmount()
        );
    }

    // APPLY TURRET CHARGE

    private void ApplyCombatUnitChargeUpgrade(
        UpgradeableCombatUnit target,
        TurretChargeUpgrade chargeUpgrade)
    {
        if (target == null || chargeUpgrade == null)
            return;

        if (!appliedToCombatUnits.ContainsKey(target))
        {
            appliedToCombatUnits[target] =
                new HashSet<UpgradeSO>();
        }

        if (appliedToCombatUnits[target].Contains(chargeUpgrade))
            return;

        turretbehav turret = FindTurretBehaviour(target);

        if (turret == null)
        {
            Debug.LogWarning(
                "[UpgradeManager] Could not apply Turret Charge: " +
                "no turretbehav found on " +
                target.gameObject.name
            );

            return;
        }

        chargeUpgrade.ApplyToTurret(turret);

        appliedToCombatUnits[target].Add(chargeUpgrade);

        Debug.Log(
            "[UpgradeManager] Turret Charge applied to: " +
            turret.gameObject.name
        );
    }

    // FIND TURRET BEHAVIOUR

    private turretbehav FindTurretBehaviour(
        UpgradeableCombatUnit target)
    {
        if (target == null)
            return null;

        turretbehav turret =
            target.GetComponent<turretbehav>();

        if (turret == null)
            turret = target.GetComponentInChildren<turretbehav>(true);

        if (turret == null)
            turret = target.GetComponentInParent<turretbehav>();

        return turret;
    }

    // APPLY UPGRADE TO UNITDATA

    private void ApplyUnitUpgrade(UpgradeSO upgrade, UnitData unit)
    {
        if (upgrade == null || unit == null)
            return;

        if (!appliedToUnits.ContainsKey(unit))
        {
            appliedToUnits[unit] = new HashSet<UpgradeSO>();
        }

        if (appliedToUnits[unit].Contains(upgrade))
            return;

        upgrade.ApplyToUnit(unit);

        appliedToUnits[unit].Add(upgrade);

        Debug.Log(
            "[UpgradeManager] Applied " +
            upgrade.UpgradeName +
            " to " +
            unit.gameObject.name
        );
    }

    // APPLY STORED UNIT UPGRADES

    private void ApplyStoredUnitUpgrades()
    {
        if (currentUnit == null)
            return;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            if (upgrade is RingUpgrade ||
                upgrade is TurretChargeUpgrade)
                continue;

            ApplyUnitUpgrade(upgrade, currentUnit);
        }
    }

    // APPLY UPGRADE TO CHARACTER

    private void ApplyCharacterUpgrade(
        UpgradeSO upgrade,
        CharacterSO character)
    {
        if (upgrade == null || character == null)
            return;

        if (appliedToCharacters.Contains(upgrade))
            return;

        upgrade.Apply(character);

        appliedToCharacters.Add(upgrade);
    }

    // APPLY STORED CHARACTER UPGRADES

    private void ApplyStoredCharacterUpgrades()
    {
        if (currentCharacter == null)
            return;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            if (upgrade is RingUpgrade ||
                upgrade is TurretChargeUpgrade)
                continue;

            ApplyCharacterUpgrade(upgrade, currentCharacter);
        }
    }

    // PLAYER RINGS

    private void ApplyPlayerRingUpgrades()
    {
        if (currentUnit == null)
            return;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade is RingUpgrade ring &&
                ring.GetTarget() == UpgradeTarget.Player)
            {
                ApplyPlayerRingUpgrade(ring);
            }
        }
    }

    private void ApplyPlayerRingUpgrade(RingUpgrade ring)
    {
        if (ring == null || currentUnit == null)
            return;

        if (!appliedPlayerRings.ContainsKey(currentUnit))
        {
            appliedPlayerRings[currentUnit] =
                new HashSet<RingUpgrade>();
        }

        if (appliedPlayerRings[currentUnit].Contains(ring))
            return;

        int amount = ring.GetBonusAmount();

        switch (ring.GetStat())
        {
            case RingStat.Health:
                {
                    HealthManager healthManager =
                        currentUnit.GetComponent<HealthManager>();

                    if (healthManager == null)
                    {
                        healthManager =
                            currentUnit.GetComponentInChildren<HealthManager>(true);
                    }

                    if (healthManager == null)
                    {
                        Debug.LogWarning(
                            "[UpgradeManager] Player Health ring: " +
                            "no HealthManager found."
                        );
                        return;
                    }

                    healthManager.AddMaxHealth(amount);

                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[UpgradeManager] Player Health ring applied: +" +
                        amount
                    );

                    break;
                }

            case RingStat.ChainBounce:
                {
                    CharacterSO character = currentUnit.GetCharacter();

                    if (character == null)
                        return;

                    ChainLightning chainLightning =
                        character.GetAbility<ChainLightning>();

                    if (chainLightning == null)
                    {
                        Debug.LogWarning(
                            "[UpgradeManager] ChainLightning not found."
                        );
                        return;
                    }

                    if (!appliedChainBounce.ContainsKey(currentUnit))
                    {
                        appliedChainBounce[currentUnit] =
                            new HashSet<RingUpgrade>();
                    }

                    if (appliedChainBounce[currentUnit].Contains(ring))
                        return;

                    currentUnit.AddBonusJumps(
                        chainLightning,
                        amount
                    );

                    appliedChainBounce[currentUnit].Add(ring);
                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[UpgradeManager] Player Chain Bounce: +" +
                        amount
                    );

                    break;
                }

            case RingStat.BounceRange:
                {
                    CharacterSO character = currentUnit.GetCharacter();

                    if (character == null)
                        return;

                    ChainLightning chainLightning =
                        character.GetAbility<ChainLightning>();

                    if (chainLightning == null)
                    {
                        Debug.LogWarning(
                            "[UpgradeManager] ChainLightning not found."
                        );
                        return;
                    }

                    currentUnit.AddBonusBounceRange(
                        chainLightning,
                        amount
                    );

                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[UpgradeManager] Player Bounce Range: +" +
                        amount
                    );

                    break;
                }

            case RingStat.Damage:
                {
                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[UpgradeManager] Player Damage ring registered: +" +
                        amount
                    );

                    break;
                }

            case RingStat.ExplosionSize:
            case RingStat.Ability1Damage:
            case RingStat.Ability2Damage:
            case RingStat.Ability3Damage:
            case RingStat.Ability4Damage:
                {
                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[UpgradeManager] Player ring registered: " +
                        ring.GetStat() +
                        " | Bonus: +" + amount
                    );

                    break;
                }

            case RingStat.Range:
                {
                    Debug.LogWarning(
                        "[UpgradeManager] Player Range ring not implemented."
                    );

                    break;
                }
        }
    }

    // GET PLAYER RING BONUS

    public int GetPlayerRingBonus(GameObject user, RingStat stat)
    {
        if (user == null || currentUnit == null)
            return 0;

        UnitData userUnit = user.GetComponent<UnitData>();

        if (userUnit == null)
            userUnit = user.GetComponentInParent<UnitData>();

        if (userUnit == null)
            userUnit = user.GetComponentInChildren<UnitData>(true);

        if (userUnit != currentUnit)
            return 0;

        int totalBonus = 0;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (!(upgrade is RingUpgrade ring))
                continue;

            if (ring.GetTarget() != UpgradeTarget.Player)
                continue;

            if (ring.GetStat() != stat)
                continue;

            totalBonus += ring.GetBonusAmount();
        }

        return totalBonus;
    }

    // GET REGISTERED COMBAT UNITS

    public List<UpgradeableCombatUnit> GetRegisteredCombatUnits()
    {
        combatUnits.RemoveAll(unit => unit == null);

        return new List<UpgradeableCombatUnit>(combatUnits);
    }

    // RESET

    public void ResetRuntimeUpgrades()
    {
        purchasedUpgrades.Clear();

        appliedToUnits.Clear();
        appliedToCharacters.Clear();

        combatUnits.Clear();
        appliedToCombatUnits.Clear();

        appliedPlayerRings.Clear();
        appliedChainBounce.Clear();

        currentUnit = null;
        currentCharacter = null;

        Debug.Log(
            "[UpgradeManager] Runtime upgrades cleared."
        );
    }

    public void ResetAllUpgrades()
    {
        ResetRuntimeUpgrades();
    }

    public void BeginNewRun()
    {
        Debug.Log(
            "[UpgradeManager] Starting a new run."
        );

        ResetRuntimeUpgrades();
    }
}
