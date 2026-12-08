
using System;
using UnityEngine;

public class GameStateManager : MonoBehaviour
{
    public enum GameState
    {
        MainMenu,
        Map,
        PreparingEncounter,
        Combat,
        Victory,
        Defeat,
        Rewards,
        GameOver,

        // Appended last so the serialized startingState keeps its value.
        RunComplete
    }

    [Header("References")]
    [SerializeField] private EncounterManager encounterManager;
    [SerializeField] private UpgradeChoiceUI upgradeChoiceUI;
    [SerializeField] private UpdateManager updateManager;

    [Header("Initial State")]
    [SerializeField] private GameState startingState = GameState.MainMenu;

    private GameState currentState;

    public GameState CurrentState => currentState;

    public event Action<GameState> OnGameStateChanged;

    private void Awake()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindFirstObjectByType<UpgradeChoiceUI>();

        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        currentState = startingState;

        ResetUpgradesForNewRun();
    }

    // Runs in Awake so it is finished before any Start. Units register
    // with UpdateManager in Start, and a reset after that would
    // silently drop them.
    private void ResetUpgradesForNewRun()
    {
        GameSession session = GameSession.Instance;

        // A loaded game must keep its upgrades.
        if (session == null ||
            !session.NewRunPending ||
            session.IsLoadingSavedRun)
        {
            return;
        }

        if (updateManager != null)
            updateManager.BeginNewRun();
    }

    private void Start()
    {
        GameSession session = GameSession.Instance;

        // StartingUpgradePending is only ever cleared here, so this
        // works whether LevelMapManager.Start ran before or after.
        if (session == null || !session.StartingUpgradePending)
            return;

        ShowStartingUpgrades();
    }

    public void SetGameState(GameState newState)
    {
        if (currentState == newState)
            return;

        currentState = newState;
        OnGameStateChanged?.Invoke(currentState);
    }

    private void ShowStartingUpgrades()
    {
        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindFirstObjectByType<UpgradeChoiceUI>();

        if (upgradeChoiceUI == null)
        {
            Debug.LogError(
                "[GameStateManager] UpgradeChoiceUI could not be found. " +
                "Starting the run without a starting upgrade.",
                this
            );

            OnStartingUpgradeSelected();
            return;
        }

        upgradeChoiceUI.ShowStartingUpgradeChoice(
            OnStartingUpgradeSelected
        );
    }

    private void OnStartingUpgradeSelected()
    {
        if (GameSession.Instance != null)
            GameSession.Instance.StartingUpgradesComplete();

        // First save of the run, now that it includes the starting
        // upgrade. If the map is not generated yet this does nothing
        // and LevelMapManager saves when it generates the map.
        LevelMapManager levelMapManager =
            FindFirstObjectByType<LevelMapManager>();

        if (levelMapManager != null)
            levelMapManager.SaveMap();

        SetGameState(GameState.Map);
    }

    public void EnterMap()
    {
        SetGameState(GameState.Map);
    }

    public void StartCombat()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (encounterManager == null)
        {
            Debug.LogError(
                "[GameStateManager] EncounterManager could not be found.",
                this
            );
            return;
        }

        if (currentState != GameState.MainMenu &&
            currentState != GameState.Map &&
            currentState != GameState.Victory &&
            currentState != GameState.Defeat)
        {
            return;
        }

        SetGameState(GameState.PreparingEncounter);
        encounterManager.StartEncounter();
    }

    public void EncounterStarted()
    {
        SetGameState(GameState.Combat);
    }

    public void EncounterVictory()
    {
        SetGameState(GameState.Victory);
    }

    public void EncounterDefeat()
    {
        SetGameState(GameState.Defeat);
    }

    public void OpenRewards()
    {
        SetGameState(GameState.Rewards);
    }

    public void GameOver()
    {
        // The hero is dead: this run cannot be continued.
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        SetGameState(GameState.GameOver);
    }

    public void RunCompleted()
    {
        SetGameState(GameState.RunComplete);
    }
}
