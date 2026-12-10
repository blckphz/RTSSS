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

    // ============================================================
    // SHARED KEYWORDS
    //
    // Change the wording here and every ability follows.
    // ============================================================

    public static AbilityBehaviour Bounce() => new AbilityBehaviour(
        "Bounce",
        "Jumps from the first target to the next one nearby.");

    public static AbilityBehaviour Explosive() => new AbilityBehaviour(
        "Explosive",
        "Explodes and hits everything in the blast. Damage drops " +
        "off towards the edge.");

    public static AbilityBehaviour Pierce() => new AbilityBehaviour(
        "Pierce",
        "Passes through targets and keeps going.");

    public static AbilityBehaviour Stun() => new AbilityBehaviour(
        "Stun",
        "Enemies hit may be stunned and skip their turn.");

    public static AbilityBehaviour Grounded() => new AbilityBehaviour(
        "Grounded",
        "Only hits units on the ground.");
}
