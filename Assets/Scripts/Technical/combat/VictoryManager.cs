using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class VictoryManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameStateManager gameStateManager;
    [SerializeField] private transitionGameManager transitionManager;
    [SerializeField] private musicManager musicManager;
    [SerializeField] private LevelMapManager levelMapManager;

    [Header("UI")]
    [SerializeField] private GameObject victoryCanvas;
    [SerializeField] private Button continueButton;

    [Header("Map Transition")]
    [SerializeField] private float maxTransitionWait = 15f;

    [Header("Auto Return")]
    [Tooltip("On: no victory screen. The turn banner says VICTORY, then the game goes back to the map by itself. Off: the old victory screen with its Continue button.")]
    [SerializeField] private bool autoReturnToMap = true;
    [Tooltip("Extra pause after the VICTORY banner, before the map transition.")]
    [SerializeField, Min(0f)] private float autoReturnDelay = 0.15f;
    [SerializeField] private NextRoundTextManager turnBanner;

    private Coroutine autoReturnRoutine;

    private bool rewardPending;
    private bool returningToMap;

    private void Awake()
    {
        FindReferences();

        if (victoryCanvas != null)
            victoryCanvas.SetActive(false);

        rewardPending = false;
        returningToMap = false;

        if (continueButton != null)
            continueButton.interactable = true;
    }

    private void FindReferences()
    {
        if (gameStateManager == null)
            gameStateManager = FindFirstObjectByType<GameStateManager>();

        if (transitionManager == null)
            transitionManager = FindFirstObjectByType<transitionGameManager>();

        if (musicManager == null)
            musicManager = FindFirstObjectByType<musicManager>();

        if (levelMapManager == null)
            levelMapManager = FindFirstObjectByType<LevelMapManager>();
    }

    private void OnEnable()
    {
        FindReferences();

        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged += HandleGameStateChanged;
    }

    private void OnDisable()
    {
        if (gameStateManager != null)
            gameStateManager.OnGameStateChanged -= HandleGameStateChanged;
    }

    private void HandleGameStateChanged(
        GameStateManager.GameState newState)
    {
        if (newState == GameStateManager.GameState.Victory)
        {
            if (autoReturnToMap)
            {
                if (autoReturnRoutine != null)
                    StopCoroutine(autoReturnRoutine);

                autoReturnRoutine = StartCoroutine(AutoReturnToMap());
            }
            else
            {
                ShowVictoryCanvas();
            }
        }
        else
        {
            HideVictoryCanvas();
        }
    }

    private IEnumerator AutoReturnToMap()
    {
        if (turnBanner == null)
            turnBanner = FindFirstObjectByType<NextRoundTextManager>();

        if (turnBanner != null)
        {
            turnBanner.ShowVictory();

            // Let the banner play out (with a safety limit).
            float waited = 0f;

            yield return null;

            while (turnBanner.IsAnimating && waited < 6f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        float delay = 0f;

        while (delay < autoReturnDelay)
        {
            delay += Time.unscaledDeltaTime;
            yield return null;
        }

        // The map marks the level as won right after the victory state
        // is set; wait for that before leaving (with a safety limit).
        float pendingWait = 0f;

        while (rewardPending && pendingWait < 3f)
        {
            pendingWait += Time.unscaledDeltaTime;
            yield return null;
        }

        autoReturnRoutine = null;

        rewardPending = false;

        // The button was greyed out while the reward was pending, and
        // ContinueButton() refuses to run while it is.
        UpdateContinueButton();
        ContinueButton();
    }

    private void ShowVictoryCanvas()
    {
        if (victoryCanvas == null)
        {
            return;
        }

        victoryCanvas.SetActive(true);
        UpdateContinueButton();
    }

    private void HideVictoryCanvas()
    {
        if (victoryCanvas != null)
            victoryCanvas.SetActive(false);
    }

    public void SetContinueButtonInteractable(bool interactable)
    {
        rewardPending = !interactable;
        UpdateContinueButton();
    }

    private void UpdateContinueButton()
    {
        if (continueButton == null)
            return;

        continueButton.interactable =
            !rewardPending && !returningToMap;
    }

    private void ResetNextRoundButton()
    {
        NextRoundButtonManager nextRoundButton =
            FindFirstObjectByType<NextRoundButtonManager>();

        if (nextRoundButton != null)
            nextRoundButton.ResetNextRoundButton();
    }

    public void ContinueButton()
    {
        if (rewardPending || returningToMap)
            return;

        if (continueButton != null &&
            !continueButton.interactable)
            return;

        FindReferences();

        returningToMap = true;
        UpdateContinueButton();

        HideVictoryCanvas();

        ResetNextRoundButton();

        if (gameStateManager != null)
        {
            gameStateManager.SetGameState(
                GameStateManager.GameState.Map
            );
        }

        if (transitionManager != null)
            transitionManager.TransitionToMap();

        StartCoroutine(ReturnToMapAfterTransition());
    }

    private IEnumerator ReturnToMapAfterTransition()
    {
        // Allow the transition to start.
        yield return null;

        float waited = 0f;

        // Wait until the map transition has actually finished.
        while (TransitionManager.IsAnyTransitionPlaying() &&
               waited < maxTransitionWait)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        // The level is over: clear leftover units and obstacles.
        EncounterManager encounterManager =
            FindFirstObjectByType<EncounterManager>();

        if (encounterManager != null)
            encounterManager.ClearBoardAfterVictory();

        // Make sure the map is visible before displaying upgrades.
        if (levelMapManager == null)
            levelMapManager = FindFirstObjectByType<LevelMapManager>();

        if (levelMapManager != null)
        {
            levelMapManager.ShowMap();

            // This displays the pending reward AFTER returning to the map.
            levelMapManager.OnReturnedToMap();
        }
        else
        {
            if (musicManager != null)
                musicManager.PlayMapMusic();
        }

        returningToMap = false;
        UpdateContinueButton();
    }
}
