using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Runs one round when the Next Round button is pressed:
//
//   1. Round start  - movement reset, cooldowns tick, IRoundStartListener.
//   2. Player turn  - player and ally units take their turn.
//   3. Environment  - only when a map system wants it (IEnvironmentTurn,
//      turn          e.g. the tide): ENVIRONMENT TURN banner, then each
//                     step runs (the tide moves, units get pushed).
//   4. Enemy turn   - OnBeforeEnemyTurn, then
//                     OnEnemyTurnStarted (banner, cinematic bars), then
//                     every enemy acts in turn.
//   5. Round end    - victory check, IRoundEndListener, round number + 1.
//
// Systems that want to do something each round hook into the events
// below instead of being called from here (the tide, for example,
// listens to OnBeforeEnemyTurn).
public class RoundManager : MonoBehaviour
{
    [Header("Round State")]
    [SerializeField] private int currentRound = 1;
    [SerializeField] private RoundState currentState = RoundState.Setup;

    public enum RoundState
    {
        Setup,
        PlayerAndAllyTurn,
        EnemyTurn,
        EnvironmentTurn
    }

    [Serializable]
    public struct AbilityLogEntry
    {
        public int round;
        public string unitName;
        public string abilityName;
    }

    // The round number changed (after a round, or on reset).
    public event Action<int> OnRoundChanged;

    public event Action<RoundState> OnRoundStateChanged;

    // Start of the enemy turn, before the banner. Board changes go here
    // (the tide comes in or goes out).
    public event Action OnBeforeEnemyTurn;

    // Start of the enemy turn: the banner and cinematic bars.
    public event Action OnEnemyTurnStarted;

    // Start of the environment turn (the map's turn): its banner.
    public event Action OnEnvironmentTurnStarted;

    [Header("References")]
    [SerializeField] private CombatManager combatManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private CanvasInfoManager canvasInfoManager;
    [SerializeField] private CanvasJuiceManager canvasJuiceManager;
    [SerializeField] private NextRoundTextManager nextRoundTextManager;
    [SerializeField] private GridHighlightManager gridHighlightManager;
    [SerializeField] private LineWalkPreview lineWalkPreview;

    [Header("Settings")]
    [SerializeField] private float delayBetweenUnits = 0.1f;

    private WaitForSeconds unitDelay;

    private readonly List<AbilityLogEntry> roundAbilityLogs =
        new List<AbilityLogEntry>();

    private readonly List<IRoundStartListener> roundStartListeners =
        new List<IRoundStartListener>();

    private readonly List<IRoundEndListener> roundEndListeners =
        new List<IRoundEndListener>();

    private bool roundRunning;

    // Co-op: who has pressed Next Round this round. The round only
    // starts once every player has pressed it. On one PC one press
    // readies both players (one shared turn); over a network each PC
    // readies its own player and the other one's arrives with
    // SetPlayerReady.
    private readonly bool[] playerReady = new bool[UpdateManager.MaxPlayers];

    // A player's ready state changed (for a "waiting for player 2" label).
    public event Action<int, bool> OnPlayerReadyChanged;

    // ------------------------------------------------------------
    // Unity
    // ------------------------------------------------------------

    private void Awake()
    {
        current = this;
        FindReferences();
        ActivePlayerChanged?.Invoke(activePlayer);

        BuildUnitDelay();

        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();
    }
    private void OnValidate()
    {
        BuildUnitDelay();
    }

    private void OnDisable()
    {
        // Switching this off stops the round coroutine. Without this the
        // round stayed "running" and Next Round never worked again.
        if (roundRunning)
        {
            roundRunning = false;
            SetRoundState(RoundState.Setup);
        }
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;

        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();
    }

    private void FindReferences()
    {
        if (combatManager == null)
            combatManager = FindAnyObjectByType<CombatManager>();

        if (gridManager == null)
            gridManager = FindAnyObjectByType<GridManager>();

        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (canvasInfoManager == null)
            canvasInfoManager = FindAnyObjectByType<CanvasInfoManager>();

        if (canvasJuiceManager == null)
            canvasJuiceManager = FindAnyObjectByType<CanvasJuiceManager>();

        if (nextRoundTextManager == null)
            nextRoundTextManager = FindAnyObjectByType<NextRoundTextManager>();

        if (gridHighlightManager == null)
            gridHighlightManager = FindAnyObjectByType<GridHighlightManager>();

        if (lineWalkPreview == null)
            lineWalkPreview = FindAnyObjectByType<LineWalkPreview>();
    }

    private void BuildUnitDelay()
    {
        unitDelay = delayBetweenUnits > 0f
            ? new WaitForSeconds(delayBetweenUnits)
            : null;
    }

    // ------------------------------------------------------------
    // Round flow
    // ------------------------------------------------------------

    [Header("Co-op")]
    [Tooltip("Optional. Shows who still has to press Next Round in co-op " +
             "(e.g. Player 2: press Next Round). Hidden when alone.")]
    [SerializeField] private TMPro.TMP_Text readyLabel;

    // The Next Round button was pressed on this machine: readies every
    // player of this machine. True once everyone is ready, so the round
    // may start (online it waits for the other PC's press).
    public bool PressNextRound()
    {
        if (IsCoopRound)
            return PressNextRoundCoop();

        // Online: this PC's player's press goes through the host, so both
        // PCs see the presses in the same order (ReadyFromNetwork).
        if (CoopNet.Intercepts)
        {
            for (int player = 0; player < PlayerCount; player++)
            {
                if (LocalPlayers.CanControl(player) && !playerReady[player])
                    CoopNet.SubmitReady(player);
            }

            return false;
        }

        // Played back from the network: the presses were counted already.
        if (CoopNet.Replaying)
            return AllPlayersReady();

        for (int player = 0; player < PlayerCount; player++)
        {
            if (LocalPlayers.CanControl(player))
                MarkReady(player, true);
        }

        return AllPlayersReady();
    }

    // ------------------------------------------------------------
    // Co-op: each round is player 1's part (their moves, then their
    // units play out), then player 2's part, then the environment and the
    // enemies. Only the player whose part it is can act or press Next Round.
    // ------------------------------------------------------------

    private int activePlayer;
    private static RoundManager current;

    // Whose part of the round it is now (0 or 1); the hand shows theirs.
    public static event Action<int> ActivePlayerChanged;

    public static int ActivePlayer => current != null && IsCoopRound ? current.activePlayer : 0;

    // Alone (or outside a fight) every player may act.
    public static bool IsPlayersTurn(int player) =>
        current == null || !IsCoopRound || current.activePlayer == player;

    private static bool IsCoopRound => PlayerCount > 1;

    // Round phase including whose part it is (online: actions wait for it).
    public int SyncPhase => (int)currentState + 10 * activePlayer;

    private void SetActivePlayer(int player)
    {
        if (activePlayer == player)
            return;

        activePlayer = player;
        ActivePlayerChanged?.Invoke(player);
        RefreshReadyLabel();
        RefreshWaitingPlayerUnits();
    }

    // Co-op: the units of the player who isn't on turn are see-through.
    [Header("Co-op")]
    [Range(0f, 1f)]
    [SerializeField] private float waitingPlayerUnitAlpha = 0.8f;

    private readonly List<SpriteRenderer> dimmedRenderers = new List<SpriteRenderer>();

    private void RefreshWaitingPlayerUnits()
    {
        foreach (SpriteRenderer spriteRenderer in dimmedRenderers)
        {
            // Only undo our own change (a bush or flash may own it now).
            if (spriteRenderer == null || !Mathf.Approximately(spriteRenderer.color.a, waitingPlayerUnitAlpha))
                continue;

            Color color = spriteRenderer.color;
            color.a = 1f;
            spriteRenderer.color = color;
        }

        dimmedRenderers.Clear();

        if (!IsCoopRound)
            return;

        foreach (AttackUnit unit in CombatUtility.GetAllAliveUnits())
        {
            if (!IsWaitingPlayersUnit(unit) || unit.GetComponent<BeaconBehav>() != null)
                continue;

            foreach (SpriteRenderer spriteRenderer in unit.GetComponentsInChildren<SpriteRenderer>())
            {
                // Hidden parts (flash edges, shadows) stay as they are.
                if (spriteRenderer.color.a < 0.99f)
                    continue;

                Color color = spriteRenderer.color;
                color.a = waitingPlayerUnitAlpha;
                spriteRenderer.color = color;
                dimmedRenderers.Add(spriteRenderer);
            }
        }
    }

    // Co-op: a unit of the player who is waiting for their part of the round.
    public static bool IsWaitingPlayersUnit(AttackUnit unit)
    {
        if (unit == null || current == null || !IsCoopRound)
            return false;

        Team team = unit.GetTeam();

        return (team == Team.Player || team == Team.Ally) &&
               unit.GetOwnerPlayer() != current.activePlayer;
    }

    private bool PressNextRoundCoop()
    {
        int player = activePlayer;

        // From the network: player 1's press starts the round.
        if (CoopNet.Replaying)
            return player == 0;

        if (!LocalPlayers.CanControl(player))
            return false;

        // Online: the press goes through the host (ReadyFromNetwork).
        if (CoopNet.Intercepts)
        {
            CoopNet.SubmitReady(player);
            return false;
        }

        if (player == 0)
            return true;

        StartSecondPart();
        return false;
    }

    // A player's Next Round press, in the host's order (both PCs). True
    // when it went through.
    public bool ReadyFromNetwork(int player)
    {
        if (!IsCoopRound)
        {
            SetPlayerReady(player, true);
            return true;
        }

        if (player != activePlayer || roundRunning || currentState != RoundState.Setup)
            return false;

        if (player == 1)
        {
            StartSecondPart();
            return roundRunning;
        }

        EncounterManager encounter = encounterManager != null
            ? encounterManager
            : FindAnyObjectByType<EncounterManager>();

        if (encounter == null)
        {
            TryStartRound();
            return roundRunning;
        }

        if (!encounter.CanPressNextRound())
            return false;

        encounter.NextRound();
        return true;
    }

    // Player 1's units have played out: player 2's part begins.
    private void EndFirstPart()
    {
        roundRunning = false;

        SetRoundState(RoundState.Setup);
        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();

        if (canvasJuiceManager != null)
            canvasJuiceManager.MoveCameraToNormalPosition();

        SetActivePlayer(1);

        if (encounterManager != null)
            encounterManager.BetweenPlayerParts();

        if (nextRoundTextManager != null && !IsEncounterFinished())
            nextRoundTextManager.ShowPlayerTurn();
    }

    // Player 2 pressed Next Round: their units play out, then the
    // environment and the enemies, and the round ends.
    private void StartSecondPart()
    {
        if (roundRunning ||
            activePlayer != 1 ||
            currentState != RoundState.Setup ||
            IsEncounterFinished())
        {
            return;
        }

        if (gridHighlightManager != null)
            gridHighlightManager.DisableMovementRangeImmediately("Next Round button pressed");

        roundRunning = true;

        if (encounterManager != null)
            encounterManager.ResumeCombatForPart();

        CombatUtility.SetPlayerInputLocked(false);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(false);

        StartCoroutine(RunRoundPipeline());
    }

    public bool AllPlayersReady()
    {
        for (int player = 0; player < PlayerCount; player++)
        {
            if (!playerReady[player])
                return false;
        }

        return true;
    }

    // Another machine's player pressed Next Round (or took it back).
    public void SetPlayerReady(int player, bool ready)
    {
        MarkReady(player, ready);

        if (ready && AllPlayersReady())
        {
            EncounterManager encounter = encounterManager != null
                ? encounterManager
                : FindAnyObjectByType<EncounterManager>();

            if (encounter != null)
                encounter.NextRound();
            else
                TryStartRound();
        }
    }

    private void RefreshReadyLabel()
    {
        if (readyLabel == null)
            return;

        // Co-op: whose part of the round it is.
        if (IsCoopRound)
        {
            bool showTurn = currentState == RoundState.Setup;
            readyLabel.gameObject.SetActive(showTurn);

            if (showTurn)
                readyLabel.text = $"Player {activePlayer + 1}'s turn";

            return;
        }

        int waiting = -1;

        for (int player = 0; player < PlayerCount && waiting < 0; player++)
        {
            if (!playerReady[player])
                waiting = player;
        }

        // Only once someone has pressed: who is still to press.
        bool anyReady = false;

        for (int player = 0; player < PlayerCount; player++)
            anyReady |= playerReady[player];

        bool show = PlayerCount > 1 && currentState == RoundState.Setup && waiting >= 0 && anyReady;

        readyLabel.gameObject.SetActive(show);

        if (show)
            readyLabel.text = $"Player {waiting + 1}: press Next Round";
    }

    public void StartRound()
    {
        TryStartRound();
    }

    public bool IsPlayerReady(int player) =>
        player >= 0 && player < playerReady.Length && playerReady[player];

    private static int PlayerCount =>
        GameSession.Instance != null && GameSession.Instance.IsCoop ? 2 : 1;

    private void MarkReady(int player, bool ready)
    {
        if (player < 0 || player >= playerReady.Length || playerReady[player] == ready)
            return;

        playerReady[player] = ready;
        OnPlayerReadyChanged?.Invoke(player, ready);
        RefreshReadyLabel();
    }

    private void ClearReady()
    {
        for (int player = 0; player < playerReady.Length; player++)
            MarkReady(player, false);
    }

    private void TryStartRound()
    {
        if (roundRunning ||
            currentState != RoundState.Setup ||
            !IsPlayerOnField() ||
            IsEncounterFinished())
        {
            return;
        }

        if (gridHighlightManager != null)
        {
            gridHighlightManager.DisableMovementRangeImmediately(
                "Next Round button pressed"
            );
        }

        roundRunning = true;
        ClearReady();

        CombatUtility.SetPlayerInputLocked(false);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(false);

        StartUnitsRound();

        StartCoroutine(RunRoundPipeline());
    }

    private IEnumerator RunRoundPipeline()
    {
        if (gridManager != null)
            gridManager.CleanupDeadUnits();

        EnsureEnemiesExist();

        // Player + ally turn
        SetRoundState(RoundState.PlayerAndAllyTurn);
        SetAllInfoTriggersDisabled(false);

        if (canvasInfoManager != null)
            canvasInfoManager.RefreshCurrentSelection();

        if (gridHighlightManager != null)
        {
            gridHighlightManager.EnableMovementRangeHighlights(
                "Player and Ally turn started"
            );
        }

        EnablePlayerTurnInteraction();

        yield return StartCoroutine(ExecutePlayerAndAllyTurn());

        if (IsEncounterFinished())
        {
            EndRound();
            yield break;
        }

        // Co-op: after player 1's part comes player 2's.
        if (IsCoopRound && activePlayer == 0)
        {
            EndFirstPart();
            yield break;
        }

        SetAllInfoTriggersDisabled(true);
        DisablePlayerTurnInteraction();

        // Environment turn (the map's turn): tide and other hazards.
        if (EnvironmentTurn.AnyWantsTurn())
        {
            yield return StartCoroutine(ExecuteEnvironmentTurn());

            if (IsEncounterFinished() || !IsPlayerOnField())
            {
                yield return FinishEnemyTurn(false);
                EndRound();
                yield break;
            }
        }

        // Enemy turn
        SetRoundState(RoundState.EnemyTurn);

        OnBeforeEnemyTurn?.Invoke();
        OnEnemyTurnStarted?.Invoke();

        yield return WaitForBanner();

        yield return StartCoroutine(ExecuteEnemyTurn());

        EndRound();
    }

    private IEnumerator ExecutePlayerAndAllyTurn()
    {
        // Co-op: only the units of the player whose part it is.
        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (!CombatUtility.IsAlive(unit))
                continue;

            Team team = unit.GetTeam();

            if (team != Team.Player && team != Team.Ally)
                continue;

            if (IsCoopRound && unit.GetOwnerPlayer() != activePlayer)
                continue;

            if (!HasAnyAbility(unit))
                continue;

            yield return StartCoroutine(
                CombatUtility.ExecuteUnitTurnCoroutine(unit, gridManager)
            );

            if (unitDelay != null)
                yield return unitDelay;

            if (IsEncounterFinished())
                yield break;
        }
    }

    private IEnumerator ExecuteEnvironmentTurn()
    {
        SetRoundState(RoundState.EnvironmentTurn);

        if (canvasJuiceManager != null)
            canvasJuiceManager.MoveCameraToNormalPosition();

        OnEnvironmentTurnStarted?.Invoke();

        yield return WaitForBanner();

        // Copy: a step may register or unregister something while it runs.
        List<IEnvironmentTurn> steps = new List<IEnvironmentTurn>(EnvironmentTurn.Steps);

        for (int i = 0; i < steps.Count; i++)
        {
            IEnvironmentTurn step = steps[i];

            if (step == null || !step.WantsEnvironmentTurn())
                continue;

            IEnumerator routine = step.RunEnvironmentTurn();

            if (routine != null)
                yield return StartCoroutine(routine);

            if (IsEncounterFinished())
                yield break;
        }

        if (gridManager != null)
            gridManager.CleanupDeadUnits();
    }

    private IEnumerator ExecuteEnemyTurn()
    {
        // Taken once: units spawned during this turn (summons, hatched
        // eggs) start acting next round.
        List<AttackUnit> enemies = CombatUtility.GetUnitsByTeam(Team.Enemy);

        for (int i = 0; i < enemies.Count; i++)
        {
            AttackUnit enemy = enemies[i];

            if (!CanTakeEnemyTurn(enemy))
                continue;

            if (StatusEffectManager.PreventsActing(enemy))
            {
                if (unitDelay != null)
                    yield return unitDelay;

                continue;
            }

            ICustomEnemyTurn customTurn = enemy.GetComponent<ICustomEnemyTurn>();

            bool usesCustomTurn =
                customTurn != null &&
                customTurn.WantsCustomTurn();

            if (!usesCustomTurn && !HasAnyAbility(enemy))
                continue;

            if (canvasJuiceManager != null)
                canvasJuiceManager.MoveCameraToUnit(enemy.transform);

            yield return null;

            if (usesCustomTurn)
            {
                yield return StartCoroutine(customTurn.RunCustomTurn());
            }
            else
            {
                yield return StartCoroutine(
                    CombatUtility.ExecuteEnemyTurn(
                        enemy,
                        combatManager == null ||
                        !combatManager.EnemiesMoveAfterRound
                    )
                );
            }

            yield return null;

            // Won, or every player is down: the rest don't need to act.
            if (IsEncounterFinished() || !IsPlayerOnField())
            {
                yield return FinishEnemyTurn(false);
                yield break;
            }

            if (unitDelay != null)
                yield return unitDelay;
        }

        yield return FinishEnemyTurn(true);
    }

    private bool CanTakeEnemyTurn(AttackUnit enemy)
    {
        if (!CombatUtility.IsAlive(enemy))
            return false;

        // Barrels are on the enemy team too: only units tagged Enemy act.
        if (!enemy.CompareTag("Enemy"))
            return false;

        // Eggs and other objects on the enemy team that never act.
        if (enemy.GetComponent<ISkipsEnemyTurn>() != null)
            return false;

        if (combatManager != null && combatManager.IsEnemyLocked(enemy))
            return false;

        return true;
    }

    // Always runs at the end of the enemy turn, whichever way it ended:
    // the bars slide away and the locks are cleared.
    private IEnumerator FinishEnemyTurn(bool showPlayerTurn)
    {
        if (combatManager != null)
            combatManager.ClearEnemyTurnLocks();

        if (nextRoundTextManager == null)
            yield break;

        yield return StartCoroutine(nextRoundTextManager.HideCinematicBars());

        if (!showPlayerTurn)
            yield break;

        nextRoundTextManager.ShowPlayerTurn();

        yield return WaitForBanner();
    }

    private IEnumerator WaitForBanner()
    {
        if (nextRoundTextManager == null)
            yield break;

        while (nextRoundTextManager.IsAnimating)
            yield return null;
    }

    private void EndRound()
    {
        EnablePlayerTurnInteraction();

        if (canvasJuiceManager != null)
            canvasJuiceManager.MoveCameraToNormalPosition();

        if (encounterManager != null)
            encounterManager.CheckVictoryAfterRound();

        bool finished = IsEncounterFinished();

        if (!finished)
        {
            NotifyRoundEnd();
            currentRound++;
        }

        roundRunning = false;

        SetActivePlayer(0);
        SetRoundState(RoundState.Setup);
        SetAllInfoTriggersDisabled(false);

        if (!finished)
            OnRoundChanged?.Invoke(currentRound);
    }

    public void ResetRounds()
    {
        StopAllCoroutines();

        currentRound = 1;
        currentState = RoundState.Setup;
        roundRunning = false;
        SetActivePlayer(0);
        ClearReady();
        AttackWindow.Clear();

        roundAbilityLogs.Clear();

        if (combatManager != null)
            combatManager.ClearEnemyTurnLocks();

        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();

        if (gridHighlightManager != null)
            gridHighlightManager.ClearAllHighlights();

        if (lineWalkPreview != null)
            lineWalkPreview.ClearPreview();

        if (canvasJuiceManager != null)
            canvasJuiceManager.MoveCameraToNormalPosition();

        OnRoundChanged?.Invoke(currentRound);
        OnRoundStateChanged?.Invoke(currentState);
    }

    // ------------------------------------------------------------
    // Units
    // ------------------------------------------------------------

    // Movement back, cooldowns tick, round-start hooks.
    private void StartUnitsRound()
    {
        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null)
                continue;

            UnitMoveBrain moveBrain = unit.GetComponent<UnitMoveBrain>();

            if (moveBrain != null)
                moveBrain.ResetMovement();
        }

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null)
                continue;

            unit.StartNewRound();
            NotifyRoundStart(unit);
        }
    }

    private void NotifyRoundStart(AttackUnit unit)
    {
        if (unit == null || unit.IsDead())
            return;

        unit.GetComponentsInChildren(false, roundStartListeners);

        for (int i = 0; i < roundStartListeners.Count; i++)
        {
            if (roundStartListeners[i] != null)
                roundStartListeners[i].OnRoundStart();
        }

        roundStartListeners.Clear();
    }

    private void NotifyRoundEnd()
    {
        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null || unit.IsDead())
                continue;

            unit.GetComponentsInChildren(false, roundEndListeners);

            for (int j = 0; j < roundEndListeners.Count; j++)
            {
                if (roundEndListeners[j] != null)
                    roundEndListeners[j].OnRoundEnd();
            }

            roundEndListeners.Clear();
        }
    }

    // Outside an encounter (test scenes), asks the combat manager to
    // bring enemies when there are none.
    private void EnsureEnemiesExist()
    {
        if (encounterManager != null &&
            encounterManager.IsEncounterRunning())
        {
            return;
        }

        if (combatManager != null &&
            CombatUtility.GetUnitCount(Team.Enemy) == 0)
        {
            combatManager.CheckForEnemies();
        }
    }

    private bool IsPlayerOnField()
    {
        return CombatUtility.GetUnitCount(Team.Player) > 0;
    }

    private bool IsEncounterFinished()
    {
        return encounterManager != null && encounterManager.IsFinished();
    }

    private static bool HasAnyAbility(AttackUnit unit)
    {
        return unit != null && unit.GetAbilityCount() > 0;
    }

    // ------------------------------------------------------------
    // Player input
    // ------------------------------------------------------------

    private static void SetAllInfoTriggersDisabled(bool disabled)
    {
        IReadOnlyList<HoverInfoTrigger> triggers = HoverInfoTrigger.All;

        for (int i = 0; i < triggers.Count; i++)
        {
            if (triggers[i] != null)
                triggers[i].SetInteractionDisabled(disabled);
        }
    }

    private void DisablePlayerTurnInteraction()
    {
        CombatUtility.SetPlayerInputLocked(true);

        if (gridHighlightManager != null)
            gridHighlightManager.SetPlayerHighlightsDisabled(true);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(true);
    }

    private void EnablePlayerTurnInteraction()
    {
        CombatUtility.SetPlayerInputLocked(false);

        if (gridHighlightManager != null)
            gridHighlightManager.SetPlayerHighlightsDisabled(false);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(false);
    }

    private void SetRoundState(RoundState newState)
    {
        if (currentState == newState)
            return;

        currentState = newState;
        OnRoundStateChanged?.Invoke(currentState);
        RefreshReadyLabel();
    }

    // ------------------------------------------------------------
    // Queries
    // ------------------------------------------------------------

    public bool IsSetupPhase() => currentState == RoundState.Setup;

    public bool IsRoundRunning() => roundRunning;

    public int GetCurrentRound() => currentRound;

    public RoundState GetCurrentState() => currentState;

    public bool IsEnemyTurn() => currentState == RoundState.EnemyTurn;

    public bool HasPlayerOnField() => IsPlayerOnField();

    // ------------------------------------------------------------
    // Ability log
    // ------------------------------------------------------------

    public void LogAbilityUse(string unitName, string abilityName)
    {
        roundAbilityLogs.Add(new AbilityLogEntry
        {
            round = currentRound,
            unitName = unitName,
            abilityName = abilityName
        });
    }

    public List<AbilityLogEntry> GetAbilityLogsForRound(int round)
    {
        return roundAbilityLogs.FindAll(log => log.round == round);
    }

    public List<AbilityLogEntry> GetAllAbilityLogs()
    {
        return new List<AbilityLogEntry>(roundAbilityLogs);
    }
}
