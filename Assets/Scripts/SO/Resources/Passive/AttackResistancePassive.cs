
using UnityEngine;

[CreateAssetMenu(
    fileName = "New Attack Resistance Passive",
    menuName = "Passives/Attack Resistance"
)]
public class AttackResistancePassive : PassiveSO
{
    [Header("Attack Resistance")]

    [SerializeField]
    private PassiveSO.AttackTypeFilter resistedAttackType =
        PassiveSO.AttackTypeFilter.Any;

    [SerializeField, Range(0f, 100f)]
    private float resistancePercent = 20f;

    public override string GetTooltipDetails()
    {
        string attackTypeText =
            resistedAttackType == PassiveSO.AttackTypeFilter.Any
                ? "All Attacks"
                : resistedAttackType.ToString();

        return
            $"<color=#55BFFF>{attackTypeText} Resistance: " +
            $"{resistancePercent:0.#}%</color>";
    }

    public override int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        if (resistedAttackType == PassiveSO.AttackTypeFilter.Melee)
        {
            if (attackType != AbilitySO.AttackType.Melee)
                return damage;
        }
        else if (resistedAttackType == PassiveSO.AttackTypeFilter.Ranged)
        {
            if (attackType != AbilitySO.AttackType.Ranged)
                return damage;
        }

        float multiplier = 1f - resistancePercent / 100f;

        return Mathf.Max(
            0,
            Mathf.RoundToInt(damage * multiplier)
        );
    }
}
