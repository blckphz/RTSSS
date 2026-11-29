
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class EscManager : MonoBehaviour
{
    // ============================================================
    // REFERENCES
    // ============================================================

    [Header("Pause UI")]
    [SerializeField] private GameObject pauseMenu;

    [Header("Transition")]
    private TransitionManager transitionManager;

    [Header("Input")]
    [SerializeField] private InputActionReference pauseAction;

    [Header("Game Speed")]
    [SerializeField] private Image speedButtonImage;
    [SerializeField] private Sprite normalSpeedSprite;
    [SerializeField] private Sprite fastSpeedSprite;

    // ============================================================
    // INTERNAL
    // ============================================================

    public static bool isPaused = false;

    private bool isFastSpeed = false;

    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        Debug.Log("[EscManager] Awake called.");

        Time.timeScale = 1f;
        isPaused = false;
        isFastSpeed = false;

        transitionManager = FindFirstObjectByType<TransitionManager>();

        if (transitionManager == null)
        {
            Debug.LogError("[EscManager] TransitionManager not found!");
        }
        else
        {
            Debug.Log("[EscManager] TransitionManager found.");
        }

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[EscManager] Pause Menu is not assigned.");
        }

        if (speedButtonImage != null)
        {
            speedButtonImage.sprite = normalSpeedSprite;
        }
    }

    // ============================================================
    // INPUT
    // ============================================================

    private void OnEnable()
    {
        if (pauseAction != null)
        {
            pauseAction.action.Enable();
            pauseAction.action.performed += OnPausePressed;
        }
    }

    private void OnDisable()
    {
        if (pauseAction != null)
        {
            pauseAction.action.performed -= OnPausePressed;
            pauseAction.action.Disable();
        }
    }

    private void OnPausePressed(InputAction.CallbackContext context)
    {
        TogglePause();
    }

    // ============================================================
    // TOGGLE PAUSE
    // ============================================================

    public void TogglePause()
    {
        if (isPaused)
            ResumeGame();
        else
            PauseGame();
    }

    // ============================================================
    // PAUSE
    // ============================================================

    public void PauseGame()
    {
        if (isPaused)
            return;

        isPaused = true;

        Time.timeScale = 0f;

        if (pauseMenu != null)
            pauseMenu.SetActive(true);

        Debug.Log("[EscManager] Game paused.");
    }

    // ============================================================
    // RESUME
    // ============================================================

    public void ResumeGame()
    {
        if (!isPaused)
            return;

        isPaused = false;

        Time.timeScale = isFastSpeed ? 1.5f : 1f;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        Debug.Log("[EscManager] Game resumed.");
    }

    // ============================================================
    // GAME SPEED
    // ============================================================

    public void ToggleGameSpeed()
    {
        isFastSpeed = !isFastSpeed;

        if (!isPaused)
        {
            Time.timeScale = isFastSpeed ? 1.5f : 1f;
        }

        if (speedButtonImage != null)
        {
            speedButtonImage.sprite =
                isFastSpeed ? fastSpeedSprite : normalSpeedSprite;
        }

        Debug.Log("[EscManager] Game Speed: " +
                  (isFastSpeed ? "1.5x" : "1x"));
    }

    // ============================================================
    // RETURN TO MAIN MENU
    // ============================================================

    public void GoToMainMenu()
    {
        Debug.Log("[EscManager] GoToMainMenu called.");

        Time.timeScale = 1f;
        isPaused = false;

        if (pauseMenu != null)
            pauseMenu.SetActive(false);

        if (transitionManager == null)
        {
            transitionManager = FindFirstObjectByType<TransitionManager>();
        }

        if (transitionManager != null)
        {
            Debug.Log("[EscManager] Starting return transition.");

            transitionManager.PlayBackTransition();
        }
        else
        {
            Debug.LogError("[EscManager] Cannot return. TransitionManager missing!");
        }
    }
}
