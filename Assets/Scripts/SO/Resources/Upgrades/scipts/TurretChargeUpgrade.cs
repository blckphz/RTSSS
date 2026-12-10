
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
            Debug.LogWarning(
                "[TurretChargeUpgrade] Cannot unlock Chain Lightning: " +
                "turret reference is missing."
            );

            return false;
        }

        turret.UnlockChainLightning();

        Debug.Log(
            "[TurretChargeUpgrade] Chain Lightning unlocked on: " +
            turret.gameObject.name
        );

        return true;
    }
}
