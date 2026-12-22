using UnityEngine;

// Regeneration: heals every time the player presses Next Round.
// Used by the On Water status (Water terrain) but works on its own too.
[CreateAssetMenu(
    fileName = "NewHealOverTime",
    menuName = "Status Effects/Heal Over Time"
)]
public class HealOverTimeEffect : StatusEffectSO
{
    [Header("Heal Over Time")]
    [Tooltip("Share of max health healed each round, per stack.")]
    [SerializeField, Range(0f, 100f)]
    private float healPercentOfMaxHealth = 5f;

    [Tooltip("Flat health healed each round, per stack (added to the percent).")]
    [SerializeField, Min(0)]
    private int flatHeal = 0;

    public override void OnRoundStart(
        AttackUnit owner,
        int stacks,
        GameObject source)
    {
        if (owner == null)
            return;

        HealthManager health = owner.GetHealthManager();

        if (health == null || health.IsDead())
            return;

        int perStack =
            Mathf.RoundToInt(health.GetMaxHealth() * healPercentOfMaxHealth / 100f) +
            flatHeal;

        int amount = perStack * Mathf.Max(1, stacks);

        if (amount > 0)
            health.Heal(amount);
    }
}
