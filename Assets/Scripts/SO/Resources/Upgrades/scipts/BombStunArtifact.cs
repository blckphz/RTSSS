using UnityEngine;

[CreateAssetMenu(
    fileName = "BombStunArtifact",
    menuName = "Upgrades/Artifacts/Rusty/Bomb Stun"
)]
public class BombStunArtifact : UpgradeSO
{
    [Header("Bomb Stun")]

    [SerializeField, Range(0f, 1f)]
    private float stunChance = 0.2f;

    [SerializeField, Min(1)]
    private int stunDuration = 1;

    public float GetStunChance()
    {
        return stunChance;
    }

    public int GetStunDuration()
    {
        return stunDuration;
    }

    public override void AppendTooltipStats(System.Text.StringBuilder builder)
    {
        // Chance and duration are shown in the bomb's Stun behaviour.
        AppendStat(builder, "Enemies stunned this run",
            RunStats.GetInt(RunStats.BombStuns));
    }

    public override void ApplyToUnit(UnitData unitData)
    {
        base.ApplyToUnit(unitData);

        if (unitData == null)
            return;

        unitData.UnlockBombStunUpgrade(
            stunChance,
            stunDuration
        );
    }
}