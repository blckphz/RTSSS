
using UnityEngine;

[CreateAssetMenu(
    fileName = "EngineerMeleeTurretHealUpgrade",
    menuName = "Upgrades/Artifacts/Rusty/Engineer Melee Turret Heal"
)]
public class EngineerMeleeTurretHealUpgrade : UpgradeSO
{
    [Header("Turret Max HP Healing Bonus")]
    [SerializeField, Min(0f)]
    private float bonusHealPercentage = 5f;

    [Header("Melee Damage Healing Bonus")]
    [SerializeField, Min(0f)]
    private float meleeDamageHealPercentage = 50f;

    public float GetBonusHealPercentage()
    {
        return Mathf.Max(0f, bonusHealPercentage);
    }

    public float GetMeleeDamageHealPercentage()
    {
        return Mathf.Max(0f, meleeDamageHealPercentage);
    }

    public override void ApplyToUnit(UnitData unit)
    {
        if (unit == null)
            return;

        unit.SetMeleeTurretHealPercentage(GetBonusHealPercentage());
        unit.SetMeleeTurretDamageHealPercentage(GetMeleeDamageHealPercentage());
    }
}
