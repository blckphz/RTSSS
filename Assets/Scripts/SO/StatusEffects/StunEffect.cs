
using UnityEngine;

// Stun prevents a unit from acting.
// Duration and stacking are handled by StatusEffectManager.
[CreateAssetMenu(
    fileName = "Stun",
    menuName = "Status Effects/Stun"
)]
public class StunEffect : StatusEffectSO
{
}
