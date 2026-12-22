using System.Collections.Generic;
using UnityEngine;

// Co-op: while one player's attack plays out, the other player can't
// attack. Like the board rotate lock (BoardViewController): the window
// stays open while a melee woosh is playing or a projectile that attack
// launched (arrows, bombs, chain lightning, drinks) is still alive,
// plus a short MinDuration so the frame before the woosh or projectile
// appears is covered. Alone it never blocks anything.
public static class AttackWindow
{
    // Shortest window, for attacks with nothing in flight.
    public static float MinDuration = 0.2f;

    // Things launched this long after the attack still belong to it (the
    // attack animation may fire the projectile a moment later).
    private const float LaunchGrace = 2f;

    private static int owner = -1;
    private static int lastOwner = -1;
    private static float openUntil;
    private static float beganAt = -100f;
    private static readonly HashSet<Object> inFlight = new HashSet<Object>();

    private static bool IsCoop =>
        GameSession.Instance != null && GameSession.Instance.IsCoop;

    // A player's unit just used an ability.
    public static void Begin(int player)
    {
        if (!IsCoop)
            return;

        if (owner != player)
            inFlight.Clear();

        owner = player;
        lastOwner = player;
        beganAt = Time.time;
        openUntil = Time.time + MinDuration;
    }

    // The attack didn't happen after all.
    public static void Cancel(int player)
    {
        if (owner == player && inFlight.Count == 0)
        {
            owner = -1;
            lastOwner = -1;
        }
    }

    // Something launched by the attack (a projectile's OnEnable). Only
    // counts while a player's window is open.
    public static void Hold(Object thing)
    {
        if (thing == null || !IsCoop || lastOwner < 0 || Time.time - beganAt > LaunchGrace)
            return;

        owner = lastOwner;
        inFlight.Add(thing);
    }

    // It landed or was destroyed (OnDisable).
    public static void Release(Object thing)
    {
        if (thing != null)
            inFlight.Remove(thing);
    }

    // True while another player's attack is still playing out.
    // Online, the joining PC doesn't judge the host's actions: the host
    // already let them through.
    public static bool BlocksPlayer(int player) =>
        IsCoop && !(CoopNet.Replaying && CoopSession.IsOnline && !CoopNet.IsHost) && IsOpen() && owner != player;

    // Any player's attack still playing out (online: actions wait for it).
    public static bool IsBusy => IsCoop && IsOpen();

    private static bool IsOpen()
    {
        if (owner < 0)
            return false;

        inFlight.RemoveWhere(thing => thing == null);

        if (Time.time < openUntil || inFlight.Count > 0)
            return true;

        // Same checks as the board rotate lock: a woosh or an arrow.
        if (ArrowProjectile.IsAnyProjectileAlive ||
            (BoardViewController.Instance != null && BoardViewController.Instance.IsMeleeActive()))
            return true;

        owner = -1;
        return false;
    }

    // New fight or scene: nothing in flight.
    public static void Clear()
    {
        owner = -1;
        lastOwner = -1;
        inFlight.Clear();
    }
}