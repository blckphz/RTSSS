
using UnityEngine;

[CreateAssetMenu(
    fileName = "New Damage Resistance Passive",
    menuName = "Passives/Damage Resistance"
)]
public class DMGResistancePassiveSO : PassiveSO
{
    [Header("Damage Resistance")]

    [SerializeField]
    private AbilitySO.DamageType resistedDamageType =
        AbilitySO.DamageType.Physical;

    [SerializeField, Range(0f, 100f)]
    private float resistancePercent = 20f;

    public override string GetTooltipDetails()
    {
        return
            $"<color=#55BFFF>{resistedDamageType} Resistance: " +
            $"{resistancePercent:0.#}%</color>";
    }

    public override int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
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
