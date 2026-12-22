using UnityEngine;

// While the unit stands on a water tile it takes less damage, and at the
// end of every round it heals a share of its max health.
[CreateAssetMenu(
    fileName = "New Water Affinity Passive",
    menuName = "Passives/Water Affinity"
)]
public class WaterAffinityPassive : PassiveSO
{
    [Header("Water Affinity")]

    [SerializeField, Range(0f, 100f)]
    private float waterDamageReductionPercent = 30f;

    [SerializeField, Range(0f, 100f)]
    private float waterHealingPercentPerRound = 5f;

    public override string GetTooltipDetails()
    {
        return
            "<color=#55BFFF>On water: " +
            $"-{waterDamageReductionPercent:0.#}% damage taken, " +
            $"heals {waterHealingPercentPerRound:0.#}% max HP each round</color>";
    }

    public override int ModifyIncomingDamage(
        AttackUnit owner,
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType)
    {
        if (damage <= 0 || !IsOnWater(owner))
            return damage;

        float multiplier =
            1f - Mathf.Clamp01(waterDamageReductionPercent / 100f);

        return Mathf.Max(0, Mathf.RoundToInt(damage * multiplier));
    }

    public override void OnRoundEnd(AttackUnit owner)
    {
        if (!IsOnWater(owner))
            return;

        HealthManager health = owner.GetComponent<HealthManager>();

        if (health == null || !health.IsAlive())
            return;

        int amount = Mathf.RoundToInt(
            health.GetMaxHealth() * (waterHealingPercentPerRound / 100f)
        );

        if (amount > 0)
            health.Heal(amount);
    }

    // Kept for older callers; the check itself lives on TideManager / TerrainManager.
    public static bool IsOnWater(AttackUnit unit)
    {
        return TideManager.IsUnitInWater(unit);
    }
}
