using UnityEngine;

// Poison, bleed, burn: damage every time the player presses Next Round.
[CreateAssetMenu(
    fileName = "NewDamageOverTime",
    menuName = "Status Effects/Damage Over Time"
)]
public class DamageOverTimeEffect : StatusEffectSO
{
    [Header("Damage Over Time")]
    [SerializeField, Min(1)] private int damagePerStack = 5;

    [SerializeField]
    private AbilitySO.DamageType damageType = AbilitySO.DamageType.Special;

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

        // The source is passed on so the unit that applied the effect
        // gets credit for the damage and the kill.
        health.TakeDamage(
            damagePerStack * Mathf.Max(1, stacks),
            damageType,
            source
        );
    }
}
