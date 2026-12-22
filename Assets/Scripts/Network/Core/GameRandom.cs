// Gameplay dice: crits, on-hit chances, spawns, the map, reward choices.
//
// Seeded once per run, so two PCs playing online roll the very same
// numbers as long as they make the same calls in the same order. Only
// gameplay goes through here: looks and sounds (pitch, popups, button
// juice) keep using UnityEngine.Random, because they run every frame
// and would make the two games drift apart.
//
// Same ranges as UnityEngine.Random: Range(int, int) excludes max,
// Range(float, float) includes it.
public static class GameRandom
{
    private static uint state = 0x9E3779B9u;

    // The seed this run started with (saved with the run).
    public static int Seed { get; private set; }

    // The exact position in the sequence (saved, so a continued run keeps
    // rolling the same numbers).
    public static uint State
    {
        get => state;
        set => state = value == 0 ? 0x9E3779B9u : value;
    }

    public static void InitState(int seed)
    {
        Seed = seed;
        State = (uint)seed ^ 0x9E3779B9u;

        // Warm up so close seeds don't start alike.
        for (int i = 0; i < 4; i++)
            Next();
    }

    // A new seed for a new run.
    public static int NewSeed() =>
        System.Environment.TickCount ^ (int)System.DateTime.Now.Ticks;

    private static uint Next()
    {
        // xorshift32
        uint x = state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        state = x;
        return x;
    }

    // 0 to 1 inclusive, like UnityEngine.Random.value.
    public static float Value => Next() / (float)uint.MaxValue;

    public static int Range(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
            return minInclusive;

        return minInclusive + (int)(Next() % (uint)(maxExclusive - minInclusive));
    }

    public static float Range(float minInclusive, float maxInclusive)
    {
        return minInclusive + (maxInclusive - minInclusive) * Value;
    }
}