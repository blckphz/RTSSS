
using UnityEngine;

public class GameSession : MonoBehaviour
{
    public static GameSession Instance { get; private set; }

    public SquadSO SelectedSquad { get; private set; }

    public bool NewRunPending { get; private set; }
    public bool IsLoadingSavedRun { get; private set; }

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
    }

    // LOAD GAME
    public void BeginLoadingSavedRun()
    {
        NewRunPending = true;
        IsLoadingSavedRun = true;
    }

    public void RestoreSelectedSquad(SquadSO squad)
    {
        if (squad == null)
            return;

        SelectedSquad = squad;
        NewRunPending = false;
        IsLoadingSavedRun = true;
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
    }

    // FINISH STARTING UPGRADES
    public void StartingUpgradesComplete()
    {
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    // CLEAR SESSION
    public void ClearSelectedSquad()
    {
        SelectedSquad = null;
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
