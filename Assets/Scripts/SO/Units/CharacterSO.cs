
using System;
using System.Collections.Generic;
using UnityEngine;

public enum UnitType
{
    Normal,
    Flying
}

[CreateAssetMenu(fileName = "NewCharacter", menuName = "Characters/Character")]
public class CharacterSO : ScriptableObject, ICharacterHolder
{
    [Header("Character Info")]
    public string characterName;
    public Sprite icon;
    public Sprite BackSprite;

    [Header("Prefab")]
    public GameObject prefabToSpawn;

    [Header("Combat")]
    public Team team;
    public bool isPlayerCharacter;
    public int maxHealth = 100;
    public int moveRange;
    public bool canwalkdiagonally;

    [Header("Unit Type")]
    public UnitType unitType = UnitType.Normal;

    [Header("Grid Footprint")]
    [Tooltip("Enemy footprint width/depth in grid tiles. 1 = 1x1, 3 = 3x3. Player characters and allies always use 1x1.")]
    [Min(1)] public int enemyFootprintSize = 1;

    [Header("Stronger Version (enemies)")]
    [Tooltip("Put in front of the name, e.g. Elite Skeleton. Used when an encounter's enemy entry has Stronger Version ticked.")]
    public string strongerNamePrefix = "Elite";

    [Tooltip("Max health of the stronger version. 1.5 = 50% more.")]
    [Min(1f)] public float strongerHealthMultiplier = 1.5f;

    [Tooltip("Damage of every ability of the stronger version. 1.5 = 50% more.")]
    [Min(1f)] public float strongerDamageMultiplier = 1.5f;

    [Tooltip("Extra tiles the stronger version can move.")]
    [Min(0)] public int strongerMoveRangeBonus = 0;

    [Tooltip("Colour laid over the sprite of the stronger version. White = no change.")]
    public Color strongerTint = Color.white;

    [Header("Abilities")]
    [SerializeField] private List<AbilitySO> abilities = new List<AbilitySO>();

    [Header("Passive Abilities")]
    [SerializeField] private List<PassiveSO> passives = new List<PassiveSO>();

    [Header("Attack Type")]
    public bool RangedAttacker;

    [Header("Character Upgrades")]
    [Tooltip("Only these upgrades can appear when this character levels up.")]
    public UpgradeSO[] upgrades;

    public int GetFootprintSize()
    {
        if (isPlayerCharacter || team == Team.Player ||
            string.Equals(team.ToString(), "Ally", StringComparison.OrdinalIgnoreCase))
            return 1;

        return Mathf.Max(1, enemyFootprintSize);
    }

    public List<AbilitySO> GetAbilities() { return abilities; }
    public int GetAbilityCount() { return abilities.Count; }
    public CharacterSO GetCharacterData() { return this; }

    public List<PassiveSO> GetPassives() { return passives; }
    public int GetPassiveCount() { return passives == null ? 0 : passives.Count; }

    public UpgradeSO GetUpgrade(int index)
    {
        if (upgrades == null || index < 0 || index >= upgrades.Length)
            return null;

        return upgrades[index];
    }

    public int GetUpgradeCount()
    {
        return upgrades == null ? 0 : upgrades.Length;
    }

    public T GetAbility<T>() where T : AbilitySO
    {
        if (abilities == null) return null;

        for (int i = 0; i < abilities.Count; i++)
            if (abilities[i] is T ability) return ability;

        return null;
    }
}
