
using UnityEngine;

public class UpgradeableCombatUnit : MonoBehaviour
{
    // Fixed bonuses for this prefab. Ring bonuses no longer live here:
    // they come from the stat system (see RingUpgrade, AttackUnit.GetStat).
    [Header("Prefab Bonuses")]
    [SerializeField] private int bonusHealth;
    [SerializeField] private int bonusDamage;
    [SerializeField] private int bonusRange;

    private HealthManager healthManager;

    private void Awake()
    {
        FindHealthManager();
    }

    private void Start()
    {
        RegisterAsRingUpgradeTarget();
    }

    private void OnDestroy()
    {
        if (UpdateManager.Instance != null)
            UpdateManager.Instance.UnregisterCombatUnit(this);
    }

    private void FindHealthManager()
    {
        if (healthManager != null)
            return;

        healthManager = GetComponent<HealthManager>();

        if (healthManager == null)
            healthManager = GetComponentInChildren<HealthManager>(true);

        if (healthManager == null)
            healthManager = GetComponentInParent<HealthManager>();
    }

    public int GetEffectiveDamage(int baseDamage)
    {
        return Mathf.Max(0, baseDamage + bonusDamage);
    }

    public int GetEffectiveDamage(AbilitySO ability)
    {
        return ability == null
            ? Mathf.Max(0, bonusDamage)
            : GetEffectiveDamage(ability.GetDamage());
    }

    public int GetEffectiveRange(int baseRange)
    {
        return Mathf.Max(1, baseRange + bonusRange);
    }

    public int GetEffectiveRange(AbilitySO ability)
    {
        return ability == null
            ? GetEffectiveRange(0)
            : GetEffectiveRange(ability.GetRange());
    }

    public int GetBonusHealth() => bonusHealth;
    public int GetBonusDamage() => bonusDamage;
    public int GetBonusRange() => bonusRange;

    public void RegisterAsRingUpgradeTarget()
    {
        if (UpdateManager.Instance != null)
            UpdateManager.Instance.RegisterCombatUnit(this);
    }

    public void RegisterAsFortressTarget()
    {
        RegisterAsRingUpgradeTarget();
    }
}
