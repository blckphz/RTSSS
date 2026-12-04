
using UnityEngine;

[CreateAssetMenu(
    fileName = "New Damage Resistance Passive",
    menuName = "Passives/Damage Resistance"
)]
public class DMGResistancePassiveSO : PassiveSO
{
    [Header("Resistance")]
    [SerializeField]
    private AbilitySO.DamageType resistedDamageType =
        AbilitySO.DamageType.Physical;

    [SerializeField, Range(0f, 100f)]
    private float resistancePercent = 20f;

    public override int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType)
    {
        if (damageType != resistedDamageType)
            return damage;

        float multiplier = 1f - resistancePercent / 100f;

        return Mathf.Max(
            0,
            Mathf.RoundToInt(damage * multiplier)
        );
    }
}
