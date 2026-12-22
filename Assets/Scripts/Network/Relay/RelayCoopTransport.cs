using System;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.LowLevel;

// Online co-op over Unity Relay (Multiplayer Services) and Unity
// Transport: the host gets a join code, the other PC joins with it. No
// port forwarding; the relay passes the messages.
//
// Registers itself with CoopSession when the game starts, and runs from
// the player loop: no GameObject, nothing in the scene.
//
// Needs the project linked to a Unity Cloud project (Edit > Project
// Settings > Services). Signs in anonymously.
public sealed class RelayCoopTransport : ICoopTransport
{
    private const string ConnectionType = "dtls";

    private static RelayCoopTransport instance;

    private NetworkDriver driver;
    private NetworkPipeline pipeline;
    private NetworkConnection connection;
    private bool isHost;
    private Action<bool> pendingJoin;

    public event Action<string> MessageReceived;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
    private static void Register()
    {
        instance?.Leave();
        instance = new RelayCoopTransport();
        CoopSession.SetTransport(instance);
        AddToPlayerLoop();
        Application.quitting += () => instance?.Leave();
    }

    // ------------------------------------------------------------
    // Host / Join / Leave
    // ------------------------------------------------------------

    public async void Host(Action<string> onHosted)
    {
        try
        {
            await SignIn();
            Leave();

            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(1);
            string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

            RelayServerEndpoint endpoint = PickEndpoint(allocation.ServerEndpoints);

            RelayServerData data = new RelayServerData(
                endpoint.Host,
                (ushort)endpoint.Port,
                allocation.AllocationIdBytes,
                allocation.ConnectionData,
                allocation.ConnectionData,
                allocation.Key,
                endpoint.Secure);

            if (!StartDriver(ref data))
            {
                onHosted?.Invoke(null);
                return;
            }

            isHost = true;

            if (driver.Listen() != 0)
            {
                Leave();
                onHosted?.Invoke(null);
                return;
            }

            onHosted?.Invoke(code);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            onHosted?.Invoke(null);
        }
    }

    public async void Join(string code, Action<bool> onJoined)
    {
        try
        {
            await SignIn();
            Leave();

            JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);
            RelayServerEndpoint endpoint = PickEndpoint(allocation.ServerEndpoints);

            RelayServerData data = new RelayServerData(
                endpoint.Host,
                (ushort)endpoint.Port,
                allocation.AllocationIdBytes,
                allocation.ConnectionData,
                allocation.HostConnectionData,
                allocation.Key,
                endpoint.Secure);

            if (!StartDriver(ref data))
            {
                onJoined?.Invoke(false);
                return;
            }

            isHost = false;
            pendingJoin = onJoined;
            connection = driver.Connect(data.Endpoint);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            onJoined?.Invoke(false);
        }
    }

    public void Leave()
    {
        if (driver.IsCreated)
        {
            if (connection.IsCreated)
                driver.Disconnect(connection);

            driver.ScheduleUpdate().Complete();
            driver.Dispose();
        }

        connection = default;
        pendingJoin = null;
        isHost = false;
        outbox.Clear();
    }

    // Messages wait here when the reliable pipe is full (many actions in
    // one frame) and go out next frame, still in order: a lost action
    // would make the two games differ.
    private readonly Queue<string> outbox = new Queue<string>();

    public void Send(string message)
    {
        if (!driver.IsCreated || !connection.IsCreated || string.IsNullOrEmpty(message))
            return;

        outbox.Enqueue(message);
        Flush();
    }

    private void Flush()
    {
        while (outbox.Count > 0 && driver.IsCreated && connection.IsCreated)
        {
            if (!TrySend(outbox.Peek()))
                return;

            outbox.Dequeue();
        }
    }

    private bool TrySend(string message)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(message);

        if (bytes.Length > MaxMessageBytes)
        {
            Debug.LogWarning("Online co-op: message too long, dropped: " + message);
            return true;
        }

        if (driver.BeginSend(pipeline, connection, out DataStreamWriter writer) != 0)
            return false;

        using (NativeArray<byte> buffer = new NativeArray<byte>(bytes, Allocator.Temp))
        {
            writer.WriteInt(bytes.Length);
            writer.WriteBytes(buffer);
        }

        return driver.EndSend(writer) >= 0;
    }

    // Fits in one packet with room for the relay and pipeline headers.
    private const int MaxMessageBytes = 1000;

    // ------------------------------------------------------------
    // Running
    // ------------------------------------------------------------

    private bool StartDriver(ref RelayServerData data)
    {
        NetworkSettings settings = new NetworkSettings();
        settings.WithRelayParameters(ref data);

        driver = NetworkDriver.Create(settings);
        pipeline = driver.CreatePipeline(typeof(ReliableSequencedPipelineStage));

        if (driver.Bind(NetworkEndpoint.AnyIpv4) != 0)
        {
            Debug.LogWarning("Online co-op: could not bind the network driver.");
            Leave();
            return false;
        }

        return true;
    }

    private void Update()
    {
        if (!driver.IsCreated)
            return;

        driver.ScheduleUpdate().Complete();
        Flush();

        if (isHost)
        {
            NetworkConnection incoming;

            while ((incoming = driver.Accept()) != default)
            {
                // Two players: a second guest is turned away.
                if (connection.IsCreated)
                {
                    driver.Disconnect(incoming);
                    continue;
                }

                connection = incoming;
                CoopSession.PeerChanged(true);
            }
        }

        if (!connection.IsCreated)
            return;

        NetworkEvent.Type type;

        while ((type = driver.PopEventForConnection(connection, out DataStreamReader reader)) != NetworkEvent.Type.Empty)
        {
            switch (type)
            {
                case NetworkEvent.Type.Connect:
                    pendingJoin?.Invoke(true);
                    pendingJoin = null;
                    break;

                case NetworkEvent.Type.Data:
                    Receive(ref reader);
                    break;

                case NetworkEvent.Type.Disconnect:
                    connection = default;
                    outbox.Clear();

                    if (pendingJoin != null)
                    {
                        pendingJoin.Invoke(false);
                        pendingJoin = null;
                    }
                    else
                    {
                        CoopSession.PeerChanged(false);
                    }

                    return;
            }
        }
    }

    private void Receive(ref DataStreamReader reader)
    {
        int length = reader.ReadInt();

        if (length <= 0 || length > 64 * 1024)
            return;

        using (NativeArray<byte> buffer = new NativeArray<byte>(length, Allocator.Temp))
        {
            reader.ReadBytes(buffer);
            MessageReceived?.Invoke(Encoding.UTF8.GetString(buffer.ToArray()));
        }
    }

    private static RelayServerEndpoint PickEndpoint(List<RelayServerEndpoint> endpoints)
    {
        foreach (RelayServerEndpoint endpoint in endpoints)
        {
            if (endpoint.ConnectionType == ConnectionType)
                return endpoint;
        }

        throw new InvalidOperationException("Relay gave no " + ConnectionType + " endpoint.");
    }

    // Anonymous sign-in; each running copy of the game gets its own
    // profile so two copies on one PC (testing) don't clash.
    private static async System.Threading.Tasks.Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            InitializationOptions options = new InitializationOptions();
            options.SetProfile("p" + System.Diagnostics.Process.GetCurrentProcess().Id);
            await UnityServices.InitializeAsync(options);
        }

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    // Runs Update once a frame without a GameObject.
    private static void AddToPlayerLoop()
    {
        PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();

        for (int i = 0; i < root.subSystemList.Length; i++)
        {
            if (root.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.Update))
                continue;

            PlayerLoopSystem update = root.subSystemList[i];
            List<PlayerLoopSystem> systems = new List<PlayerLoopSystem>(update.subSystemList);

            systems.RemoveAll(system => system.type == typeof(RelayCoopTransport));
            systems.Add(new PlayerLoopSystem
            {
                type = typeof(RelayCoopTransport),
                updateDelegate = () => instance?.Update()
            });

            update.subSystemList = systems.ToArray();
            root.subSystemList[i] = update;
            PlayerLoop.SetPlayerLoop(root);
            return;
        }
    }
}