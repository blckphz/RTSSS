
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
        GameOver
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
    }

    private void Start()
    {
        GameSession session = GameSession.Instance;

        if (session == null)
            return;

        if (!session.NewRunPending)
            return;

        // A loaded game must not reset its upgrades or show starting choices.
        if (session.IsLoadingSavedRun)
            return;

        // Reset upgrades BEFORE displaying any starting upgrade choices.
        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        if (updateManager == null)
        {
            Debug.LogError(
                "[GameStateManager] UpdateManager missing. Cannot initialize new run.",
                this
            );
            return;
        }

        updateManager.BeginNewRun();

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
                "[GameStateManager] UpgradeChoiceUI could not be found.",
                this
            );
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
        SetGameState(GameState.GameOver);
    }
}
