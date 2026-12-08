using System;
using System.Collections.Generic;

// A set of stat bonuses.
//
// Each bonus belongs to a stat name and, optionally, to one ability.
// A bonus stored without an ability applies to the whole unit.
public class StatTable
{
    private readonly struct Key : IEquatable<Key>
    {
        private readonly string stat;
        private readonly AbilitySO ability;

        public Key(string stat, AbilitySO ability)
        {
            this.stat = stat;
            this.ability = ability;
        }

        public bool Equals(Key other)
        {
            return stat == other.stat &&
                   ReferenceEquals(ability, other.ability);
        }

        public override bool Equals(object obj)
        {
            return obj is Key other && Equals(other);
        }

        public override int GetHashCode()
        {
            int statHash = stat != null ? stat.GetHashCode() : 0;

            int abilityHash = ReferenceEquals(ability, null)
                ? 0
                : ability.GetHashCode();

            return (statHash * 397) ^ abilityHash;
        }
    }

    private readonly Dictionary<Key, float> values =
        new Dictionary<Key, float>();

    public void Add(string stat, float amount, AbilitySO ability = null)
    {
        if (string.IsNullOrEmpty(stat))
            return;

        Key key = new Key(stat, ability);

        values.TryGetValue(key, out float current);

        values[key] = current + amount;
    }

    public void Set(string stat, float value, AbilitySO ability = null)
    {
        if (string.IsNullOrEmpty(stat))
            return;

        values[new Key(stat, ability)] = value;
    }

    // Only the bonus stored for exactly this ability
    // (or for the whole unit when ability is null).
    public float GetExact(string stat, AbilitySO ability = null)
    {
        if (string.IsNullOrEmpty(stat))
            return 0f;

        return values.TryGetValue(new Key(stat, ability), out float value)
            ? value
            : 0f;
    }

    // The bonus an ability gets: its own plus the unit-wide one.
    // With no ability, only the unit-wide one.
    public float Get(string stat, AbilitySO ability = null)
    {
        float total = GetExact(stat, ability);

        if (!ReferenceEquals(ability, null))
            total += GetExact(stat, null);

        return total;
    }

    public void Clear()
    {
        values.Clear();
    }
}
