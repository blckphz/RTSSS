using System.Collections;
using System.Collections.Generic;

// Something the map does on its own turn, between the player and the
// enemy turn (the tide, later hazards, lava, storms...).
//
// Register in OnEnable / unregister in OnDisable. When at least one
// registered step wants a turn this round, the RoundManager shows the
// ENVIRONMENT TURN banner and runs every step that wants one, in order.
public interface IEnvironmentTurn
{
    // True when this step has something to do this round.
    bool WantsEnvironmentTurn();

    // Does it (animations included). The enemy turn waits for it.
    IEnumerator RunEnvironmentTurn();
}

public static class EnvironmentTurn
{
    private static readonly List<IEnvironmentTurn> steps = new List<IEnvironmentTurn>();

    public static IReadOnlyList<IEnvironmentTurn> Steps => steps;

    public static void Register(IEnvironmentTurn step)
    {
        if (step != null && !steps.Contains(step))
            steps.Add(step);
    }

    public static void Unregister(IEnvironmentTurn step)
    {
        steps.Remove(step);
    }

    public static bool AnyWantsTurn()
    {
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i] != null && steps[i].WantsEnvironmentTurn())
                return true;
        }

        return false;
    }
}