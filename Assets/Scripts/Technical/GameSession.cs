using UnityEngine;

public class GameSession : MonoBehaviour
{
    public static GameSession Instance { get; private set; }

    public SquadSO SelectedSquad { get; private set; }

    // The game scene still has to build the map for this run:
    // generate it (new run) or load it (IsLoadingSavedRun).
    // Owned by LevelMapManager.
    public bool NewRunPending { get; private set; }

    public bool IsLoadingSavedRun { get; private set; }

    // A new run has started and the starting upgrade has not been
    // picked yet. Owned by GameStateManager.
    //
    // This is separate from NewRunPending on purpose: the map and
    // the starting upgrade are set up by two different components
    // whose Start order Unity does not guarantee, so neither may
    // clear the flag the other one reads.
    public bool StartingUpgradePending { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // NEW GAME
    public void SetSelectedSquad(SquadSO squad)
    {
        if (squad == null)
            return;

        SelectedSquad = squad;
        NewRunPending = true;
        IsLoadingSavedRun = false;
        StartingUpgradePending = true;
    }

    // LOAD GAME
    public void BeginLoadingSavedRun()
    {
        NewRunPending = true;
        IsLoadingSavedRun = true;
        StartingUpgradePending = false;
    }

    public void RestoreSelectedSquad(SquadSO squad)
    {
        if (squad == null)
            return;

        SelectedSquad = squad;
        NewRunPending = false;
        IsLoadingSavedRun = true;
        StartingUpgradePending = false;
    }

    public void FinishLoadingSavedRun()
    {
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    public SquadSO GetSelectedSquad()
    {
        return SelectedSquad;
    }

    // START NEW RUN
    public void StartNewRun()
    {
        if (SelectedSquad == null)
            return;

        NewRunPending = true;
        IsLoadingSavedRun = false;
        StartingUpgradePending = true;
    }

    // MAP FOR THE NEW RUN IS GENERATED
    public void NewRunMapGenerated()
    {
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    // FINISH STARTING UPGRADES
    public void StartingUpgradesComplete()
    {
        StartingUpgradePending = false;
    }

    // CLEAR SESSION
    public void ClearSelectedSquad()
    {
        SelectedSquad = null;
        NewRunPending = false;
        IsLoadingSavedRun = false;
        StartingUpgradePending = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
