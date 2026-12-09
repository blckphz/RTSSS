using UnityEngine;

// Marks a unit as the stronger version of its Character.
//
// The EncounterSpawner adds it when an enemy entry in an encounter has
// "Stronger Version" ticked. The numbers come from the "Stronger
// Version" section of the Character asset, so one asset and one prefab
// cover both versions of an enemy.
public class StrongerVersion : MonoBehaviour, IStatBonusSource
{
    private float damageMultiplier = 1f;
    private int moveRangeBonus;
    private string namePrefix;

    // ============================================================
    // APPLY
    // ============================================================

    public static StrongerVersion Apply(GameObject unit, CharacterSO character)
    {
        if (unit == null || character == null)
            return null;

        StrongerVersion stronger = unit.GetComponent<StrongerVersion>();

        if (stronger == null)
            stronger = unit.AddComponent<StrongerVersion>();

        stronger.damageMultiplier =
            Mathf.Max(1f, character.strongerDamageMultiplier);

        stronger.moveRangeBonus =
            Mathf.Max(0, character.strongerMoveRangeBonus);

        stronger.namePrefix = character.strongerNamePrefix;

        // Health: scale what the unit spawned with and fill it up.
        HealthManager health = unit.GetComponent<HealthManager>();

        if (health != null)
        {
            int newMaxHealth = Mathf.Max(1, Mathf.RoundToInt(
                health.GetMaxHealth() *
                Mathf.Max(1f, character.strongerHealthMultiplier)));

            health.SetMaxHealth(newMaxHealth);
            health.SetHealth(newMaxHealth);
        }

        // Optional colour so the two versions can be told apart.
        if (character.strongerTint != Color.white)
        {
            SpriteRenderer sprite = unit.GetComponent<SpriteRenderer>();

            if (sprite == null)
                sprite = unit.GetComponentInChildren<SpriteRenderer>();

            if (sprite != null)
                sprite.color *= character.strongerTint;
        }

        // The unit may already have looked up its stat sources.
        AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

        if (attackUnit != null)
            attackUnit.RefreshStatBonusSources();

        return stronger;
    }

    // ============================================================
    // STATS
    // ============================================================

    // IStatBonusSource: read by AttackUnit together with rings and
    // status effects.
    public float GetStatBonus(string stat, AbilitySO ability)
    {
        if (stat == StatKeys.Damage && ability != null)
        {
            return Mathf.Round(
                ability.GetDamage() * (damageMultiplier - 1f));
        }

        if (stat == StatKeys.MoveRange)
            return moveRangeBonus;

        return 0f;
    }

    // ============================================================
    // NAME
    // ============================================================

    // "Skeleton" becomes "Elite Skeleton" for a stronger unit.
    public static string GetDisplayName(Component unit, string baseName)
    {
        if (unit == null)
            return baseName;

        StrongerVersion stronger = unit.GetComponent<StrongerVersion>();

        if (stronger == null ||
            string.IsNullOrWhiteSpace(stronger.namePrefix))
        {
            return baseName;
        }

        return stronger.namePrefix.Trim() + " " + baseName;
    }
}
