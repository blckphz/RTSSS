using System.Collections.Generic;
using UnityEngine;

// A ring is a list of stat bonuses, and it is the same for every class.
//
// Each line says: who gets it (hero, companions, everyone friendly),
// which ability slot (or all), which stat, and how much. Stat names
// are plain text, see StatKeys.cs. A stat a class does not use simply
// does nothing for that class.
//
// Nothing is applied or stored when a ring is bought. Units ask for
// their bonus whenever they need the number, so a ring also works for
// units that spawn later and after loading a save.
//
// Upgrades that change how one specific ability works are not rings:
// those are the artifact classes (BombStunArtifact, ...).
[CreateAssetMenu(
    fileName = "NewRingUpgrade",
    menuName = "Upgrades/Ring Upgrade"
)]
public class RingUpgrade : UpgradeSO
{
    [Header("Stat Bonuses")]
    [SerializeField]
    private List<StatModifier> statBonuses = new List<StatModifier>();

    // Offered with the normal ring rewards, unless its rarity is
    // Artifact: then it is offered with the artifacts.
    public override bool CountsAsRing =>
        GetRarity() != Rarity.Artifact;

    // A companion ring for piercing arrows has no effect on a bomb launcher.
    public bool CanEquip(SquadSO squad)
    {
        if (squad == null || statBonuses == null || statBonuses.Count != 1)
            return true;

        var bonus = statBonuses[0];
        if (bonus == null || bonus.appliesTo != StatModifierTarget.Companions ||
            bonus.stat != StatKeys.Pierce)
            return true;

        var pet = squad.Companion(false);
        return pet != null && pet.GetAbility<ArrowAttack>() != null;
    }

    // One line per bonus, e.g. "+2 damage (ability 1)".
    public override void AppendTooltipStats(System.Text.StringBuilder builder)
    {
        AppendBonuses(builder, 1);
    }

    public void AppendBonuses(System.Text.StringBuilder builder, int copies)
    {
        if (statBonuses == null)
            return;

        for (int i = 0; i < statBonuses.Count; i++)
        {
            StatModifier modifier = statBonuses[i];

            if (modifier == null || string.IsNullOrEmpty(modifier.stat))
                continue;

            float total = modifier.amount * copies;
            string amount = total >= 0f ? $"+{total:0.##}" : $"{total:0.##}";

            string statName = modifier.stat.Replace('_', ' ');

            List<string> details = new List<string>();

            if (modifier.abilitySlot != StatModifierAbility.All)
            {
                details.Add(
                    "ability " +
                    modifier.abilitySlot.ToString().Replace("Ability", ""));
            }

            if (modifier.appliesTo == StatModifierTarget.Companions)
                details.Add("companions");
            else if (modifier.appliesTo == StatModifierTarget.AllFriendly)
                details.Add("all friendly units");

            string suffix = details.Count > 0
                ? $" ({string.Join(", ", details)})"
                : string.Empty;

            builder.AppendLine($"<b>{amount}</b> {statName}{suffix}");
        }
    }

    public IReadOnlyList<StatModifier> GetStatBonuses()
    {
        return statBonuses;
    }

    // The bonus this ring gives one character for one stat.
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
