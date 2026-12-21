using UnityEngine;

[CreateAssetMenu(
    fileName = "TurretChargeUpgrade",
    menuName = "Upgrades/Turret Charge Upgrade"
)]
public class TurretChargeUpgrade : UpgradeSO
{
    public override void AppendTooltipStats(System.Text.StringBuilder builder)
    {
        AppendStat(builder, "Turret charges this run",
            RunStats.GetInt(RunStats.TurretCharges));
    }

    public bool ApplyToTurret(turretbehav turret)
    {
        if (turret == null)
        {
            return false;
        }

        turret.UnlockChainLightning();

        return true;
    }
}
