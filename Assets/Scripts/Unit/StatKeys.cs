// Names of the stats that upgrades, status effects and buffs can change.
//
// A stat is just a string, so a new class does not have to edit this
// file: it can keep its own constants next to its abilities
// (for example DruidStats.RegrowthHeal = "regrowth_heal") and read them
// with AttackUnit.GetStat or UnitData.GetStat.
//
// The same strings are typed into ring (Stat Bonuses) and StatusEffectSO assets.
public static class StatKeys
{
    // ------------------------------------------------------------
    // Shared stats. The core systems read these for every unit.
    // ------------------------------------------------------------

    // Added to the unit's max health when it spawns.
    public const string MaxHealth = "max_health";

    // Added to the damage of an ability (or of all abilities).
    public const string Damage = "damage";

    // Added to the range of an ability (or of all abilities), in tiles.
    public const string Range = "range";

    // Added to the unit's move range, in tiles.
    public const string MoveRange = "move_range";

    // Added to an ability's critical chance, in percent (0-100).
    public const string CritChance = "crit_chance";

    // Added to an ability's critical damage bonus, in percent.
    public const string CritDamage = "crit_damage";

    // Extra targets a piercing projectile (an arrow) passes through.
    public const string Pierce = "pierce";

    // Extra rounds a brain control lasts.
    public const string ControlRounds = "control_rounds";

    // ------------------------------------------------------------
    // Rustymancer stats. Only Rusty's abilities read these.
    // ------------------------------------------------------------

    // Extra chain lightning jumps.
    public const string Jumps = "jumps";

    // Extra chain lightning bounce detection range, in tiles.
    public const string BounceRange = "bounce_range";

    // Extra chain lightning stun chance, in percent (0-100).
    public const string StunChancePercent = "stun_chance_percent";

    // Bomb stun artifact: 1 when unlocked, base chance (0-1), duration.
    public const string BombStunUnlocked = "bomb_stun_unlocked";
    public const string BombStunBaseChance = "bomb_stun_base_chance";
    public const string BombStunDuration = "bomb_stun_duration";

    // Extra bomb stun chance from rings (0-1).
    public const string BombStunBonusChance = "bomb_stun_bonus_chance";

    // Added to the blast radius of an explosion, in tiles.
    public const string ExplosionRadius = "explosion_radius";

    // 1 when explosions knock units back.
    public const string ExplosionKnockback = "explosion_knockback";

    // Melee hit on a friendly turret heals it: percent of the turret's
    // max health, and percent of the melee damage.
    public const string MeleeTurretHealPercent = "melee_turret_heal_percent";

    public const string MeleeTurretDamageHealPercent =
        "melee_turret_damage_heal_percent";
}
