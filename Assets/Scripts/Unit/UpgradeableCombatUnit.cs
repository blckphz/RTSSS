
using UnityEngine;

public class UpgradeableCombatUnit : MonoBehaviour
{
    [Header("Runtime Ring Bonuses")]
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

    public bool CanApplyUpgrade(UpgradeSO upgrade)
    {
        if (!(upgrade is RingUpgrade ring))
            return false;

        return ring.GetTarget() == UpgradeTarget.Turret &&
               ring.GetStat() != RingStat.ChainBounce;
    }

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (!CanApplyUpgrade(upgrade))
            return;

        RingUpgrade ring = (RingUpgrade)upgrade;
        int amount = ring.GetBonusAmount();

        switch (ring.GetStat())
        {
            case RingStat.Health:
                bonusHealth += amount;

                FindHealthManager();

                if (healthManager != null)
                    healthManager.AddMaxHealth(amount);

                break;

            case RingStat.Range:
                bonusRange += amount;
                break;
        }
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
