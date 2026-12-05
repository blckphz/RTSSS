using UnityEngine;

public abstract class PassiveSO : ScriptableObject
{
    [Header("Passive")]
    [SerializeField] private string passiveName;
    [SerializeField] private Sprite passiveIcon;

    [TextArea]
    [SerializeField] private string description;

    public string GetPassiveName() => passiveName;
    public Sprite GetPassiveIcon() => passiveIcon;
    public string GetDescription() => description;

    public virtual string GetTooltipDetails()
    {
        return string.Empty;
    }

    public abstract int ModifyIncomingDamage(
        int damage,
        AbilitySO.DamageType damageType
    );
}