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
        if (session != null && session.StartingUpgradePending)
        {
            ShowStartingUpgrades();
            return;
        }

        // This scene opens on the map. Without this a loaded run stayed
        // in MainMenu until the first fight.
        if (currentState == GameState.MainMenu)
            SetGameState(GameState.Map);
    }

    public void SetGameState(GameState newState)
    {
        if (currentState == newState)
            return;

        // Game over is final until the player goes back to the menu.
        // Without this a later Defeat or Victory (a turret still fighting
        // after the hero died) hid the game over screen.
        if (currentState == GameState.GameOver &&
            newState != GameState.MainMenu)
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
        if (currentState == GameState.GameOver)
            return;

        // The hero is dead: this run cannot be continued.
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        // End the fight too. Turrets and pets may still be alive, and the
        // level must not go on (or be won) without the hero.
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (encounterManager != null &&
            encounterManager.IsEncounterRunning())
            encounterManager.EncounterDefeat();

        SetGameState(GameState.GameOver);
    }

    public void RunCompleted()
    {
        SetGameState(GameState.RunComplete);
    }
}
