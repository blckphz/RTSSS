using System;
using UnityEngine;

// One line of a ring's Stat Bonuses list (see RingUpgrade).
//
// Who a stat bonus applies to.
public enum StatModifierTarget
{
    // The character flagged "Is Player Character".
    Hero,

    // Friendly units that are not the hero: pets, turrets, summons.
    Companions,

    // The hero and the companions.
    AllFriendly
}

// Which of a unit's abilities a stat bonus applies to. Rings are shared
// by every class, so they name a slot, never one class's ability.
public enum StatModifierAbility
{
    // The whole unit and every ability.
    All,

    Ability1,
    Ability2,
    Ability3,
    Ability4
}

[Serializable]
public class StatModifier
{
    [Tooltip("Which units get this bonus.")]
    public StatModifierTarget appliesTo = StatModifierTarget.Hero;

    [Tooltip(
        "Optional. When filled, only these characters get the bonus " +
        "(for example only the Sentry, or only one summon).")]
    public CharacterSO[] onlyTheseCharacters;

    [Tooltip(
        "All = the whole unit and every ability. Ability 1-4 = only the " +
        "ability in that slot, whichever class is being played.")]
    public StatModifierAbility abilitySlot = StatModifierAbility.All;

    [Tooltip(
        "Stat name, for example damage, range, max_health, move_range, " +
        "crit_chance. See StatKeys.cs for the built-in names; a class " +
        "can read any name of its own.")]
    public string stat = StatKeys.Damage;

    public float amount = 1f;

    public bool AppliesTo(CharacterSO character)
    {
        if (character == null)
            return false;

        bool friendly =
            character.isPlayerCharacter ||
            character.team == Team.Player ||
            character.team == Team.Ally;

        if (!friendly)
            return false;

        switch (appliesTo)
        {
            case StatModifierTarget.Hero:
                if (!character.isPlayerCharacter)
                    return false;
                break;

            case StatModifierTarget.Companions:
                if (character.isPlayerCharacter)
                    return false;
                break;
        }

        if (onlyTheseCharacters == null ||
            onlyTheseCharacters.Length == 0)
            return true;

        for (int i = 0; i < onlyTheseCharacters.Length; i++)
        {
            if (onlyTheseCharacters[i] == character)
                return true;
        }

        return false;
    }

    // "All" applies to every ability and to unit-wide stats. A slot
    // applies only to the ability sitting in that slot.
    public bool AppliesToAbility(AbilitySO queriedAbility)
    {
        if (abilitySlot == StatModifierAbility.All)
            return true;

        if (queriedAbility == null)
            return false;

        switch (queriedAbility.GetAbilitySlot())
        {
            case AbilitySO.AbilitySlot.Ability1:
                return abilitySlot == StatModifierAbility.Ability1;

            case AbilitySO.AbilitySlot.Ability2:
                return abilitySlot == StatModifierAbility.Ability2;

            case AbilitySO.AbilitySlot.Ability3:
                return abilitySlot == StatModifierAbility.Ability3;

            case AbilitySO.AbilitySlot.Ability4:
                return abilitySlot == StatModifierAbility.Ability4;

            default:
                return false;
        }
    }
}
