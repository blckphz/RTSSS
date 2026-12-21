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

    public void SetCurrentUnit(UnitData unit)
    {
        if (unit == null)
            return;

        CharacterSO character = unit.GetCharacter();

        if (currentUnit == unit)
            return;

        currentUnit = unit;
        currentCharacter = character;

        ApplyStoredUnitUpgrades();
    }

    public void RefreshPlayerUpgradesAfterInitialization(UnitData unit)
    {
        if (unit == null)
        {
            return;
        }

        CharacterSO character = unit.GetCharacter();

        if (character == null)
        {
            return;
        }

        currentUnit = unit;
        currentCharacter = character;

        ApplyStoredUnitUpgrades();
        ApplyStoredCharacterUpgrades();
    }

    public CharacterSO GetCurrentCharacter()
    {
        return currentCharacter;
    }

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

            // Stackable rings stay on offer after they are bought.
            if (!upgrade.Stackable && purchasedUpgrades.Contains(upgrade))
                continue;

            result.Add(upgrade);
        }

        return result;
    }

    public List<UpgradeSO> GetPurchasedUpgrades()
    {
        return new List<UpgradeSO>(purchasedUpgrades);
    }

    // How many copies of an upgrade were bought this run.
    public int GetPurchaseCount(UpgradeSO upgrade)
    {
        int count = 0;
        foreach (UpgradeSO purchased in purchasedUpgrades)
        {
            if (purchased == upgrade)
                count++;
        }
        return count;
    }

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return;

        if (!upgrade.Stackable && purchasedUpgrades.Contains(upgrade))
            return;

        purchasedUpgrades.Add(upgrade);

        if (upgrade is RingUpgrade)
            return;

        // Turret charge

        if (upgrade is TurretChargeUpgrade chargeUpgrade)
        {
            ApplyToAllCombatUnits(chargeUpgrade);
            return;
        }

        // Player unit

        if (currentUnit != null)
        {
            ApplyUnitUpgrade(upgrade, currentUnit);
        }

        // Player character

        if (currentCharacter != null)
        {
            ApplyCharacterUpgrade(upgrade, currentCharacter);
        }
    }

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

            if (upgrade is TurretChargeUpgrade chargeUpgrade)
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
        }
    }

    public void RegisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        if (!combatUnits.Contains(target))
        {
            combatUnits.Add(target);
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

    public void UnregisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        combatUnits.Remove(target);
        appliedToCombatUnits.Remove(target);
    }

    private void ApplyStoredCombatUnitUpgrades(
        UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            if (upgrade is TurretChargeUpgrade chargeUpgrade)
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
        }
    }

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
            return;
        }

        chargeUpgrade.ApplyToTurret(turret);

        appliedToCombatUnits[target].Add(chargeUpgrade);
    }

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
    }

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

    // The total bonus that the purchased rings give one
    // character for one stat. Nothing is stored per unit: this is
    // worked out from the purchased list every time, so it is right
    // for any unit, whenever it was spawned.
    public float GetStatUpgradeBonus(
        CharacterSO character,
        string stat,
        AbilitySO ability = null)
    {
        if (character == null || string.IsNullOrEmpty(stat))
            return 0f;

        float total = 0f;

        for (int i = 0; i < purchasedUpgrades.Count; i++)
        {
            if (purchasedUpgrades[i] is RingUpgrade ring)
                total += ring.GetStatBonus(character, stat, ability);
        }

        return total;
    }

    public List<UpgradeableCombatUnit> GetRegisteredCombatUnits()
    {
        combatUnits.RemoveAll(unit => unit == null);

        return new List<UpgradeableCombatUnit>(combatUnits);
    }

    public void ResetRuntimeUpgrades()
    {
        purchasedUpgrades.Clear();

        appliedToUnits.Clear();
        appliedToCharacters.Clear();

        combatUnits.Clear();
        appliedToCombatUnits.Clear();

        currentUnit = null;
    }

    public void ResetAllUpgrades()
    {
        ResetRuntimeUpgrades();
    }

    public void BeginNewRun()
    {
        RunStats.Reset();

        ResetRuntimeUpgrades();
    }

    public List<string> GetPurchasedUpgradeIds()
    {
        List<string> ids = new List<string>();

        foreach (UpgradeSO upgrade in purchasedUpgrades)
        {
            if (upgrade == null)
                continue;

            string id = GetUpgradeSaveKey(upgrade);

            // One entry per copy, so stacked rings load back stacked.
            if (upgrade.Stackable || !ids.Contains(id))
                ids.Add(id);
        }

        return ids;
    }

    public void RestorePurchasedUpgrades(List<string> savedIds)
    {
        if (savedIds == null)
        {
            return;
        }

        purchasedUpgrades.Clear();

        appliedToUnits.Clear();
        appliedToCharacters.Clear();
        appliedToCombatUnits.Clear();

        foreach (string id in savedIds)
        {
            if (string.IsNullOrEmpty(id))
                continue;

            UpgradeSO upgrade = FindUpgradeById(id);

            if (upgrade == null)
            {
                continue;
            }

            if (upgrade.Stackable || !purchasedUpgrades.Contains(upgrade))
                purchasedUpgrades.Add(upgrade);
        }

        // Apply upgrades to the player if already registered.
        if (currentUnit != null)
        {
            ApplyStoredUnitUpgrades();
            ApplyStoredCharacterUpgrades();
        }

        // Apply upgrades to registered combat units.
        foreach (UpgradeableCombatUnit unit in combatUnits)
        {
            if (unit != null)
                ApplyStoredCombatUnitUpgrades(unit);
        }
    }

    // The key an upgrade is written to the save file under.
    // SaveId survives renaming the asset; the asset name is only the
    // fallback for upgrades that have no SaveId yet.
    private static string GetUpgradeSaveKey(UpgradeSO upgrade)
    {
        return string.IsNullOrWhiteSpace(upgrade.SaveId)
            ? upgrade.name
            : upgrade.SaveId.Trim();
    }

    private UpgradeSO[] allUpgradesCache;

    private UpgradeSO FindUpgradeById(string id)
    {
        if (allUpgradesCache == null)
            allUpgradesCache = Resources.LoadAll<UpgradeSO>("");

        // SaveId first: that is what current saves contain.
        foreach (UpgradeSO upgrade in allUpgradesCache)
        {
            if (upgrade != null &&
                !string.IsNullOrWhiteSpace(upgrade.SaveId) &&
                upgrade.SaveId.Trim() == id)
            {
                return upgrade;
            }
        }

        // Asset name second: upgrades without a SaveId, and saves
        // written before SaveId was used.
        foreach (UpgradeSO upgrade in allUpgradesCache)
        {
            if (upgrade != null && upgrade.name == id)
                return upgrade;
        }

        return null;
    }
}