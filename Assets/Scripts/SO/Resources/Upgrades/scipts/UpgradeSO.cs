using System.Text;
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

    // ============================================================
    // TOOLTIP
    //
    // Shown when hovering the upgrade in the perk bar: name,
    // description, then whatever AppendTooltipStats adds (its numbers
    // and what it has done this run, see RunStats).
    // ============================================================

    public string BuildTooltip(bool includeDescription = true)
    {
        StringBuilder builder = new StringBuilder();

        string title = string.IsNullOrEmpty(UpgradeName)
            ? name
            : UpgradeName;

        builder.AppendLine($"<b>{title}</b>");

        if (includeDescription &&
            !string.IsNullOrWhiteSpace(Description))
        {
            builder.AppendLine();
            builder.AppendLine(Description.Trim());
        }

        StringBuilder stats = new StringBuilder();

        AppendTooltipStats(stats);

        if (stats.Length > 0)
        {
            builder.AppendLine();
            builder.Append(stats);
        }

        return builder.ToString().TrimEnd();
    }

    // Override to add lines. Use AppendStat for "Label: value".
    public virtual void AppendTooltipStats(StringBuilder builder)
    {
    }

    protected static void AppendStat(
        StringBuilder builder,
        string label,
        object value)
    {
        builder.AppendLine($"{label}: <b>{value}</b>");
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