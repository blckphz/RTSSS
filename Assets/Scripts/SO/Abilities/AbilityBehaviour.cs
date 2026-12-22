using System.Collections.Generic;
using System.Text;

// A keyword shown under an ability in the info panel, such as
// "Bounce" or "Explosive". Hovering it opens the second tooltip with
// what the keyword means and the ability's current numbers for it
// (rings, artifacts and status effects included).
//
// Abilities add their keywords in AbilitySO.AddBehaviours. The shared
// names and descriptions live at the bottom of this file, so every
// ability uses the same wording.
public class AbilityBehaviour
{
    public readonly string name;
    public readonly string description;

    private readonly List<string> stats = new List<string>();

    public AbilityBehaviour(string name, string description)
    {
        this.name = name;
        this.description = description;
    }

    // Adds one "Label: value" line. Returns itself, so calls can be
    // chained: Bounce().AddStat("Bounces", 3).AddStat(...)
    public AbilityBehaviour AddStat(string label, object value)
    {
        stats.Add($"{label}: <b>{value}</b>");
        return this;
    }

    public string BuildTooltip()
    {
        StringBuilder builder = new StringBuilder();

        builder.AppendLine($"<b>{name}</b>");

        if (!string.IsNullOrEmpty(description))
        {
            builder.AppendLine();
            builder.AppendLine(description);
        }

        if (stats.Count > 0)
        {
            builder.AppendLine();

            for (int i = 0; i < stats.Count; i++)
                builder.AppendLine(stats[i]);
        }

        return builder.ToString();
    }

    // Change the wording here and every ability follows.

    public static AbilityBehaviour Bounce() => new AbilityBehaviour(
        "Bounce",
        "Jumps to nearby targets.");

    public static AbilityBehaviour Explosive() => new AbilityBehaviour(
        "Explosive",
        "Hits everything in the blast.");

    public static AbilityBehaviour Pierce() => new AbilityBehaviour(
        "Pierce",
        "Passes through targets.");

    public static AbilityBehaviour Stun() => new AbilityBehaviour(
        "Stun",
        "May stun enemies hit.");

    public static AbilityBehaviour Cripple() => new AbilityBehaviour(
        "Cripple",
        "May cripple targets hit: they can only move half as far.");

    public static AbilityBehaviour Grounded() => new AbilityBehaviour(
        "Grounded",
        "Only hits ground units.");

    public static AbilityBehaviour Repair() => new AbilityBehaviour(
        "Repair",
        "Hitting your turret heals it.");

    public static AbilityBehaviour Limited() => new AbilityBehaviour(
        "Limited",
        "Only a few can be out at once.");

    public static AbilityBehaviour Summon() => new AbilityBehaviour(
        "Summon",
        "Calls a unit onto the closest free tile. It fights like any other unit.");

    public static AbilityBehaviour Transform() => new AbilityBehaviour(
        "Transform",
        "Turns into another unit for a while: new abilities, health and passives.");

    public static AbilityBehaviour Daytime() => new AbilityBehaviour(
        "Daytime",
        "Daytime bonus.");

    public static AbilityBehaviour Nighttime() => new AbilityBehaviour(
        "Nighttime",
        "Nighttime bonus.");
}
