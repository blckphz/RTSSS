// Which players this machine may act for.
//
// Local co-op on one PC controls both players (the default). A
// peer-to-peer game sets only its own player with SetOnly, so the other
// player's cards, units and reward picks can't be used from here; their
// actions arrive over the network instead.
public static class LocalPlayers
{
    private static int mask = ~0;

    public static bool CanControl(int player) =>
        player < 0 || player >= 31 || (mask & (1 << player)) != 0;

    // Every player on this machine (solo, local co-op).
    public static void SetAll() => mask = ~0;

    // Only this player on this machine (peer-to-peer).
    public static void SetOnly(int player) => mask = 1 << player;
}