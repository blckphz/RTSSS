using UnityEngine;

// Given to the turret by the Tesla Coil artifact. While the turret holds
// Chain Lightning charges it hits harder, its lightning jumps to more
// targets, and melee attackers can get stunned. The turret (turretbehav)
// keeps the charges; this asset holds the numbers.
[CreateAssetMenu(
    fileName = "New Tesla Coil Passive",
    menuName = "Passives/Tesla Coil"
)]
public class TeslaCoilPassive : PassiveSO
{
    [Header("While Charged")]

    [SerializeField]
    private int chargedDamageBonus = 5;

    [SerializeField]
    private int chargedMaxTargetsBonus = 1;

    [Header("Charged Melee Defense")]

    [SerializeField, Range(0f, 100f)]
    private float meleeStunChance = 25f;

    [SerializeField, Min(1)]
    private int meleeStunDuration = 1;

    [SerializeField]
    private StatusEffectSO meleeStunEffect;

    public int GetChargedDamageBonus() => chargedDamageBonus;
    public int GetChargedMaxTargetsBonus() => chargedMaxTargetsBonus;
    public float GetMeleeStunChance() => meleeStunChance;
    public int GetMeleeStunDuration() => Mathf.Max(1, meleeStunDuration);
    public StatusEffectSO GetMeleeStunEffect() => meleeStunEffect;

    public override string GetTooltipDetails()
    {
        string text =
            $"<color=#55BFFF>While charged: +{chargedDamageBonus} damage, " +
            $"lightning hits +{chargedMaxTargetsBonus} target";

        if (meleeStunEffect != null && meleeStunChance > 0f)
        {
            text +=
                $", {meleeStunChance:0.#}% chance to stun melee attackers " +
                $"for {GetMeleeStunDuration()} round" +
                (GetMeleeStunDuration() == 1 ? "" : "s");
        }

        return text + "</color>";
    }
}
