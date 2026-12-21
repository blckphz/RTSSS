using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuClassSelector : MonoBehaviour
{
    [Header("Selected Squad")]
    public SquadSO selectedSquad;
    public TransitionManager transitionmanager;

    [Header("UI")]
    public GameObject squadSelectionCanvas;

    [Header("Continue")]
    [Tooltip(
        "Optional. Drag the Continue button here: it is shown only " +
        "while a saved run exists, and its click is hooked up " +
        "automatically.")]
    [SerializeField] private Button continueButton;

    [SerializeField] private string gameSceneName = "GameScene";

    [Tooltip("Optional. Gives the companion's name and the picked loadout to the new run.")]
    [SerializeField] private squadsetter squadPicker;

    private bool continuing;

    private void Start()
    {
        if (continueButton != null)
            continueButton.onClick.AddListener(OnContinueClicked);

        RefreshContinueButton();
    }

    private void OnDestroy()
    {
        if (continueButton != null)
            continueButton.onClick.RemoveListener(OnContinueClicked);
    }

    public void OnPlayClicked()
    {
        if (squadSelectionCanvas != null)
        {
            squadSelectionCanvas.SetActive(true);
        }
    }

    public bool HasContinuableSave()
    {
        return GameSaverScript.Instance != null &&
               GameSaverScript.Instance.HasContinuableSave();
    }

    public void RefreshContinueButton()
    {
        if (continueButton != null)
            continueButton.gameObject.SetActive(HasContinuableSave());
    }

    public void OnContinueClicked()
    {
        // The click can arrive twice if the button is also wired in
        // the Inspector.
        if (continuing)
            return;

        if (GameSession.Instance == null)
        {
            return;
        }

        if (!HasContinuableSave())
        {
            RefreshContinueButton();
            return;
        }

        continuing = true;

        // The game scene loads the map, squad, upgrades and health
        // from the save instead of generating a new run.
        GameSession.Instance.BeginLoadingSavedRun();

        LoadGameScene();
    }

    public void OnClassIconClicked(SquadSO clickedSquad)
    {
        if (clickedSquad == null)
        {
            return;
        }

        selectedSquad = clickedSquad;
    }

    public void StartGamePressed()
    {
        if (selectedSquad == null)
        {
            return;
        }

        if (GameSession.Instance == null)
        {
            return;
        }

        if (squadPicker == null)
            squadPicker = FindFirstObjectByType<squadsetter>();

        GameSession.Instance.SetSelectedSquad(
            selectedSquad,
            squadPicker != null ? squadPicker.PetName : null,
            squadPicker != null && squadPicker.AlternateLoadout);

        // The new run writes its own save once the starting upgrade
        // is picked. Until then an old save must not be continuable.
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        // Health and ability charges survive scene loads, so they
        // have to be cleared by hand.
        if (PlayerDataManager.Instance != null)
            PlayerDataManager.Instance.ResetForNewRun();

        if (UpdateManager.Instance != null)
            UpdateManager.Instance.BeginNewRun();

        LoadGameScene();
    }

    private void LoadGameScene()
    {
        if (transitionmanager != null)
        {
            transitionmanager.MoveScene();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }
}
