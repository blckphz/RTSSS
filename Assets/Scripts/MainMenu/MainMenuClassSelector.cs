using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuClassSelector : MonoBehaviour
{
    // ============================================================
    // SELECTED SQUAD
    // ============================================================

    [Header("Selected Squad")]
    public SquadSO selectedSquad;
    public TransitionManager transitionmanager;

    // ============================================================
    // UI
    // ============================================================

    [Header("UI")]
    public GameObject squadSelectionCanvas;

    [Header("Continue")]
    [Tooltip(
        "Optional. Drag the Continue button here: it is shown only " +
        "while a saved run exists, and its click is hooked up " +
        "automatically.")]
    [SerializeField] private Button continueButton;

    [SerializeField] private string gameSceneName = "GameScene";

    private bool continuing;

    // ============================================================
    // UNITY
    // ============================================================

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

    // ============================================================
    // PLAY BUTTON
    // ============================================================

    public void OnPlayClicked()
    {
        if (squadSelectionCanvas != null)
        {
            squadSelectionCanvas.SetActive(true);
        }
    }

    // ============================================================
    // CONTINUE BUTTON
    // ============================================================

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
            Debug.LogError(
                "[MainMenuClassSelector] GameSession does not exist!"
            );

            return;
        }

        if (!HasContinuableSave())
        {
            Debug.LogWarning(
                "[MainMenuClassSelector] No saved run to continue."
            );

            RefreshContinueButton();
            return;
        }

        continuing = true;

        // The game scene loads the map, squad, upgrades and health
        // from the save instead of generating a new run.
        GameSession.Instance.BeginLoadingSavedRun();

        LoadGameScene();
    }

    // ============================================================
    // SQUAD SELECTION
    // ============================================================

    public void OnClassIconClicked(SquadSO clickedSquad)
    {
        if (clickedSquad == null)
        {
            Debug.LogWarning(
                "[MainMenuClassSelector] Clicked squad is null."
            );

            return;
        }

        selectedSquad = clickedSquad;
    }

    // ============================================================
    // START GAME
    // ============================================================

    public void StartGamePressed()
    {
        if (selectedSquad == null)
        {
            Debug.LogWarning(
                "[MainMenuClassSelector] No squad selected!"
            );

            return;
        }

        if (GameSession.Instance == null)
        {
            Debug.LogError(
                "[MainMenuClassSelector] GameSession does not exist!"
            );

            return;
        }

        // --------------------------------------------------------
        // SAVE SELECTED SQUAD
        // --------------------------------------------------------

        GameSession.Instance.SetSelectedSquad(selectedSquad);

        // --------------------------------------------------------
        // DROP THE PREVIOUS RUN
        // --------------------------------------------------------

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

        // --------------------------------------------------------
        // TUTORIAL
        // --------------------------------------------------------

        // Starts in the game scene if "Tutorial" is ticked.
        TutorialManager.RequestForNewRun();

        // --------------------------------------------------------
        // LOAD GAME SCENE
        // --------------------------------------------------------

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
