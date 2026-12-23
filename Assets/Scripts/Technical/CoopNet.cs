using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

// Online co-op, lockstep: both PCs run the same game and only player
// actions travel over the network.
//
// The host puts every action in order: its own run at once and go to
// the other PC; the joining PC's actions are sent to the host first, so
// both PCs run every action in the same order (it waits a moment for its
// own). Actions name units by the tile they stand on, which is the same
// on both PCs.
//
//   card    a card placed           (owner, squad slot, tile)
//   move    a unit moved            (from tile, to tile)
//   abil    an ability used         (unit tile, ability slot, unit/tile, target tile)
//   ready   Next Round pressed      (player)
//   pick    a reward picked         (player, choice index)
//   reroll  rewards rerolled        (player)
//   node    a map node picked       (node index; player 1 decides the path)
//
// Alone and on one PC nothing goes through here.
public static class CoopNet
{
    // True while an action from the network (or the host's own, in order)
    // is being run: the input hooks let it through instead of sending it.
    public static bool Replaying { get; private set; }

    // Input hooks send the action instead of running it.
    public static bool Intercepts => CoopSession.IsOnline && !Replaying;

    public static bool IsHost => CoopSession.Current == CoopSession.Mode.OnlineHost;

    private const char Sep = '|';

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Hook()
    {
        CoopSession.OnMessage -= OnMessage;
        CoopSession.OnMessage += OnMessage;
        CoopSession.OnPeerChanged -= OnPeerChanged;
        CoopSession.OnPeerChanged += OnPeerChanged;
        pending.Clear();
        AddToPlayerLoop();
    }

    // ------------------------------------------------------------
    // Submitting (from this PC's input)
    // ------------------------------------------------------------

    public static void SubmitCard(int owner, CharacterSO character, Vector2Int tile)
    {
        int slot = SquadSlot(owner, character);

        if (slot >= 0)
            Submit(Join("card", owner, slot, tile.x, tile.y));
    }

    public static void SubmitMove(Vector2Int from, Vector2Int to)
    {
        Submit(Join("move", from.x, from.y, to.x, to.y));
    }

    public static void SubmitAbility(AttackUnit unit, AbilitySO ability, Vector2Int target, bool targetIsUnit)
    {
        int slot = unit != null ? unit.GetAbilities().IndexOf(ability) : -1;

        if (slot < 0)
            return;

        Vector2Int tile = unit.GetCurrentGridPosition();
        Submit(Join("abil", tile.x, tile.y, slot, targetIsUnit ? 1 : 0, target.x, target.y));
    }

    public static void SubmitReady(int player) => Submit(Join("ready", player));

    public static void SubmitPick(int player, int index) => Submit(Join("pick", player, index));

    public static void SubmitReroll(int player) => Submit(Join("reroll", player));

    public static void SubmitNode(int index) => Submit(Join("node", index));

    private static void Submit(string action)
    {
        if (!CoopSession.IsOnline)
        {
            Run(action);
            return;
        }

        if (IsHost)
        {
            // Stamp it with the fight's round and phase, so the other PC
            // runs it at the same point. Only what worked here goes out.
            string stamp = Stamp();

            if (Run(action))
                CoopSession.Send("do" + Sep + stamp + Sep + action);
        }
        else
        {
            CoopSession.Send("req" + Sep + action);
        }
    }

    // Main menu messages (class picks, the run starting).
    public static event System.Action<string[]> MenuMessage;

    public static void SendMenu(params string[] parts)
    {
        for (int i = 0; i < parts.Length; i++)
            parts[i] = (parts[i] ?? "").Replace(Sep, '/');

        CoopSession.Send("menu" + Sep + string.Join(Sep.ToString(), parts));
    }

    // The other PC dropped. In a run this PC carries on with both heroes
    // (its hand gets the other player's cards). In the menu the joining PC
    // goes back to solo; the host keeps waiting for someone to join.
    private static void OnPeerChanged(bool connected)
    {
        if (!CoopSession.IsOnline)
            return;

        // Host: someone joined mid-run: the player who dropped, coming back.
        if (connected)
        {
            if (IsHost && InRun() && GameSession.Instance != null && GameSession.Instance.IsCoop)
            {
                CoopSession.HoldForRejoin();
                rejoinWaiting = true;
                CoopSession.RunNotice("PLAYER 2 RECONNECTED");
                Debug.Log("Online co-op: player 2 is back; they take over at the next safe point (on the map).");
            }

            return;
        }

        rejoinWaiting = false;
        rejoinSent = false;

        bool inRun = InRun();

        if (inRun)
        {
            // Whatever the host already sent still runs, in order.
            while (pending.Count > 0)
                RunPending(pending.Dequeue());

            // The host keeps hosting so they can rejoin; the joining PC can't
            // host, so it carries on alone.
            if (IsHost)
                CoopSession.HoldForRejoin();
            else
                CoopSession.ContinueLocally();

            CardManager cards = Object.FindAnyObjectByType<CardManager>(FindObjectsInactive.Include);

            if (cards != null)
                cards.AdoptRemoteCards();

            Debug.LogWarning("Online co-op: the other player left. This PC now plays both heroes.");
        }
        else if (!IsHost)
        {
            CoopSession.LeaveOnline();
        }
    }

    private static void RunPending(Pending next)
    {
        int split = next.Action.IndexOf(Sep);
        int split2 = split >= 0 ? next.Action.IndexOf(Sep, split + 1) : -1;

        if (split2 >= 0)
            Run(next.Action.Substring(split2 + 1));
    }

    private static void OnMessage(string message)
    {
        if (string.IsNullOrEmpty(message))
            return;

        int split = message.IndexOf(Sep);

        if (split < 0)
            return;

        string channel = message.Substring(0, split);
        string action = message.Substring(split + 1);

        // Menus (class picks, starting the run): not lockstep.
        if (channel == "menu")
        {
            if (action.StartsWith("rejoin" + Sep))
            {
                OnRejoinMessage(action.Split(Sep));
                return;
            }

            MenuMessage?.Invoke(action.Split(Sep));
            return;
        }

        // The joining PC asks; the host runs it and tells both.
        if (channel == "req" && IsHost)
            Submit(action);
        else if (channel == "do" && !IsHost)
            pending.Enqueue(new Pending(action, Time.unscaledTime));
    }

    // ------------------------------------------------------------
    // The joining PC: the host's actions wait until this PC's game is at
    // the same point (same fight round and phase, nothing moving or flying,
    // the reward screen or map up). Lag or a slower scene load then can't
    // make an action miss.
    // ------------------------------------------------------------

    private readonly struct Pending
    {
        public readonly string Action;
        public readonly float Since;

        public Pending(string action, float since)
        {
            Action = action;
            Since = since;
        }
    }

    private static readonly Queue<Pending> pending = new Queue<Pending>();

    // Waited this long, it runs anyway (and says so).
    private const float MaxWait = 20f;

    public static int PendingCount => pending.Count;

    // ------------------------------------------------------------
    // Rejoin: the other player dropped mid-run and joins again with the
    // same code. The host plays both heroes until the next safe point (on
    // the map, no fight or reward screen open), then sends the run (the
    // save: map, both classes, upgrades, health and the dice position).
    // The returning PC loads it like Continue and plays its hero again.
    // ------------------------------------------------------------

    // Host: they're back; the run goes out at the next safe point.
    private static bool rejoinWaiting;

    // Host: sent, the returning PC is loading it (map clicks wait).
    private static bool rejoinSent;
    private static float rejoinSentAt;
    private const float RejoinLoadTimeout = 60f;

    public static bool RejoinLoading => rejoinSent;

    // Joining PC: the run being received, and loading.
    private static StringBuilder incomingRun;
    private static int incomingParts;
    private static int receivedParts;
    private static bool loadingRejoinedRun;

    private const int ChunkSize = 900;

    private static bool InRun() =>
        Object.FindAnyObjectByType<RoundManager>(FindObjectsInactive.Include) != null ||
        Object.FindAnyObjectByType<IconBehav>(FindObjectsInactive.Include) != null;

    private static void PumpRejoin()
    {
        if (!CoopSession.IsOnline)
            return;

        if (IsHost)
        {
            if (rejoinSent && Time.unscaledTime - rejoinSentAt > RejoinLoadTimeout)
            {
                rejoinSent = false;
                Debug.LogWarning("Online co-op: the returning player didn't confirm loading; carrying on.");
            }

            if (!rejoinWaiting || !AtSafePoint(out LevelMapManager map))
                return;

            rejoinWaiting = false;
            SendRun(map);
            return;
        }

        // Joining PC: tell the host once the received run is up.
        if (loadingRejoinedRun && AtSafePoint(out _))
        {
            loadingRejoinedRun = false;
            SendMenu("rejoin", "loaded");
            Debug.Log("Online co-op: rejoined the run.");
        }
    }

    private static bool AtSafePoint(out LevelMapManager map)
    {
        map = Object.FindAnyObjectByType<LevelMapManager>();

        if (map == null || !map.IsMapGenerated() || !map.IsMapVisible())
            return false;

        EncounterManager encounter = Object.FindAnyObjectByType<EncounterManager>();

        if (encounter != null && encounter.IsEncounterRunning())
            return false;

        UpgradeChoiceUI choice = Object.FindAnyObjectByType<UpgradeChoiceUI>();

        if (choice != null && choice.IsOpen)
            return false;

        return !TransitionManager.IsAnyTransitionPlaying() && GameSaverScript.Instance != null;
    }

    private static void SendRun(LevelMapManager map)
    {
        // A fresh save: it holds where the dice are right now.
        map.SaveMap();

        GameSaveData data = GameSaverScript.Instance.LoadGame();

        if (data == null)
        {
            rejoinWaiting = true;
            return;
        }

        SendRunData(data);

        // From here on they play their own hero again.
        CoopSession.PeerBack();
    }

    // Host, main menu: Continue a saved co-op run together. The other PC
    // gets the save and loads it too.
    public static bool SendSavedRun(GameSaveData data)
    {
        if (!IsHost || !CoopSession.PeerConnected || data == null || string.IsNullOrEmpty(data.coopSquadId))
            return false;

        SendRunData(data);
        return true;
    }

    private static void SendRunData(GameSaveData data)
    {
        string payload = System.Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(data)));
        int parts = (payload.Length + ChunkSize - 1) / ChunkSize;

        SendMenu("rejoin", "begin", parts.ToString(CultureInfo.InvariantCulture));

        for (int i = 0; i < parts; i++)
        {
            int start = i * ChunkSize;
            SendMenu("rejoin", "part", payload.Substring(start, Mathf.Min(ChunkSize, payload.Length - start)));
        }

        SendMenu("rejoin", "end");

        rejoinSent = true;
        rejoinSentAt = Time.unscaledTime;

        Debug.Log("Online co-op: sent the run to the returning player (" + parts + " parts).");
    }

    // "rejoin|..." on the menu channel.
    private static void OnRejoinMessage(string[] parts)
    {
        if (parts.Length < 2)
            return;

        if (IsHost)
        {
            if (parts[1] == "loaded")
            {
                rejoinSent = false;
                CoopSession.Notify("Player 2 rejoined the run.");
                CoopSession.RunNotice("PLAYER 2 IS BACK");
            }

            return;
        }

        switch (parts[1])
        {
            case "begin" when parts.Length >= 3:
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out incomingParts);
                incomingRun = new StringBuilder();
                receivedParts = 0;
                CoopSession.Notify("Rejoining the run...");
                break;

            case "part" when parts.Length >= 3 && incomingRun != null:
                incomingRun.Append(parts[2]);
                receivedParts++;
                break;

            case "end" when incomingRun != null:
                string payload = incomingRun.ToString();
                incomingRun = null;

                if (receivedParts != incomingParts)
                {
                    Debug.LogWarning("Online co-op: the run arrived incomplete.");
                    return;
                }

                LoadRejoinedRun(payload);
                break;
        }
    }

    private static void LoadRejoinedRun(string payload)
    {
        GameSaveData data;

        try
        {
            data = JsonUtility.FromJson<GameSaveData>(Encoding.UTF8.GetString(System.Convert.FromBase64String(payload)));
        }
        catch (System.Exception exception)
        {
            Debug.LogWarning("Online co-op: couldn't read the run: " + exception.Message);
            return;
        }

        if (data == null || GameSaverScript.Instance == null || GameSession.Instance == null)
            return;

        // The shared run becomes this PC's multiplayer save and loads like Continue.
        GameSaverScript.UseSlot(true);
        GameSaverScript.Instance.SaveGame(data);
        GameSaverScript.Instance.Flush();
        GameSession.Instance.BeginLoadingSavedRun();

        pending.Clear();
        loadingRejoinedRun = true;

        TransitionManager transition = Object.FindAnyObjectByType<TransitionManager>();

        if (transition != null && Object.FindAnyObjectByType<MainMenuClassSelector>() != null)
            transition.MoveScene();
        else
            SceneManager.LoadScene("GameScene");
    }

    private static void Pump()
    {
        PumpRejoin();
        if (pending.Count == 0)
            return;

        if (!CoopSession.IsOnline)
        {
            pending.Clear();
            return;
        }

        // One per frame, in order.
        Pending next = pending.Peek();
        int split = next.Action.IndexOf(Sep);
        int split2 = split >= 0 ? next.Action.IndexOf(Sep, split + 1) : -1;

        if (split2 < 0)
        {
            pending.Dequeue();
            return;
        }

        int.TryParse(next.Action.Substring(0, split), NumberStyles.Integer, CultureInfo.InvariantCulture, out int round);
        int.TryParse(next.Action.Substring(split + 1, split2 - split - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int state);
        string action = next.Action.Substring(split2 + 1);

        bool waitedTooLong = Time.unscaledTime - next.Since > MaxWait;

        if (!ReadyFor(action, round, state) && !waitedTooLong)
            return;

        if (waitedTooLong)
            Debug.LogWarning("CoopNet: ran " + action + " after waiting " + MaxWait + "s; the two games may differ now.");

        pending.Dequeue();
        Run(action);
    }

    // Round and phase of the fight (-1 outside a fight).
    private static string Stamp()
    {
        RoundManager rounds = Object.FindAnyObjectByType<RoundManager>();

        return rounds != null
            ? rounds.GetCurrentRound().ToString(CultureInfo.InvariantCulture) + Sep + rounds.SyncPhase.ToString(CultureInfo.InvariantCulture)
            : "-1" + Sep + "-1";
    }

    private static bool ReadyFor(string action, int round, int state)
    {
        string type = action;
        int split = action.IndexOf(Sep);

        if (split >= 0)
            type = action.Substring(0, split);

        switch (type)
        {
            case "pick":
            case "reroll":
            {
                UpgradeChoiceUI choice = Object.FindAnyObjectByType<UpgradeChoiceUI>();
                return choice != null && choice.AcceptsPick(Int(action.Split(Sep), 1));
            }

            case "node":
            {
                IconBehav node = MapNode(Int(action.Split(Sep), 1));
                return node != null && node.CanStart && !TransitionManager.IsAnyTransitionPlaying();
            }

            default:
            {
                RoundManager rounds = Object.FindAnyObjectByType<RoundManager>();

                if (rounds == null)
                    return false;

                if (round >= 0 && (rounds.GetCurrentRound() != round || rounds.SyncPhase != state))
                    return false;

                return !UnitMoveBrain.IsAnyUnitMoving &&
                       !UnitMoveBrainManager.IsUnitMoving &&
                       !ArrowProjectile.IsAnyProjectileAlive &&
                       !AttackWindow.IsBusy;
            }
        }
    }

    // Runs Pump once a frame without a GameObject.
    private static void AddToPlayerLoop()
    {
        UnityEngine.LowLevel.PlayerLoopSystem root = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();

        for (int i = 0; i < root.subSystemList.Length; i++)
        {
            if (root.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.Update))
                continue;

            UnityEngine.LowLevel.PlayerLoopSystem update = root.subSystemList[i];
            List<UnityEngine.LowLevel.PlayerLoopSystem> systems = new List<UnityEngine.LowLevel.PlayerLoopSystem>(update.subSystemList);

            systems.RemoveAll(system => system.type == typeof(PendingPump));
            systems.Add(new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(PendingPump), updateDelegate = Pump });

            update.subSystemList = systems.ToArray();
            root.subSystemList[i] = update;
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(root);
            return;
        }
    }

    private struct PendingPump { }

    // ------------------------------------------------------------
    // Running
    // ------------------------------------------------------------

    // True when the action went through.
    private static bool Run(string action)
    {
        string[] a = action.Split(Sep);

        Replaying = true;

        try
        {
            switch (a[0])
            {
                case "card": return RunCard(Int(a, 1), Int(a, 2), new Vector2Int(Int(a, 3), Int(a, 4)));
                case "move": return RunMove(new Vector2Int(Int(a, 1), Int(a, 2)), new Vector2Int(Int(a, 3), Int(a, 4)));
                case "abil": return RunAbility(new Vector2Int(Int(a, 1), Int(a, 2)), Int(a, 3), Int(a, 4) == 1, new Vector2Int(Int(a, 5), Int(a, 6)));
                case "ready": return RunReady(Int(a, 1));
                case "pick": return RunReward(choice => choice.PickFromNetwork(Int(a, 1), Int(a, 2)));
                case "reroll": return RunReward(choice => choice.RerollFromNetwork(Int(a, 1)));
                case "node": return RunNode(Int(a, 1));
                default: Debug.LogWarning("CoopNet: unknown action " + action); return false;
            }
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
            return false;
        }
        finally
        {
            Replaying = false;
        }
    }

    private static bool RunCard(int owner, int slot, Vector2Int tile)
    {
        if (!RoundManager.IsPlayersTurn(owner))
            return false;

        CharacterSO character = SquadMember(owner, slot);
        CardManager cards = Object.FindAnyObjectByType<CardManager>();
        CardUI card = cards != null && character != null ? cards.FindCard(owner, character) : null;

        if (card != null && card.PlaceAt(tile))
            return true;

        Debug.LogWarning($"CoopNet: could not place player {owner + 1}'s card {slot} at {tile}.");
        return false;
    }

    private static bool RunMove(Vector2Int from, Vector2Int to)
    {
        AttackUnit unit = UnitAt(from);

        if (unit == null || !RoundManager.IsPlayersTurn(unit.GetOwnerPlayer()))
            return false;

        UnitMoveBrain brain = unit.GetComponent<UnitMoveBrain>();

        if (brain != null && brain.TryMoveTo(to))
            return true;

        Debug.LogWarning($"CoopNet: could not move the unit at {from} to {to}.");
        return false;
    }

    private static bool RunReward(System.Func<UpgradeChoiceUI, bool> run)
    {
        UpgradeChoiceUI choice = Object.FindAnyObjectByType<UpgradeChoiceUI>();
        return choice != null && run(choice);
    }

    private static bool RunAbility(Vector2Int from, int slot, bool targetIsUnit, Vector2Int target)
    {
        AttackUnit unit = UnitAt(from);

        if (unit == null || !RoundManager.IsPlayersTurn(unit.GetOwnerPlayer()))
            return false;

        List<AbilitySO> abilities = unit.GetAbilities();
        AbilitySO ability = abilities != null && slot >= 0 && slot < abilities.Count ? abilities[slot] : null;

        if (ability == null)
        {
            Debug.LogWarning($"CoopNet: no ability {slot} on the unit at {from}.");
            return false;
        }

        bool used;

        if (targetIsUnit)
        {
            AttackUnit targetUnit = UnitAt(target);
            used = targetUnit != null && unit.PlayerAttack(targetUnit.gameObject, ability);
        }
        else
        {
            used = unit.AttackAtTile(target, ability);
        }

        if (!used)
            Debug.LogWarning($"CoopNet: {ability.name} from {from} at {target} did not go off.");

        return used;
    }

    private static bool RunReady(int player)
    {
        RoundManager rounds = Object.FindAnyObjectByType<RoundManager>();

        return rounds != null && rounds.IsSetupPhase() && rounds.ReadyFromNetwork(player);
    }

    private static bool RunNode(int index)
    {
        IconBehav node = MapNode(index);

        if (node == null || !node.CanStart)
            return false;

        node.StartLevel();
        return true;
    }

    // ------------------------------------------------------------
    // Finding things the same way on both PCs
    // ------------------------------------------------------------

    public static AttackUnit UnitAt(Vector2Int tile)
    {
        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null && units[i].GetCurrentGridPosition() == tile)
                return units[i];
        }

        return null;
    }

    private static SquadSO Squad(int owner)
    {
        GameSession session = GameSession.Instance;

        if (session == null)
            return null;

        return owner == 0 ? session.GetSelectedSquad() : session.CoopSquad;
    }

    private static int SquadSlot(int owner, CharacterSO character)
    {
        SquadSO squad = Squad(owner);

        if (squad == null || squad.squadMembers == null)
            return -1;

        return System.Array.IndexOf(squad.squadMembers, character);
    }

    private static CharacterSO SquadMember(int owner, int slot)
    {
        SquadSO squad = Squad(owner);

        return squad != null && squad.squadMembers != null && slot >= 0 && slot < squad.squadMembers.Length
            ? squad.squadMembers[slot]
            : null;
    }

    // Map nodes in a fixed order: by position (the map is built from the
    // shared seed, so it is the same on both PCs).
    private static List<IconBehav> MapNodes()
    {
        List<IconBehav> nodes = new List<IconBehav>(
            Object.FindObjectsByType<IconBehav>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        // Hidden ones too: a node fading in on one PC must not shift the
        // numbers. Scene objects only.
        nodes.RemoveAll(node => node == null || !node.gameObject.scene.IsValid());

        nodes.Sort((a, b) =>
        {
            Vector3 pa = a.transform.position;
            Vector3 pb = b.transform.position;
            int byY = Mathf.RoundToInt(pa.y * 100f).CompareTo(Mathf.RoundToInt(pb.y * 100f));
            return byY != 0 ? byY : Mathf.RoundToInt(pa.x * 100f).CompareTo(Mathf.RoundToInt(pb.x * 100f));
        });

        return nodes;
    }

    public static int MapNodeIndex(IconBehav node) => MapNodes().IndexOf(node);

    private static IconBehav MapNode(int index)
    {
        List<IconBehav> nodes = MapNodes();
        return index >= 0 && index < nodes.Count ? nodes[index] : null;
    }

    // ------------------------------------------------------------
    // Text
    // ------------------------------------------------------------

    private static string Join(string type, params int[] values)
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder(type);

        for (int i = 0; i < values.Length; i++)
            text.Append(Sep).Append(values[i].ToString(CultureInfo.InvariantCulture));

        return text.ToString();
    }

    private static int Int(string[] parts, int index) =>
        index < parts.Length && int.TryParse(parts[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : 0;
}