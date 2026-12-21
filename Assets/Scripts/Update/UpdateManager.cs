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

    // Keep a single slot per item. The save format already supports repeated IDs.
    private readonly Dictionary<UpgradeSO, int> purchaseCounts = new();
    public event System.Action PurchasesChanged;

    public int GetPurchaseCount(UpgradeSO upgrade) =>
        upgrade != null && purchaseCounts.TryGetValue(upgrade, out int count) ? count : 0;

    private bool RecordPurchase(UpgradeSO upgrade)
    {
        int count = GetPurchaseCount(upgrade);
        if (count > 0 && !upgrade.CountsAsRing)
            return false;

        if (count == 0)
            purchasedUpgrades.Add(upgrade);
        purchaseCounts[upgrade] = count + 1;
        return true;
    }

    private readonly Dictionary<UnitData, HashSet<UpgradeSO>>
        appliedToUnits =
        new Dictionary<UnitData, HashSet<UpgradeSO>>();

    private readonly HashSet<UpgradeSO> appliedToCharacters =
        new HashSet<UpgradeSO>();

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
        UseSquad(GameSession.Instance != null ? GameSession.Instance.SelectedSquad : null);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // =====================================================
    // REGISTER PLAYER
    // =====================================================

    public void UseSquad(SquadSO squad)
    {
        if (squad?.squadMembers != null && squad.squadMembers.Length > 0 &&
            squad.squadMembers[0] != null)
            currentCharacter = squad.squadMembers[0];
    }

    public void SetCurrentUnit(UnitData unit)
    {
        if (unit == null)
            return;


        CharacterSO character = unit.GetCharacter();

        if (character == null || !character.isPlayerCharacter || currentUnit == unit)
            return;

        currentUnit = unit;
        currentCharacter = character;

        Debug.Log(
            "[PLAYER REGISTERED] " +
            unit.gameObject.name +
            " | Character: " + character.name
        );

        ApplyStoredUnitUpgrades();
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


        CharacterSO character = unit.GetCharacter();

        if (character == null)
        {
            Debug.LogError(
                "[PLAYER REFRESH FAILED] CharacterSO is NULL."
            );

            return;
        }

        if (!character.isPlayerCharacter)
            return;

        currentUnit = unit;
        currentCharacter = character;

        ApplyStoredUnitUpgrades();
        ApplyStoredCharacterUpgrades();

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

            if ((!upgrade.CountsAsRing && purchaseCounts.ContainsKey(upgrade)) ||
                result.Contains(upgrade))
                continue;

            if (upgrade is RingUpgrade ring && GameSession.Instance != null &&
                !ring.CanEquip(GameSession.Instance.SelectedSquad))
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

        if (!RecordPurchase(upgrade))
            return;

        if (upgrade is RingUpgrade ring)
        {
            // Restored purchases skip this step. Their health is already saved.
            if (PlayerDataManager.Instance != null)
                PlayerDataManager.Instance.GainMaxHealth(
                    Mathf.RoundToInt(ring.GetStatBonus(currentCharacter, StatKeys.MaxHealth, null)));

            PurchasesChanged?.Invoke();
            return;
        }

        PurchasesChanged?.Invoke();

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

            if (upgrade is TurretChargeUpgrade chargeUpgrade)
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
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

            if (upgrade is TurretChargeUpgrade chargeUpgrade)
                ApplyCombatUnitChargeUpgrade(target, chargeUpgrade);
        }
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
    // GET STAT UPGRADE BONUS
    // =====================================================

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
                total += ring.GetStatBonus(character, stat, ability) * GetPurchaseCount(ring);
        }

        return total;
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
        purchaseCounts.Clear();

        appliedToUnits.Clear();
        appliedToCharacters.Clear();

        combatUnits.Clear();
        appliedToCombatUnits.Clear();


        currentUnit = null;
        PurchasesChanged?.Invoke();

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

        RunStats.Reset();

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

            string id = GetUpgradeSaveKey(upgrade);

            int copies = GetPurchaseCount(upgrade);
            for (int i = 0; i < copies; i++)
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
        purchaseCounts.Clear();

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
                Debug.LogWarning(
                    "[UpdateManager] Upgrade not found: " + id
                );

                continue;
            }

            RecordPurchase(upgrade);
        }

        PurchasesChanged?.Invoke();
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
            allUpgradesCache = Resources.LoadAll<UpgradeSO>("Upgrades");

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