using System.Collections.Generic;
using UnityEngine;

// The upgrades (rings, epics, artifacts) bought this run.
//
// Local co-op: every player has their own list. A unit only gets the
// upgrades of the player who owns it (AttackUnit.GetOwnerPlayer), so two
// players on the same class do not share each other's picks. Everything
// that takes a player defaults to player 0, which is the whole game in
// single player.
public class UpdateManager : MonoBehaviour
{
    public static UpdateManager Instance { get; private set; }

    public const int MaxPlayers = 2;

    [Header("Current Player")]
    // Player 1's hero (kept for the inspector and older callers).
    public UnitData currentUnit;
    public CharacterSO currentCharacter;

    [Header("Registered Combat Units")]
    private readonly List<UpgradeableCombatUnit> combatUnits =
        new List<UpgradeableCombatUnit>();

    private readonly Dictionary<UpgradeableCombatUnit, HashSet<UpgradeSO>>
        appliedToCombatUnits =
        new Dictionary<UpgradeableCombatUnit, HashSet<UpgradeSO>>();

    // One entry per player.
    private readonly PlayerUpgrades[] players = CreatePlayers();

    private readonly Dictionary<UnitData, HashSet<UpgradeSO>>
        appliedToUnits =
        new Dictionary<UnitData, HashSet<UpgradeSO>>();

    private class PlayerUpgrades
    {
        public readonly List<UpgradeSO> purchased = new List<UpgradeSO>();
        public readonly HashSet<UpgradeSO> appliedToCharacter = new HashSet<UpgradeSO>();
        public UnitData unit;
        public CharacterSO character;
    }

    private static PlayerUpgrades[] CreatePlayers()
    {
        PlayerUpgrades[] result = new PlayerUpgrades[MaxPlayers];

        for (int i = 0; i < result.Length; i++)
            result[i] = new PlayerUpgrades();

        return result;
    }

    private PlayerUpgrades Player(int player)
    {
        return players[Mathf.Clamp(player, 0, MaxPlayers - 1)];
    }

    // The player who owns a unit (0 when unknown).
    public static int OwnerOf(Component unit)
    {
        if (unit == null)
            return 0;

        AttackUnit attackUnit = unit as AttackUnit;

        if (attackUnit == null)
            attackUnit = unit.GetComponent<AttackUnit>() ?? unit.GetComponentInParent<AttackUnit>();

        return attackUnit != null ? attackUnit.GetOwnerPlayer() : 0;
    }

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

    // Only the player side's units: an enemy that was set up used to
    // become the "current unit" and receive the player's artifacts.
    private static bool IsPlayerSide(UnitData unit)
    {
        AttackUnit attackUnit = unit != null ? unit.GetComponent<AttackUnit>() ?? unit.GetComponentInParent<AttackUnit>() : null;

        if (attackUnit == null)
            return true;

        Team team = attackUnit.GetTeam();
        return team == Team.Player || team == Team.Ally;
    }

    private void SetPlayerUnit(UnitData unit)
    {
        int owner = OwnerOf(unit);
        PlayerUpgrades player = Player(owner);

        player.unit = unit;
        player.character = unit.GetCharacter();

        if (owner == 0)
        {
            currentUnit = unit;
            currentCharacter = player.character;
        }
    }

    public void SetCurrentUnit(UnitData unit)
    {
        if (unit == null || !IsPlayerSide(unit))
            return;

        if (Player(OwnerOf(unit)).unit == unit)
            return;

        SetPlayerUnit(unit);

        ApplyStoredUnitUpgrades(OwnerOf(unit));
    }

    public void RefreshPlayerUpgradesAfterInitialization(UnitData unit)
    {
        if (unit == null || unit.GetCharacter() == null)
            return;

        SetPlayerUnit(unit);

        int owner = OwnerOf(unit);
        ApplyStoredUnitUpgrades(owner);
        ApplyStoredCharacterUpgrades(owner);
    }

    public CharacterSO GetCurrentCharacter(int player = 0)
    {
        return Player(player).character;
    }

    public List<UpgradeSO> GetCurrentCharacterUpgrades(int player = 0)
    {
        List<UpgradeSO> result = new List<UpgradeSO>();

        PlayerUpgrades owner = Player(player);
        CharacterSO character = owner.character != null ? owner.character : SquadHero(player);
        UpgradeSO[] upgrades = character != null ? character.upgrades : null;

        if (upgrades == null)
            return result;

        foreach (UpgradeSO upgrade in upgrades)
        {
            if (upgrade == null)
                continue;

            // Stackable rings stay on offer after they are bought.
            if (!upgrade.Stackable && owner.purchased.Contains(upgrade))
                continue;

            result.Add(upgrade);
        }

        return result;
    }

    // The hero of a player's class, for when no hero has been placed yet
    // (the starting pick, player 2's first reward).
    private static CharacterSO SquadHero(int player)
    {
        GameSession session = GameSession.Instance;

        if (session == null)
            return null;

        SquadSO squad = player == 0 ? session.SelectedSquad : session.CoopSquad;

        return squad != null && squad.squadMembers != null && squad.squadMembers.Length > 0
            ? squad.squadMembers[0]
            : null;
    }

    public List<UpgradeSO> GetPurchasedUpgrades(int player = 0)
    {
        return new List<UpgradeSO>(Player(player).purchased);
    }

    // How many copies of an upgrade a player bought this run.
    public int GetPurchaseCount(UpgradeSO upgrade, int player = 0)
    {
        int count = 0;

        foreach (UpgradeSO purchased in Player(player).purchased)
        {
            if (purchased == upgrade)
                count++;
        }

        return count;
    }

    public void ApplyUpgrade(UpgradeSO upgrade, int player = 0)
    {
        if (upgrade == null)
            return;

        PlayerUpgrades owner = Player(player);

        if (!upgrade.Stackable && owner.purchased.Contains(upgrade))
            return;

        owner.purchased.Add(upgrade);

        if (upgrade is RingUpgrade)
            return;

        // Turret charge: the player's own turrets.
        if (upgrade is TurretChargeUpgrade chargeUpgrade)
        {
            ApplyToCombatUnitsOf(player, chargeUpgrade);
            return;
        }

        // Player unit
        if (owner.unit != null)
            ApplyUnitUpgrade(upgrade, owner.unit);

        // Player character
        if (owner.character != null)
            ApplyCharacterUpgrade(upgrade, owner);
    }

    private void ApplyToCombatUnitsOf(int player, TurretChargeUpgrade upgrade)
    {
        for (int i = combatUnits.Count - 1; i >= 0; i--)
        {
            UpgradeableCombatUnit target = combatUnits[i];

            if (target == null)
            {
                combatUnits.RemoveAt(i);
                continue;
            }

            if (OwnerOf(target) == Mathf.Clamp(player, 0, MaxPlayers - 1))
                ApplyCombatUnitChargeUpgrade(target, upgrade);
        }
    }

    public void RegisterCombatUnit(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        if (!combatUnits.Contains(target))
            combatUnits.Add(target);

        if (!appliedToCombatUnits.ContainsKey(target))
            appliedToCombatUnits[target] = new HashSet<UpgradeSO>();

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

    private void ApplyStoredCombatUnitUpgrades(UpgradeableCombatUnit target)
    {
        if (target == null)
            return;

        foreach (UpgradeSO upgrade in Player(OwnerOf(target)).purchased)
        {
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
            appliedToCombatUnits[target] = new HashSet<UpgradeSO>();

        if (appliedToCombatUnits[target].Contains(chargeUpgrade))
            return;

        turretbehav turret = FindTurretBehaviour(target);

        if (turret == null)
            return;

        chargeUpgrade.ApplyToTurret(turret);

        appliedToCombatUnits[target].Add(chargeUpgrade);
    }

    private turretbehav FindTurretBehaviour(UpgradeableCombatUnit target)
    {
        if (target == null)
            return null;

        turretbehav turret = target.GetComponent<turretbehav>();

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
            appliedToUnits[unit] = new HashSet<UpgradeSO>();

        if (appliedToUnits[unit].Contains(upgrade))
            return;

        upgrade.ApplyToUnit(unit);

        appliedToUnits[unit].Add(upgrade);
    }

    private void ApplyStoredUnitUpgrades(int player)
    {
        PlayerUpgrades owner = Player(player);

        if (owner.unit == null)
            return;

        foreach (UpgradeSO upgrade in owner.purchased)
        {
            if (upgrade == null || upgrade is RingUpgrade || upgrade is TurretChargeUpgrade)
                continue;

            ApplyUnitUpgrade(upgrade, owner.unit);
        }
    }

    private void ApplyCharacterUpgrade(UpgradeSO upgrade, PlayerUpgrades owner)
    {
        if (upgrade == null || owner.character == null)
            return;

        if (owner.appliedToCharacter.Contains(upgrade))
            return;

        upgrade.Apply(owner.character);

        owner.appliedToCharacter.Add(upgrade);
    }

    private void ApplyStoredCharacterUpgrades(int player)
    {
        PlayerUpgrades owner = Player(player);

        if (owner.character == null)
            return;

        foreach (UpgradeSO upgrade in owner.purchased)
        {
            if (upgrade == null || upgrade is RingUpgrade || upgrade is TurretChargeUpgrade)
                continue;

            ApplyCharacterUpgrade(upgrade, owner);
        }
    }

    // The total bonus that one player's rings give one character for one
    // stat. Nothing is stored per unit: this is worked out from the
    // purchased list every time, so it is right for any unit, whenever it
    // was spawned.
    public float GetStatUpgradeBonus(
        CharacterSO character,
        string stat,
        AbilitySO ability = null,
        int player = 0)
    {
        if (character == null || string.IsNullOrEmpty(stat))
            return 0f;

        List<UpgradeSO> purchased = Player(player).purchased;
        float total = 0f;

        for (int i = 0; i < purchased.Count; i++)
        {
            if (purchased[i] is RingUpgrade ring)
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
        foreach (PlayerUpgrades player in players)
        {
            player.purchased.Clear();
            player.appliedToCharacter.Clear();
            player.unit = null;
        }

        appliedToUnits.Clear();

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

    public List<string> GetPurchasedUpgradeIds(int player = 0)
    {
        List<string> ids = new List<string>();

        foreach (UpgradeSO upgrade in Player(player).purchased)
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

    public void RestorePurchasedUpgrades(List<string> savedIds, int player = 0)
    {
        if (savedIds == null)
            return;

        PlayerUpgrades owner = Player(player);

        owner.purchased.Clear();
        owner.appliedToCharacter.Clear();

        // Units of this player get everything applied again.
        List<UnitData> stale = new List<UnitData>();

        foreach (UnitData unit in appliedToUnits.Keys)
        {
            if (unit == null || OwnerOf(unit) == Mathf.Clamp(player, 0, MaxPlayers - 1))
                stale.Add(unit);
        }

        foreach (UnitData unit in stale)
            appliedToUnits.Remove(unit);

        List<UpgradeableCombatUnit> staleCombat = new List<UpgradeableCombatUnit>();

        foreach (UpgradeableCombatUnit unit in appliedToCombatUnits.Keys)
        {
            if (unit == null || OwnerOf(unit) == Mathf.Clamp(player, 0, MaxPlayers - 1))
                staleCombat.Add(unit);
        }

        foreach (UpgradeableCombatUnit unit in staleCombat)
            appliedToCombatUnits.Remove(unit);

        foreach (string id in savedIds)
        {
            if (string.IsNullOrEmpty(id))
                continue;

            UpgradeSO upgrade = FindUpgradeById(id);

            if (upgrade == null)
                continue;

            if (upgrade.Stackable || !owner.purchased.Contains(upgrade))
                owner.purchased.Add(upgrade);
        }

        // Apply upgrades to the player if already registered.
        if (owner.unit != null)
        {
            ApplyStoredUnitUpgrades(player);
            ApplyStoredCharacterUpgrades(player);
        }

        // Apply upgrades to this player's registered combat units.
        foreach (UpgradeableCombatUnit unit in combatUnits)
        {
            if (unit != null && OwnerOf(unit) == Mathf.Clamp(player, 0, MaxPlayers - 1))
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
