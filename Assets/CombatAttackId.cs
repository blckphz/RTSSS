using System.Collections.Generic;

public static class CombatAttackId
{
    private static long nextId = 0;

    private static readonly HashSet<long> activeIds =
        new HashSet<long>();

    public static long Create()
    {
        nextId++;

        if (nextId <= 0)
            nextId = 1;

        return nextId;
    }

    public static void Register(long id)
    {
        if (id == 0)
            return;

        activeIds.Add(id);
    }

    public static void Unregister(long id)
    {
        if (id == 0)
            return;

        activeIds.Remove(id);
    }

    public static bool IsActive(long id)
    {
        return id != 0 && activeIds.Contains(id);
    }
}