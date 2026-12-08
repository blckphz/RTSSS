using UnityEngine;

public abstract class UpgradeSO : ScriptableObject
{
    [Header("Upgrade Information")]
    public string UpgradeName;

    [SerializeField]
    private string saveId;

    public string SaveId => saveId;

    [TextArea]
    public string Description;

    public Sprite Icon;

    public enum Rarity
    {
        Normal,
        Epic,
        Artifact
    }

    [Header("Upgrade Category")]
    [SerializeField] private Rarity rarity = Rarity.Normal;

    public Rarity GetRarity()
    {
        return rarity;
    }

    // True when this upgrade is offered with the normal ring rewards
    // (starting ring and the reward after a normal fight).
    public virtual bool CountsAsRing => false;

    public virtual void Apply(CharacterSO character)
    {
        if (character == null)
        {
            Debug.LogError("[UpgradeSO] Character is null.");
            return;
        }
    }

    public virtual void ApplyToUnit(UnitData unitData)
    {
        if (unitData == null)
        {
            Debug.LogError("[UpgradeSO] UnitData is null.");
            return;
        }
    }
}