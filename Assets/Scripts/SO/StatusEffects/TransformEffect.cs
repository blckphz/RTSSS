using UnityEngine;

// Transformed: the unit turns into another unit type while the effect
// lasts: the form's abilities, max health, passives, move range and look.
// It stays the same unit: same team, still the player if it was the
// player (health is saved as the hero's, at the same percentage).
//
// Shows in the status list with the rounds left, like any status effect.
// When it runs out or is removed the unit turns back.
//
// Apply it with the Transform ability, or from anything else:
//     StatusEffectManager.Apply(target, transformEffect, rounds, user);
[CreateAssetMenu(
    fileName = "Transformed",
    menuName = "Status Effects/Transform"
)]
public class TransformEffect : StatusEffectSO
{
    [Header("Transform")]

    [Tooltip("The unit type to turn into: its abilities, max health, passives, move range and look are used.")]
    [SerializeField]
    private CharacterSO transformInto;

    [Tooltip("The unit's extra max health from upgrades also counts for the form.")]
    [SerializeField]
    private bool keepMaxHealthUpgrades = true;

    [Header("Effects")]

    [Tooltip("Spawned on the unit when it transforms and when it turns back.")]
    [SerializeField]
    private GameObject transformVfx;

    [SerializeField, Min(0f)]
    private float transformVfxLifetime = 2f;

    public CharacterSO GetTransformInto() => transformInto;
    public bool KeepsMaxHealthUpgrades() => keepMaxHealthUpgrades;
    public GameObject GetTransformVfx() => transformVfx;
    public float GetTransformVfxLifetime() => transformVfxLifetime;

    public override void OnApplied(AttackUnit owner, GameObject source)
    {
        if (owner == null || transformInto == null)
            return;

        UnitTransformState state = owner.GetComponent<UnitTransformState>();

        if (state == null)
            state = owner.gameObject.AddComponent<UnitTransformState>();

        state.RequestTransform(this);
    }

    public override void OnRemoved(AttackUnit owner)
    {
        if (owner == null)
            return;

        UnitTransformState state = owner.GetComponent<UnitTransformState>();

        if (state != null)
            state.Revert();
    }
}
