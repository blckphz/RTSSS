using System.Collections.Generic;
using UnityEngine;

// A ring is a list of stat bonuses, reusable across classes.
//
// Every purchased copy contributes its bonuses. UpdateManager
// stores duplicate purchases and calculates their combined effect.
//
// Each modifier defines:
// - Which units receive the bonus.
// - Which ability slot receives the bonus.
// - Which stat is modified.
// - How much the stat changes.
[CreateAssetMenu(
    fileName = "NewRingUpgrade",
    menuName = "Upgrades/Ring Upgrade"
)]
public class RingUpgrade : UpgradeSO
{
    [Header("Stat Bonuses")]
    [SerializeField]
    private List<StatModifier> statBonuses =
        new List<StatModifier>();

    // Non-artifact rings appear in normal ring rewards.
    // Artifact-rarity ring assets appear in artifact rewards.
    public override bool CountsAsRing =>
        GetRarity() != Rarity.Artifact;

    // Normal and epic rings stack: each copy adds its bonuses again
    // (UpdateManager sums every purchased copy).
    public override bool Stackable =>
        GetRarity() != Rarity.Artifact;

    // One line per bonus.
    public override void AppendTooltipStats(
        System.Text.StringBuilder builder)
    {
        if (statBonuses == null)
            return;

        for (int i = 0; i < statBonuses.Count; i++)
        {
            StatModifier modifier = statBonuses[i];

            if (modifier == null ||
                string.IsNullOrEmpty(modifier.stat))
                continue;

            string amount = modifier.amount >= 0f
                ? $"+{modifier.amount:0.##}"
                : $"{modifier.amount:0.##}";

            string statName =
                modifier.stat.Replace('_', ' ');

            List<string> details = new List<string>();

            if (modifier.abilitySlot != StatModifierAbility.All)
            {
                details.Add(
                    "ability " +
                    modifier.abilitySlot.ToString()
                        .Replace("Ability", "")
                );
            }

            if (modifier.appliesTo == StatModifierTarget.Companions)
            {
                details.Add("companions");
            }
            else if (
                modifier.appliesTo ==
                StatModifierTarget.AllFriendly)
            {
                details.Add("all friendly units");
            }

            string suffix = details.Count > 0
                ? $" ({string.Join(", ", details)})"
                : string.Empty;

            builder.AppendLine(
                $"<b>{amount}</b> {statName}{suffix}"
            );
        }
    }

    public IReadOnlyList<StatModifier> GetStatBonuses()
    {
        return statBonuses;
    }

    // Returns this ring asset's bonus for one character,
    // one stat and one ability.
    //
    // UpdateManager calls this once for every purchased copy,
    // which makes repeated purchases stack automatically.
    public float GetStatBonus(
        CharacterSO character,
        string statName,
        AbilitySO ability)
    {
        if (statBonuses == null ||
            character == null ||
            string.IsNullOrEmpty(statName))
        {
            return 0f;
        }

        float total = 0f;

        for (int i = 0; i < statBonuses.Count; i++)
        {
            StatModifier modifier = statBonuses[i];

            if (modifier == null ||
                modifier.stat != statName ||
                !modifier.AppliesToAbility(ability) ||
                !modifier.AppliesTo(character))
            {
                continue;
            }

            total += modifier.amount;
        }

        return total;
    }
}
