using UnityEngine;

// Huntress legendary, per shot: every enemy an arrow hits raises THAT
// arrow's chance to keep going once it has hit as many enemies as it
// normally can. Each extra enemy rolls again, with the higher chance.
// The next arrow starts from zero.
[CreateAssetMenu(
    fileName = "PierceMomentumArtifact",
    menuName = "Upgrades/Artifacts/Huntress/Pierce Momentum"
)]
public class PierceMomentumArtifact : UpgradeSO
{
    // Kept next to the artifact (see StatKeys).
    private const string StatUnlocked = "pierce_momentum_unlocked";
    private const string StatPerPierce = "pierce_momentum_per_pierce";
    private const string StatMaxChance = "pierce_momentum_max_chance";

    public const string RunStatPierces = "arrow_pierces";

    [Header("Pierce Momentum")]
    [Tooltip("Chance to keep going, per enemy this arrow has hit, in percent.")]
    [SerializeField, Min(0f)]
    private float chancePerPierce = 15f;

    [Tooltip("The extra pierce chance never goes above this, in percent.")]
    [SerializeField, Range(0f, 100f)]
    private float maxChance = 75f;

    public override void ApplyToUnit(UnitData unitData)
    {
        base.ApplyToUnit(unitData);

        if (unitData == null)
            return;

        unitData.SetStat(StatUnlocked, 1f);
        unitData.SetStat(StatPerPierce, chancePerPierce);
        unitData.SetStat(StatMaxChance, maxChance);
    }

    public override void AppendTooltipStats(System.Text.StringBuilder builder)
    {
        int pierces = RunStats.GetInt(RunStatPierces);

        AppendStat(builder, "Chance per enemy hit", $"{chancePerPierce:0.#}%");
        AppendStat(builder, "Max chance", $"{maxChance:0.#}%");
        AppendStat(builder, "Extra enemies pierced this run", pierces);
    }

    public static bool IsUnlocked(UnitData unitData)
    {
        return unitData != null && unitData.HasStat(StatUnlocked);
    }

    public static float GetChancePerHit(UnitData unitData) =>
        IsUnlocked(unitData) ? unitData.GetStat(StatPerPierce) : 0f;

    public static float GetMaxChance(UnitData unitData) =>
        IsUnlocked(unitData) ? unitData.GetStat(StatMaxChance) : 0f;

    // Chance, in percent, that an arrow which has hit this many enemies
    // keeps going (0 without the artifact).
    public static float GetChance(UnitData unitData, int enemiesHit)
    {
        if (!IsUnlocked(unitData))
            return 0f;

        return Mathf.Min(
            unitData.GetStat(StatMaxChance),
            enemiesHit * unitData.GetStat(StatPerPierce));
    }

    // An arrow went through one more enemy thanks to the artifact.
    public static void RecordExtraPierce(UnitData unitData)
    {
        if (IsUnlocked(unitData))
            RunStats.Add(RunStatPierces);
    }
}
