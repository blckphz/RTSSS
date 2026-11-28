using UnityEngine;

public class UpgradeableCombatUnit : MonoBehaviour
{
    private HealthManager healthManager;

    [Header("Runtime Upgrade Bonuses")]
    [SerializeField] private int bonusHealth;
    [SerializeField] private int bonusDamage;
    [SerializeField] private int bonusRange;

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
        {
            UpdateManager.Instance.UnregisterCombatUnit(this);
        }
    }

    // =====================================================
    // FIND HEALTH MANAGER
    // =====================================================

    private void FindHealthManager()
    {
        healthManager = GetComponent<HealthManager>();

        if (healthManager == null)
        {
            healthManager =
                GetComponentInChildren<HealthManager>(true);
        }

        if (healthManager == null)
        {
            healthManager =
                GetComponentInParent<HealthManager>();
        }
    }

    // =====================================================
    // APPLY UPGRADE
    // =====================================================

    public void ApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return;

        if (!(upgrade is RingUpgrade))
            return;

        RingUpgrade ring = (RingUpgrade)upgrade;

        int amount = ring.GetBonusAmount();

        switch (ring.GetStat())
        {
            case RingStat.Health:

                bonusHealth += amount;

                if (healthManager == null)
                    FindHealthManager();

                if (healthManager != null)
                {
                    healthManager.AddMaxHealth(amount);
                }
                else
                {
                    Debug.LogWarning(
                        "[RING WARNING] No HealthManager found on " +
                        gameObject.name
                    );
                }

                break;


            case RingStat.Range:

                bonusRange += amount;

                break;
        }
<<<<<<< HEAD
=======

        Debug.Log(
            "[TURRET RING APPLIED] " +
            gameObject.name +
            " | Stat: " + ring.GetStat() +
            " | Bonus: +" + amount
        );
>>>>>>> NewMain
    }

    // =====================================================
    // CAN APPLY UPGRADE
    // =====================================================

    public bool CanApplyUpgrade(UpgradeSO upgrade)
    {
        if (upgrade == null)
            return false;

        if (!(upgrade is RingUpgrade))
            return false;

        RingUpgrade ring = (RingUpgrade)upgrade;

        if (ring.GetTarget() != UpgradeTarget.Turret)
            return false;

        return true;
    }

    // =====================================================
    // GET BONUS VALUES
    // =====================================================

    public int GetBonusHealth()
    {
        return bonusHealth;
    }

    public int GetBonusDamage()
    {
        return bonusDamage;
    }

    public int GetBonusRange()
    {
        return bonusRange;
    }

    // =====================================================
    // REGISTER COMBAT UNIT
    // =====================================================

    public void RegisterAsRingUpgradeTarget()
    {
        if (UpdateManager.Instance == null)
        {
            Debug.LogWarning(
                "[RING WARNING] UpdateManager not found."
            );

            return;
        }

        UpdateManager.Instance.RegisterCombatUnit(this);
    }

    // =====================================================
    // COMPATIBILITY
    // =====================================================

    public void RegisterAsFortressTarget()
    {
        RegisterAsRingUpgradeTarget();
    }
<<<<<<< HEAD


    // =====================================================
    // EFFECTIVE DAMAGE
    // =====================================================

    public int GetEffectiveDamage(AbilitySO ability)
    {
        if (ability == null)
            return 0;

        return Mathf.Max(0, ability.GetDamage() + bonusDamage);
    }

    // =====================================================
    // EFFECTIVE RANGE
    // =====================================================

    public int GetEffectiveRange(AbilitySO ability)
    {
        if (ability == null)
            return 1;

        return Mathf.Max(1, ability.GetRange() + bonusRange);
    }

}
=======
}
>>>>>>> NewMain
