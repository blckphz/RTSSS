
using UnityEngine;

// Poison, bleed, burn: damage every time the player presses Next Round.
[CreateAssetMenu(
    fileName = "NewDamageOverTime",
    menuName = "Status Effects/Damage Over Time"
)]
public class DamageOverTimeEffect : StatusEffectSO
{
    [Header("Damage Over Time")]
    [SerializeField, Min(1)]
    private int damagePerStack = 5;

    [SerializeField]
    private AbilitySO.DamageType damageType =
        AbilitySO.DamageType.Special;

    [SerializeField]
    private AbilitySO.AttackType attackType;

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

        health.TakeDamage(
            damagePerStack * Mathf.Max(1, stacks),
            damageType,
            attackType,
            source
        );
    }
}
