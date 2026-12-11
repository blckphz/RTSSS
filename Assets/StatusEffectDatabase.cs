
using UnityEngine;

public class StatusEffectDatabase : MonoBehaviour
{
    [SerializeField] private StunEffect stunEffect;

    private void Awake()
    {
        StatusEffectManager.SetStunEffect(stunEffect);
    }
}
