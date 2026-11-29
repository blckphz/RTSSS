
using UnityEngine;

public enum UpgradeTarget
{
    Player,
    Turret
}

public enum RingStat
{
    Health,
    Range,
    ChainBounce,
    BounceRange,
    BounceDetection,
    ExplosionSize,

    Ability1Damage,
    Ability1Range,

    Ability2Damage,
    Ability2Range,

    Ability3Damage,
    Ability3Range,

    Ability4Damage,
    Ability4Range
}

[CreateAssetMenu(
    fileName = "NewRingUpgrade",
    menuName = "Upgrades/Ring Upgrade"
)]
public class RingUpgrade : UpgradeSO
{
    [Header("Upgrade Target")]
    [SerializeField]
    private UpgradeTarget target;

    [Header("Ring Bonus")]
    [SerializeField]
    private RingStat stat;

    [SerializeField, Min(1)]
    private int bonusAmount = 1;

    public UpgradeTarget GetTarget()
    {
        return target;
    }

    public RingStat GetStat()
    {
        return stat;
    }

    public int GetBonusAmount()
    {
        return bonusAmount;
    }
}
