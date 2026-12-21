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

    private readonly List<IRoundStartListener> roundStartListeners =
        new List<IRoundStartListener>();

    private readonly List<IRoundEndListener> roundEndListeners =
        new List<IRoundEndListener>();

    private readonly List<AttackUnit> cachedUnits =
        new List<AttackUnit>();

    private bool roundRunning;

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

        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();
    }

    private void OnDestroy()
    {
        SetAllInfoTriggersDisabled(false);
        EnablePlayerTurnInteraction();
    }

    private void SetAllInfoTriggersDisabled(bool disabled)
    {
        HoverInfoTrigger[] triggers =
            FindObjectsByType<HoverInfoTrigger>(
                FindObjectsSortMode.None
            );

        foreach (HoverInfoTrigger trigger in triggers)
        {
            if (trigger != null)
                trigger.SetInteractionDisabled(disabled);
        }
    }

    public void StartRound()
    {
        if (roundRunning)
        {
            return;
        }

        if (currentState != RoundState.Setup)
        {
            return;
        }

        if (!IsPlayerOnField())
        {
            return;
        }

        if (encounterManager != null &&
            encounterManager.IsFinished())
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

        CombatUtility.SetPlayerInputLocked(false);

        if (lineWalkPreview != null)
            lineWalkPreview.SetPlayerWalkPreviewDisabled(false);

        RefreshCachedUnits();
        ResetAllUnitMovement();
        UpdateAllUnitCooldowns();

        StartCoroutine(RunRoundPipeline());
    }

    private IEnumerator RunRoundPipeline()
    {
        if (gridManager != null)
            gridManager.CleanupDeadUnits();

        EnsureEnemiesExist();

        // PLAYER + ALLY TURN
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

        yield return StartCoroutine(
            ExecutePlayerAndAllyTurn()
        );

        if (encounterManager != null &&
            encounterManager.IsFinished())
        {
            EndRound();
            yield break;
        }

        // Enemy turn
        SetRoundState(RoundState.EnemyTurn);
        SetAllInfoTriggersDisabled(true);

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

            if (!enemy.CompareTag("Enemy"))
                continue;

            if (enemy.GetComponent<ISkipsEnemyTurn>() != null)
                continue;

            if (combatManager.IsEnemyLocked(enemy))
                continue;

            if (StatusEffectManager.PreventsActing(enemy))
            {
                if (delayBetweenUnits > 0f)
                    yield return unitDelay;

                continue;
            }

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
                SetAllInfoTriggersDisabled(false);
                return;
            }
        }

        NotifyRoundEnd();

        currentRound++;
        roundRunning = false;

        SetRoundState(RoundState.Setup);
        SetAllInfoTriggersDisabled(false);

        OnRoundChanged?.Invoke(currentRound);
    }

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

    private bool IsValidUnit(AttackUnit unit)
    {
        return CombatUtility.IsAlive(unit);
    }

    private bool HasAnyAbility(AttackUnit unit)
    {
        return unit != null &&
               unit.GetAbilityCount() > 0;
    }

    private void SetRoundState(RoundState newState)
    {
        if (currentState == newState)
            return;

        currentState = newState;
        OnRoundStateChanged?.Invoke(currentState);
    }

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
