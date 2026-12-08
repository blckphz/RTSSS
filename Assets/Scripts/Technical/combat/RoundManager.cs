
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RoundManager : MonoBehaviour
{
    [Header("Round State")]
    [SerializeField] private int currentRound = 1;
    [SerializeField] private RoundState currentState = RoundState.Setup;

    public enum RoundState
    {
        Setup,
        PlayerAndAllyTurn,
        EnemyTurn
    }

    [Serializable]
    public struct AbilityLogEntry
    {
        public int round;
        public string unitName;
        public string abilityName;
    }

    public event Action<int> OnRoundChanged;
    public event Action<RoundState> OnRoundStateChanged;
    public event Action OnEnemyTurnStarted;

    [Header("References")]
    [SerializeField] private CombatManager combatManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private CanvasInfoManager canvasInfoManager;
    [SerializeField] private CanvasJuiceManager canvasJuiceManager;
    [SerializeField] private NextRoundTextManager nextRoundTextManager;
    [SerializeField] private GridHighlightManager gridHighlightManager;
    [SerializeField] private LineWalkPreview lineWalkPreview;
    [SerializeField] private WaterManager waterManager;

    [Header("Settings")]
    [SerializeField] private float delayBetweenUnits = 0.1f;

    private WaitForSeconds unitDelay;

    private readonly List<AbilityLogEntry> roundAbilityLogs =
        new List<AbilityLogEntry>();

    // Reused lists for the round start / round end callbacks.
    private readonly List<IRoundStartListener> roundStartListeners =
        new List<IRoundStartListener>();

    private readonly List<IRoundEndListener> roundEndListeners =
        new List<IRoundEndListener>();

    private readonly List<AttackUnit> cachedUnits =
        new List<AttackUnit>();

    private bool roundRunning;

    // ==================================================
    // UNITY
    // ==================================================

    private void Awake()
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

        if (waterManager == null)
            waterManager = FindAnyObjectByType<WaterManager>();

        unitDelay = new WaitForSeconds(
            Mathf.Max(0f, delayBetweenUnits)
        );

        EnablePlayerTurnInteraction();
    }

    private void OnDestroy()
    {
        EnablePlayerTurnInteraction();
    }

    // ==================================================
    // START ROUND
    // ==================================================

    public void StartRound()
    {
        Debug.Log("[RoundManager] Next Round button pressed.");

        if (roundRunning)
        {
            Debug.Log("[RoundManager] StartRound blocked: round already running.");
            return;
        }

        if (currentState != RoundState.Setup)
        {
            Debug.Log("[RoundManager] StartRound blocked: not in Setup state.");
            return;
        }

        if (!IsPlayerOnField())
        {
            Debug.Log("[RoundManager] StartRound blocked: no living player.");
            return;
        }

        if (encounterManager != null &&
            encounterManager.IsFinished())
        {
            Debug.Log("[RoundManager] StartRound blocked: encounter finished.");
            return;
        }

        // Immediately suppress and clear movement range.
        if (gridHighlightManager != null)
        {
            gridHighlightManager.DisableMovementRangeImmediately(
                "Next Round button pressed"
            );
        }
        else
        {
            Debug.LogWarning(
                "[RoundManager] GridHighlightManager reference is missing."
            );
        }

        roundRunning = true;

        Debug.Log("[RoundManager] Round started. Preparing units.");

        // Do not re-enable movement highlights here.
        // They remain suppressed until the player/ally phase begins.
        CombatUtility.SetPlayerInputLocked(false);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(false);

        RefreshCachedUnits();
        ResetAllUnitMovement();
        UpdateAllUnitCooldowns();

        StartCoroutine(RunRoundPipeline());
    }

    // ==================================================
    // ROUND PIPELINE
    // ==================================================

    private IEnumerator RunRoundPipeline()
    {
        Debug.Log("[RoundManager] Running round pipeline.");

        if (gridManager != null)
            gridManager.CleanupDeadUnits();

        EnsureEnemiesExist();

        SetRoundState(RoundState.PlayerAndAllyTurn);

        if (canvasInfoManager != null)
            canvasInfoManager.RefreshCurrentSelection();

        // Restore movement highlighting for the new player turn.
        if (gridHighlightManager != null)
        {
            gridHighlightManager.EnableMovementRangeHighlights(
                "Player and Ally turn started"
            );
        }

        EnablePlayerTurnInteraction();

        yield return StartCoroutine(
            ExecutePlayerAndAllyTurn()
        );

        if (encounterManager != null &&
            encounterManager.IsFinished())
        {
            EndRound();
            yield break;
        }

        SetRoundState(RoundState.EnemyTurn);
        DisablePlayerTurnInteraction();

        if (waterManager != null)
            waterManager.AdvanceTide();

        OnEnemyTurnStarted?.Invoke();

        if (nextRoundTextManager != null)
        {
            while (nextRoundTextManager.IsAnimating)
                yield return null;
        }

        yield return StartCoroutine(ExecuteEnemyTurn());

        EnablePlayerTurnInteraction();
        EndRound();
    }

    // ==================================================
    // PLAYER + ALLY TURN
    // ==================================================

    private IEnumerator ExecutePlayerAndAllyTurn()
    {
        RefreshCachedUnits();

        for (int i = 0; i < cachedUnits.Count; i++)
        {
            AttackUnit unit = cachedUnits[i];

            if (!IsValidUnit(unit))
                continue;

            Team team = unit.GetTeam();

            if (team != Team.Player &&
                team != Team.Ally)
            {
                continue;
            }

            if (!HasAnyAbility(unit))
                continue;

            yield return StartCoroutine(
                CombatUtility.ExecuteUnitTurnCoroutine(
                    unit,
                    gridManager)
            );

            if (delayBetweenUnits > 0f)
                yield return unitDelay;

            if (encounterManager != null &&
                encounterManager.IsFinished())
            {
                yield break;
            }
        }
    }

    // ==================================================
    // ENEMY TURN
    // ==================================================

    private IEnumerator ExecuteEnemyTurn()
    {
        List<AttackUnit> enemies =
            CombatUtility.GetUnitsByTeam(Team.Enemy);

        if (enemies == null || enemies.Count == 0)
        {
            if (nextRoundTextManager != null)
            {
                yield return StartCoroutine(
                    nextRoundTextManager.HideCinematicBars()
                );

                nextRoundTextManager.ShowPlayerTurn();

                while (nextRoundTextManager.IsAnimating)
                    yield return null;
            }

            if (combatManager != null)
                combatManager.ClearEnemyTurnLocks();

            yield break;
        }

        if (combatManager == null)
            yield break;

        for (int i = 0; i < enemies.Count; i++)
        {
            AttackUnit enemy = enemies[i];

            if (enemy == null ||
                !CombatUtility.IsAlive(enemy))
            {
                continue;
            }

            // Units that never take a turn (eggs, totems, ...).
            if (enemy.GetComponent<ISkipsEnemyTurn>() != null)
                continue;

            if (combatManager.IsEnemyLocked(enemy))
                continue;

            if (ConditionManager.IsStunned(enemy))
            {
                ConditionManager.ConsumeStunTurn(enemy);

                if (delayBetweenUnits > 0f)
                    yield return unitDelay;

                continue;
            }

            // A status effect that stops the unit from acting costs it
            // this turn. The effect counts down at the end of the round.
            if (StatusEffectManager.PreventsActing(enemy))
            {
                if (delayBetweenUnits > 0f)
                    yield return unitDelay;

                continue;
            }

            // A unit can replace the standard "move, then attack" turn
            // with its own behaviour (a boss phase, a fleeing enemy).
            ICustomEnemyTurn customTurn =
                enemy.GetComponent<ICustomEnemyTurn>();

            bool usesCustomTurn =
                customTurn != null &&
                customTurn.WantsCustomTurn();

            if (!usesCustomTurn && !HasAnyAbility(enemy))
                continue;

            if (canvasJuiceManager != null)
                canvasJuiceManager.MoveCameraToUnit(
                    enemy.transform);

            yield return null;

            if (usesCustomTurn)
            {
                yield return StartCoroutine(
                    customTurn.RunCustomTurn()
                );
            }
            else
            {
                yield return StartCoroutine(
                    CombatUtility.ExecuteEnemyTurn(
                        enemy,
                        !combatManager.EnemiesMoveAfterRound
                    )
                );
            }

            yield return null;

            if (encounterManager != null &&
                encounterManager.IsFinished())
            {
                combatManager.ClearEnemyTurnLocks();

                if (nextRoundTextManager != null)
                {
                    yield return StartCoroutine(
                        nextRoundTextManager.HideCinematicBars()
                    );
                }

                yield break;
            }

            if (delayBetweenUnits > 0f)
                yield return unitDelay;
        }

        if (nextRoundTextManager != null)
        {
            yield return StartCoroutine(
                nextRoundTextManager.HideCinematicBars()
            );

            nextRoundTextManager.ShowPlayerTurn();

            while (nextRoundTextManager.IsAnimating)
                yield return null;
        }

        combatManager.ClearEnemyTurnLocks();
    }

    // ==================================================
    // PLAYER INTERACTION CONTROL
    // ==================================================

    private void DisablePlayerTurnInteraction()
    {
        Debug.Log("[RoundManager] Disabling player interaction.");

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

    // ==================================================
    // END ROUND
    // ==================================================

    private void EndRound()
    {
        EnablePlayerTurnInteraction();

        if (canvasJuiceManager != null)
            canvasJuiceManager.MoveCameraToNormalPosition();

        if (encounterManager != null)
        {
            encounterManager.CheckVictoryAfterRound();

            if (encounterManager.IsFinished())
            {
                roundRunning = false;
                SetRoundState(RoundState.Setup);
                return;
            }
        }

        NotifyRoundEnd();

        currentRound++;
        roundRunning = false;

        SetRoundState(RoundState.Setup);
        OnRoundChanged?.Invoke(currentRound);
    }

    // ==================================================
    // RESET
    // ==================================================

    public void ResetRounds()
    {
        StopAllCoroutines();

        currentRound = 1;
        currentState = RoundState.Setup;
        roundRunning = false;

        roundAbilityLogs.Clear();
        cachedUnits.Clear();

        if (combatManager != null)
            combatManager.ClearEnemyTurnLocks();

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

    // ==================================================
    // CACHE UNITS
    // ==================================================

    private void RefreshCachedUnits()
    {
        cachedUnits.Clear();

        List<AttackUnit> units =
            CombatUtility.GetAllAliveUnits();

        if (units == null)
            return;

        for (int i = 0; i < units.Count; i++)
        {
            if (units[i] != null)
                cachedUnits.Add(units[i]);
        }
    }

    // ==================================================
    // RESET MOVEMENT
    // ==================================================

    private void ResetAllUnitMovement()
    {
        for (int i = 0; i < cachedUnits.Count; i++)
        {
            AttackUnit unit = cachedUnits[i];

            if (unit == null)
                continue;

            UnitMoveBrain moveBrain =
                unit.GetComponent<UnitMoveBrain>();

            if (moveBrain != null)
                moveBrain.ResetMovement();
        }
    }

    // ==================================================
    // COOLDOWNS
    // ==================================================

    private void UpdateAllUnitCooldowns()
    {
        for (int i = 0; i < cachedUnits.Count; i++)
        {
            AttackUnit unit = cachedUnits[i];

            if (unit == null)
                continue;

            unit.StartNewRound();
            NotifyRoundStart(unit);
        }
    }

    // ==================================================
    // ROUND CALLBACKS
    //
    // Any component on a unit that implements IRoundStartListener or
    // IRoundEndListener is called here: passives, status effects,
    // turret charges, boss rules. RoundManager does not need to know
    // which unit types exist.
    // ==================================================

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

        if (units == null)
            return;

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

    // ==================================================
    // ENSURE ENEMIES
    // ==================================================

    private bool EnsureEnemiesExist()
    {
        if (encounterManager != null &&
            encounterManager.IsEncounterRunning())
        {
            return false;
        }

        if (combatManager == null)
            return false;

        if (CombatUtility.GetUnitCount(Team.Enemy) == 0)
        {
            combatManager.CheckForEnemies();
            return true;
        }

        return false;
    }

    // ==================================================
    // PLAYER CHECK
    // ==================================================

    private bool IsPlayerOnField()
    {
        List<AttackUnit> players =
            CombatUtility.GetUnitsByTeam(Team.Player);

        if (players == null || players.Count == 0)
            return false;

        for (int i = 0; i < players.Count; i++)
        {
            AttackUnit player = players[i];

            if (player != null &&
                CombatUtility.IsAlive(player))
            {
                return true;
            }
        }

        return false;
    }

    // ==================================================
    // UNIT VALIDATION
    // ==================================================

    private bool IsValidUnit(AttackUnit unit)
    {
        return CombatUtility.IsAlive(unit);
    }

    // ==================================================
    // ABILITY CHECK
    // ==================================================

    private bool HasAnyAbility(AttackUnit unit)
    {
        return unit != null &&
               unit.GetAbilityCount() > 0;
    }

    // ==================================================
    // ROUND STATE
    // ==================================================

    private void SetRoundState(RoundState newState)
    {
        if (currentState == newState)
            return;

        currentState = newState;
        OnRoundStateChanged?.Invoke(currentState);
    }

    // ==================================================
    // PUBLIC STATE
    // ==================================================

    public bool IsSetupPhase()
    {
        return currentState == RoundState.Setup;
    }

    public bool IsRoundRunning()
    {
        return roundRunning;
    }

    public int GetCurrentRound()
    {
        return currentRound;
    }

    public RoundState GetCurrentState()
    {
        return currentState;
    }

    public bool IsEnemyTurn()
    {
        return currentState == RoundState.EnemyTurn;
    }

    public bool HasPlayerOnField()
    {
        return IsPlayerOnField();
    }

    // ==================================================
    // ABILITY LOG
    // ==================================================

    public void LogAbilityUse(
        string unitName,
        string abilityName)
    {
        roundAbilityLogs.Add(
            new AbilityLogEntry
            {
                round = currentRound,
                unitName = unitName,
                abilityName = abilityName
            }
        );
    }

    public List<AbilityLogEntry> GetAbilityLogsForRound(
        int round)
    {
        return roundAbilityLogs.FindAll(
            log => log.round == round);
    }

    public List<AbilityLogEntry> GetAllAbilityLogs()
    {
        return new List<AbilityLogEntry>(
            roundAbilityLogs);
    }
}
