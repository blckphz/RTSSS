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

    // =====================================================
    // UNITY
    // =====================================================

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

    // =====================================================
    // CHECK IF UNIT IS A TURRET
    // =====================================================

    private bool IsTurretUnit(UnitData unit)
    {
        if (unit == null)
            return false;

        turretbehav turret =
            unit.GetComponent<turretbehav>();

        if (turret == null)
        {
            turret =
                unit.GetComponentInParent<turretbehav>();
        }

        if (turret == null)
        {
            turret =
                unit.GetComponentInChildren<turretbehav>(true);
        }

        return turret != null;
    }

    // =====================================================
    // CHECK ACTUAL PLAYER
    // =====================================================

    private bool IsActualPlayerUnit(UnitData unit)
    {
        if (unit == null)
            return false;

        CharacterSO character = unit.GetCharacter();

        if (character == null)
            return false;

        // A turret must never replace the actual player.
        if (IsTurretUnit(unit))
            return false;

        return character.isPlayerCharacter ||
               character.team == Team.Player;
    }

    // =====================================================
    // REGISTER PLAYER
    // =====================================================

    public void SetCurrentUnit(UnitData unit)
    {
        if (unit == null)
            return;

        if (!IsActualPlayerUnit(unit))
        {
            Debug.Log(
                "[PLAYER REGISTRATION IGNORED] " +
                unit.gameObject.name +
                " | This object is not the actual player."
            );

            return;
        }

        CharacterSO character = unit.GetCharacter();

        if (currentUnit == unit)
            return;

        currentUnit = unit;
        currentCharacter = character;

        Debug.Log(
            "[PLAYER REGISTERED] " +
            unit.gameObject.name +
            " | Character: " + character.name
        );

        ApplyStoredUnitUpgrades();
        ApplyPlayerRingUpgrades();
    }

    // =====================================================
    // REFRESH PLAYER AFTER INITIALIZATION
    // =====================================================

    public void RefreshPlayerUpgradesAfterInitialization(UnitData unit)
    {
        if (unit == null)
        {
            Debug.LogError(
                "[PLAYER REFRESH FAILED] UnitData is NULL."
            );

            return;
        }

        if (!IsActualPlayerUnit(unit))
        {
            Debug.Log(
                "[PLAYER REFRESH IGNORED] " +
                unit.gameObject.name +
                " | Not the actual player."
            );

            return;
        }

        CharacterSO character = unit.GetCharacter();

        if (character == null)
        {
            Debug.LogError(
                "[PLAYER REFRESH FAILED] CharacterSO is NULL."
            );

            return;
        }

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

        Debug.Log(
            "[PLAYER REFRESHED] " +
            unit.gameObject.name
        );
    }

    public CharacterSO GetCurrentCharacter()
    {
        return currentCharacter;
    }

    // =====================================================
    // AVAILABLE UPGRADES
    // =====================================================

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

    // =====================================================
    // PURCHASE UPGRADE
    // =====================================================

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return;

        if (purchasedUpgrades.Contains(upgrade))
        {
            Debug.LogWarning(
                "[UPGRADE IGNORED] Already purchased: " +
                upgrade.UpgradeName
            );

            return;
        }

        purchasedUpgrades.Add(upgrade);

        Debug.Log(
            "[UPGRADE PURCHASED] " +
            upgrade.UpgradeName
        );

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
                "[UPGRADE PENDING] Player UnitData not registered: " +
                upgrade.UpgradeName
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
                "[UPGRADE PENDING] Player Character not registered: " +
                upgrade.UpgradeName
            );
        }
    }

    // =====================================================
    // APPLY UPGRADE TO ALL COMBAT UNITS
    // =====================================================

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

    // =====================================================
    // REGISTER COMBAT UNIT
    // =====================================================

    public void RegisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        if (!combatUnits.Contains(target))
        {
            combatUnits.Add(target);

            Debug.Log(
                "[COMBAT UNIT REGISTERED] " +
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

    // =====================================================
    // UNREGISTER COMBAT UNIT
    // =====================================================

    public void UnregisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        combatUnits.Remove(target);
        appliedToCombatUnits.Remove(target);

        Debug.Log(
            "[COMBAT UNIT UNREGISTERED] " +
            target.gameObject.name
        );
    }

    // =====================================================
    // APPLY STORED COMBAT UNIT UPGRADES
    // =====================================================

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

    // =====================================================
    // APPLY RING TO COMBAT UNIT
    // =====================================================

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
                "[TURRET RING REJECTED] " +
                ring.UpgradeName +
                " | Unit: " + target.gameObject.name
            );

            return;
        }

        target.ApplyUpgrade(ring);

        appliedToCombatUnits[target].Add(ring);

        Debug.Log(
            "[TURRET RING APPLIED] " +
            target.gameObject.name +
            " | Team: " +
            (target.GetComponent<HealthManager>() != null
                ? target.GetComponent<HealthManager>().GetTeam().ToString()
                : "Unknown") +
            " | Stat: " + ring.GetStat() +
            " | Bonus: +" + ring.GetBonusAmount()
        );
    }

    // =====================================================
    // APPLY TURRET CHARGE
    // =====================================================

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
                "[TURRET CHARGE FAILED] No turretbehav found on " +
                target.gameObject.name
            );

            return;
        }

        chargeUpgrade.ApplyToTurret(turret);

        appliedToCombatUnits[target].Add(chargeUpgrade);

        Debug.Log(
            "[TURRET CHARGE APPLIED] " +
            turret.gameObject.name
        );
    }

    // =====================================================
    // FIND TURRET BEHAVIOUR
    // =====================================================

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

    // =====================================================
    // APPLY UPGRADE TO UNITDATA
    // =====================================================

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
            "[PLAYER UNIT UPGRADE APPLIED] " +
            upgrade.UpgradeName +
            " | Unit: " + unit.gameObject.name
        );
    }

    // =====================================================
    // APPLY STORED UNIT UPGRADES
    // =====================================================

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

    // =====================================================
    // APPLY UPGRADE TO CHARACTER
    // =====================================================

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

    // =====================================================
    // APPLY STORED CHARACTER UPGRADES
    // =====================================================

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

    // =====================================================
    // PLAYER RINGS
    // =====================================================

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

        if (!IsActualPlayerUnit(currentUnit))
        {
            Debug.LogWarning(
                "[PLAYER RING BLOCKED] Current UnitData is not the player."
            );

            return;
        }

        if (!appliedPlayerRings.ContainsKey(currentUnit))
        {
            appliedPlayerRings[currentUnit] =
                new HashSet<RingUpgrade>();
        }

        if (appliedPlayerRings[currentUnit].Contains(ring))
            return;

        int amount = ring.GetBonusAmount();

        Debug.Log(
            "[PLAYER RING CHECK] " +
            currentUnit.gameObject.name +
            " | Stat: " + ring.GetStat() +
            " | Bonus: +" + amount
        );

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
                            "[PLAYER RING FAILED] No HealthManager found."
                        );

                        return;
                    }

                    healthManager.AddMaxHealth(amount);

                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[PLAYER RING APPLIED] Health +" + amount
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
                            "[PLAYER RING FAILED] ChainLightning not found."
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
                        "[PLAYER RING APPLIED] Chain Bounce +" + amount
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
                            "[PLAYER RING FAILED] ChainLightning not found."
                        );

                        return;
                    }

                    currentUnit.AddBonusBounceRange(
                        chainLightning,
                        amount
                    );

                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[PLAYER RING APPLIED] Bounce Range +" + amount
                    );

                    break;
                }

            case RingStat.ExplosionSize:
            case RingStat.Ability1Damage:
            case RingStat.Ability2Damage:
            case RingStat.Ability3Damage:
            case RingStat.Ability4Damage:
            case RingStat.Ability1Range:
            case RingStat.Ability2Range:
            case RingStat.Ability3Range:
            case RingStat.Ability4Range:
                {
                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[PLAYER RING REGISTERED] " +
                        ring.GetStat() +
                        " | Bonus: +" + amount
                    );

                    break;
                }

            case RingStat.Range:
                {
                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[PLAYER RING REGISTERED] Range +" + amount
                    );

                    break;
                }

            case RingStat.StunChance:
                {
                    // Bomb explosion stun chance bonus.
                    // Ring amount is a percentage, so convert it to 0-1.
                    currentUnit.AddBonusBombStunChance(
                        amount / 100f
                    );

                    // Chain Lightning stun chance bonus.
                    CharacterSO character = currentUnit.GetCharacter();

                    ChainLightning chainLightning = null;

                    if (character != null)
                    {
                        chainLightning =
                            character.GetAbility<ChainLightning>();
                    }

                    if (chainLightning != null)
                    {
                        currentUnit.AddBonusStunChance(
                            chainLightning,
                            amount
                        );

                        Debug.Log(
                            "[PLAYER RING APPLIED] Stun Chance +" +
                            amount +
                            "% | ChainLightning"
                        );
                    }
                    else
                    {
                        Debug.Log(
                            "[PLAYER RING] ChainLightning not found. " +
                            "Bomb stun bonus was still applied."
                        );
                    }

                    appliedPlayerRings[currentUnit].Add(ring);

                    Debug.Log(
                        "[PLAYER RING APPLIED] Bomb Stun Chance +" +
                        amount +
                        "%"
                    );

                    break;
                }
        }
    }

    // =====================================================
    // GET PLAYER RING BONUS
    // =====================================================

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

    // =====================================================
    // GET REGISTERED COMBAT UNITS
    // =====================================================

    public List<UpgradeableCombatUnit> GetRegisteredCombatUnits()
    {
        combatUnits.RemoveAll(unit => unit == null);

        return new List<UpgradeableCombatUnit>(combatUnits);
    }

    // =====================================================
    // RESET
    // =====================================================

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

        Debug.Log(
            "[UPGRADE RESET] Runtime upgrades cleared."
        );
    }

    public void ResetAllUpgrades()
    {
        ResetRuntimeUpgrades();
    }

    public void BeginNewRun()
    {
        Debug.Log(
            "[UPGRADE RESET] Starting a new run."
        );

        ResetRuntimeUpgrades();
    }


    // =====================================================
    // SAVE PURCHASED UPGRADE IDS
    // =====================================================

    public List<string> GetPurchasedUpgradeIds()
    {
        List<string> ids = new List<string>();

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            string id = upgrade.name;

            if (!ids.Contains(id))
                ids.Add(id);
        }

        return ids;
    }

    // =====================================================
    // RESTORE PURCHASED UPGRADES
    // =====================================================

    public void RestorePurchasedUpgrades(List<string> savedIds)
    {
        if (savedIds == null)
        {
            Debug.LogWarning(
                "[UpdateManager] No saved upgrade IDs."
            );

            return;
        }

        purchasedUpgrades.Clear();

        appliedToUnits.Clear();
        appliedToCharacters.Clear();
        appliedToCombatUnits.Clear();
        appliedPlayerRings.Clear();
        appliedChainBounce.Clear();

        foreach (string id in savedIds)
        {
            if (string.IsNullOrEmpty(id))
                continue;

            UpgradeSO upgrade = FindUpgradeById(id);

            if (upgrade == null)
            {
                Debug.LogWarning(
                    "[UpdateManager] Upgrade not found: " + id
                );

                continue;
            }

            if (!purchasedUpgrades.Contains(upgrade))
                purchasedUpgrades.Add(upgrade);
        }

        Debug.Log(
            "[UpdateManager] Restored " +
            purchasedUpgrades.Count +
            " purchased upgrades."
        );

        // Apply upgrades to the player if already registered.
        if (currentUnit != null)
        {
            ApplyStoredUnitUpgrades();
            ApplyStoredCharacterUpgrades();
            ApplyPlayerRingUpgrades();
        }

        // Apply upgrades to registered combat units.
        foreach (UpgradeableCombatUnit unit in combatUnits)
        {
            if (unit != null)
                ApplyStoredCombatUnitUpgrades(unit);
        }
    }

    // =====================================================
    // FIND UPGRADE ASSET
    // =====================================================

    private UpgradeSO FindUpgradeById(string id)
    {
        UpgradeSO[] allUpgrades =
            Resources.LoadAll<UpgradeSO>("");

        foreach (UpgradeSO upgrade in allUpgrades)
        {
            if (upgrade == null)
                continue;

            if (upgrade.name == id)
                return upgrade;
        }

        return null;
    }
}