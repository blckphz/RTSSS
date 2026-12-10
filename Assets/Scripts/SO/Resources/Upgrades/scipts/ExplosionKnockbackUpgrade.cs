using UnityEngine;

[CreateAssetMenu(
    fileName = "ExplosionKnockbackUpgrade",
    menuName = "Upgrades/Explosion Knockback"
)]
public class ExplosionKnockbackUpgrade : UpgradeSO
{
    public override void AppendTooltipStats(System.Text.StringBuilder builder)
    {
        int jumps = RunStats.GetInt(RunStats.HeroJumps);

        AppendStat(builder, "Tiles jumped this run",
            $"{RunStats.GetInt(RunStats.HeroTilesJumped)} " +
            $"({jumps} {(jumps == 1 ? "jump" : "jumps")})");

        AppendStat(builder, "Enemies knocked back this run",
            $"{RunStats.GetInt(RunStats.EnemiesKnockedBack)} " +
            $"({RunStats.GetInt(RunStats.EnemyTilesPushed)} tiles)");
    }

    public override void ApplyToUnit(UnitData unitData)
    {
        base.ApplyToUnit(unitData);

        if (unitData == null)
            return;

        unitData.UnlockExplosionKnockback();

        Debug.Log(
            "[ExplosionKnockbackUpgrade] Explosion knockback unlocked!"
        );
    }
}