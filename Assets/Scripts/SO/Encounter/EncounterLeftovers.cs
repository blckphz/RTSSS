
using System.Collections.Generic;
using UnityEngine;

// Things that abilities leave on the board during a fight (bear traps,
// Huntress drink bottles, ...) and that are not units or encounter
// props. They are registered here so the board can be cleared after a
// level is won and before the next one starts.
public static class EncounterLeftovers
{
    private static readonly List<GameObject> leftovers =
        new List<GameObject>();

    public static void Register(GameObject leftover)
    {
        if (leftover == null || leftovers.Contains(leftover))
            return;

        leftovers.Add(leftover);
    }

    public static void Unregister(GameObject leftover)
    {
        leftovers.Remove(leftover);
    }

    public static void DestroyAll(GridManager gridManager)
    {
        // Copy first: destroying an object can unregister it.
        List<GameObject> toDestroy = new List<GameObject>(leftovers);

        leftovers.Clear();

        for (int i = 0; i < toDestroy.Count; i++)
        {
            GameObject leftover = toDestroy[i];

            if (leftover == null)
                continue;

            if (gridManager != null)
            {
                gridManager.RemoveUnit(leftover);

                UnitTilePin pin = leftover.GetComponent<UnitTilePin>();

                if (pin != null && pin.IsWalkable && pin.HasTile())
                    gridManager.UnregisterWalkableObstacle(pin.GetTile());
            }

            Object.Destroy(leftover);
        }
    }

    // The list is static, so start empty when play mode starts
    // (domain reload may be turned off in the editor).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        leftovers.Clear();
    }
}
