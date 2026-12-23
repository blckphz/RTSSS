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

    // Host or Join was pressed and hasn't answered yet.
    public static bool Connecting { get; private set; }

    // Goes up with every Host, Join and leave: an answer to an older
    // attempt (the player picked another mode meanwhile) is dropped.
    private static int attempt;

    // Online: the host may start once player 2 is in.
    public static bool CanStartOnline => Current == Mode.OnlineHost && PeerConnected;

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

        int mine = ++attempt;
        Connecting = true;
        Status("Creating your game...");

        transport.Host(code =>
        {
            if (mine != attempt)
            {
                DropLateAnswer();
                return;
            }

            Connecting = false;

            if (string.IsNullOrEmpty(code))
            {
                Status("Could not host.");
                return;
            }

            Current = Mode.OnlineHost;
            JoinCode = code;
            LocalPlayers.SetOnly(0);
            Status("Give the code to your friend. Battle unlocks when they join.");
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

        int mine = ++attempt;
        Connecting = true;
        Status("Joining " + code + "...");

        transport.Join(code, joined =>
        {
            if (mine != attempt)
            {
                DropLateAnswer();
                return;
            }

            Connecting = false;

            if (!joined)
            {
                Status("Could not join " + code + ".");
                return;
            }

            Current = Mode.OnlineClient;
            PeerConnected = true;
            JoinCode = code;
            LocalPlayers.SetOnly(1);
            Status("You're in. The host starts the battle.");
            OnPeerChanged?.Invoke(true);
        });
    }

    // Closes the connection a dropped attempt made, unless a newer attempt
    // or game is using the transport.
    private static void DropLateAnswer()
    {
        if (!Connecting && !IsOnline)
            transport?.Leave();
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
        attempt++;
        Connecting = false;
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
        Status(!connected ? "The other player left. Battle unlocks when someone joins."
            : Current == Mode.OnlineHost ? "Player 2 is in. Press Battle to start."
            : "Connected.");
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