using System;

// How this game is being played: alone, two players on one PC, or two
// PCs online (peer-to-peer). Online needs a transport (a network
// package) to be set with SetTransport; until one is, Host and Join
// report that online play isn't available yet.
public static class CoopSession
{
    public enum Mode
    {
        Solo,
        Local,
        OnlineHost,
        OnlineClient
    }

    public static Mode Current { get; private set; } = Mode.Solo;

    public static bool IsOnline => Current == Mode.OnlineHost || Current == Mode.OnlineClient;

    // The join code of the hosted game (online), else empty.
    public static string JoinCode { get; private set; } = "";

    // Status changed (connecting, connected, failed, left): for the lobby UI.
    public static event Action<string> OnStatusChanged;

    private static ICoopTransport transport;

    public static bool HasTransport => transport != null;

    // The network package's adapter registers itself here.
    public static void SetTransport(ICoopTransport newTransport)
    {
        if (transport != null)
            transport.MessageReceived -= Receive;

        transport = newTransport;

        if (transport != null)
            transport.MessageReceived += Receive;
    }

    // A message from the other PC (CoopNet reads these).
    public static event Action<string> OnMessage;

    // Sends a message to the other PC (online only).
    public static void Send(string message)
    {
        if (IsOnline && transport != null)
            transport.Send(message);
    }

    private static void Receive(string message) => OnMessage?.Invoke(message);

    public static void PlaySolo()
    {
        LeaveOnline();
        Current = Mode.Solo;
        LocalPlayers.SetAll();
    }

    public static void PlayLocal()
    {
        LeaveOnline();
        Current = Mode.Local;
        LocalPlayers.SetAll();
    }

    // Player 1 hosts; the join code comes back through the status.
    public static void Host()
    {
        if (transport == null)
        {
            Status("Online needs a network package (not installed yet).");
            return;
        }

        Status("Hosting...");

        transport.Host(code =>
        {
            if (string.IsNullOrEmpty(code))
            {
                Status("Could not host.");
                return;
            }

            Current = Mode.OnlineHost;
            JoinCode = code;
            LocalPlayers.SetOnly(0);
            Status("Hosting. Code: " + code + " - waiting for player 2.");
        });
    }

    // Player 2 joins with the host's code.
    public static void Join(string code)
    {
        if (transport == null)
        {
            Status("Online needs a network package (not installed yet).");
            return;
        }

        code = (code ?? "").Trim().ToUpperInvariant();

        if (code.Length == 0)
        {
            Status("Type the host's code first.");
            return;
        }

        Status("Joining " + code + "...");

        transport.Join(code, joined =>
        {
            if (!joined)
            {
                Status("Could not join " + code + ".");
                return;
            }

            Current = Mode.OnlineClient;
            PeerConnected = true;
            JoinCode = code;
            LocalPlayers.SetOnly(1);
            Status("Joined. You are player 2.");
            OnPeerChanged?.Invoke(true);
        });
    }

    // Host: the other player dropped mid-run. Hosting goes on, so they can
    // rejoin with the same code; until they're back this PC plays both heroes.
    public static bool PeerAway { get; private set; }

    // Online: the other PC is connected right now.
    public static bool PeerConnected { get; private set; }

    public static void HoldForRejoin()
    {
        if (Current != Mode.OnlineHost)
            return;

        PeerAway = true;
        LocalPlayers.SetAll();
        Status("The other player left. You play both heroes until they rejoin with code " + JoinCode + ".");
        RunNotice("PLAYER 2 LEFT");
    }

    // Host: the run went to the returning player; they play their hero again.
    public static void PeerBack()
    {
        if (Current != Mode.OnlineHost)
            return;

        PeerAway = false;
        LocalPlayers.SetOnly(0);
        Status("Player 2 is back.");
    }

    public static void Notify(string text) => Status(text);

    // A short notice for the running game (the turn banner shows it).
    public static event Action<string> OnRunNotice;

    public static void RunNotice(string text) => OnRunNotice?.Invoke(text);

    // The other PC left mid-run: this PC carries on with both heroes, like
    // local co-op on one PC.
    public static void ContinueLocally()
    {
        if (!IsOnline)
            return;

        PeerAway = false;
        PeerConnected = false;

        transport?.Leave();
        Current = Mode.Local;
        JoinCode = "";
        LocalPlayers.SetAll();
        Status("The other player left. You now play both heroes.");
        RunNotice(Current == Mode.Local ? "HOST LEFT" : "PLAYER LEFT");
    }

    public static void LeaveOnline()
    {
        PeerAway = false;
        PeerConnected = false;

        if (!IsOnline)
            return;

        transport?.Leave();
        Current = Mode.Solo;
        JoinCode = "";
        LocalPlayers.SetAll();
        Status("Left the online game.");
    }

    // The other player connected or dropped (called by the transport).
    public static void PeerChanged(bool connected)
    {
        PeerConnected = connected;
        Status(connected ? "Player 2 connected." : "The other player left.");
        OnPeerChanged?.Invoke(connected);
    }

    // The two PCs are now connected (true) or not (false): e.g. to send
    // the current class picks to the PC that just came in.
    public static event Action<bool> OnPeerChanged;

    private static void Status(string text) => OnStatusChanged?.Invoke(text);
}

// What a network package has to provide for online co-op.
public interface ICoopTransport
{
    // Start a game; calls back with its join code (empty = failed).
    void Host(Action<string> onHosted);

    // Join a hosted game; calls back with whether it worked.
    void Join(string code, Action<bool> onJoined);

    void Leave();

    // Reliable and in order. Small text messages (one game action each).
    void Send(string message);

    event Action<string> MessageReceived;
}