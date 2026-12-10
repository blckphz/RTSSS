
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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

    [Header("Info UI")]
    [SerializeField] private CanvasJuiceManager canvasJuiceManager;
    [SerializeField] private CanvasInfoManager canvasInfoManager;

    [Header("Chromatic Aberration")]
    [SerializeField] private Volume postProcessingVolume;

    [SerializeField] private float chromaticTransitionDuration = 0.5f;

    [Range(0f, 1f)]
    [SerializeField] private float pausedChromaticIntensity = 1f;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = true;

    // ============================================================
    // INTERNAL
    // ============================================================

    public static bool isPaused = false;

    private bool isFastSpeed = false;
    private bool isReturningToMainMenu = false;

    private ChromaticAberration chromaticAberration;

    private Coroutine chromaticCoroutine;
    private Coroutine mainMenuCoroutine;

    private VolumeProfile runtimeProfile;

    // ============================================================
    // DEBUG HELPERS
    // ============================================================

    private void Log(string message)
    {
        if (enableDebugLogs)
            Debug.Log("[EscManager] " + message, this);
    }

    private void LogWarning(string message)
    {
        if (enableDebugLogs)
            Debug.LogWarning("[EscManager] " + message, this);
    }

    private void LogError(string message)
    {
        Debug.LogError("[EscManager] " + message, this);
    }

    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        Log("Awake started.");

        Time.timeScale = 1f;
        isPaused = false;
        isFastSpeed = false;
        isReturningToMainMenu = false;

        Log("Game time scale reset to 1.");

        transitionManager =
            FindFirstObjectByType<TransitionManager>();

        if (transitionManager == null)
            LogWarning("TransitionManager not found!");
        else
            Log("TransitionManager found.");

        if (canvasJuiceManager == null)
        {
            canvasJuiceManager =
                FindFirstObjectByType<CanvasJuiceManager>();
        }

        if (canvasJuiceManager == null)
            LogWarning("CanvasJuiceManager not found!");
        else
            Log("CanvasJuiceManager found.");

        if (canvasInfoManager == null)
        {
            canvasInfoManager =
                FindFirstObjectByType<CanvasInfoManager>();
        }

        if (canvasInfoManager == null)
            LogWarning("CanvasInfoManager not found!");
        else
            Log("CanvasInfoManager found.");

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
            Log("Pause menu initialized.");
        }
        else
        {
            LogWarning("Pause Menu is not assigned!");
        }

        if (speedButtonImage != null)
        {
            speedButtonImage.sprite = normalSpeedSprite;
            Log("Speed button initialized to normal speed.");
        }

        InitializeChromaticAberration();

        Log("Awake completed.");
    }

    // ============================================================
    // CHROMATIC ABERRATION INITIALIZATION
    // ============================================================

    private void InitializeChromaticAberration()
    {
        Log("Initializing Chromatic Aberration...");

        if (postProcessingVolume == null)
        {
            Log("No Volume assigned. Searching scene...");

            postProcessingVolume =
                FindFirstObjectByType<Volume>();
        }

        if (postProcessingVolume == null)
        {
            LogError("No Volume found in the scene!");
            return;
        }

        Log("Volume found: " + postProcessingVolume.name);

        if (postProcessingVolume.profile == null)
        {
            LogError("Volume Profile is missing!");
            return;
        }

        Log("Original Volume Profile found: " +
            postProcessingVolume.profile.name);

        runtimeProfile =
            Instantiate(postProcessingVolume.profile);

        runtimeProfile.name =
            postProcessingVolume.profile.name + " (Runtime)";

        postProcessingVolume.profile = runtimeProfile;

        Log("Runtime Volume Profile created successfully.");

        if (!runtimeProfile.TryGet(
            out chromaticAberration))
        {
            LogWarning(
                "Chromatic Aberration not found. Adding override..."
            );

            chromaticAberration =
                runtimeProfile.Add<ChromaticAberration>(true);

            Log("Chromatic Aberration added successfully.");
        }
        else
        {
            Log("Chromatic Aberration override found.");
        }

        if (chromaticAberration == null)
        {
            LogError("Chromatic Aberration initialization failed!");
            return;
        }

        chromaticAberration.active = true;
        chromaticAberration.intensity.overrideState = true;
        chromaticAberration.intensity.value = 0f;

        Log("Chromatic Aberration ready.");
        Log("Initial intensity: 0%");
        Log("Target pause intensity: " +
            (pausedChromaticIntensity * 100f) + "%");
    }

    // ============================================================
    // CHROMATIC ABERRATION TRANSITION
    // ============================================================

    private void SetChromaticAberration(float targetIntensity)
    {
        if (chromaticAberration == null)
        {
            LogWarning(
                "Cannot change Chromatic Aberration: override is missing."
            );
            return;
        }

        Log("Starting Chromatic Aberration transition.");
        Log("Current intensity: " +
            (chromaticAberration.intensity.value * 100f) + "%");

        Log("Target intensity: " +
            (targetIntensity * 100f) + "%");

        if (chromaticCoroutine != null)
        {
            Log("Stopping previous Chromatic Aberration transition.");

            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;
        }

        chromaticCoroutine =
            StartCoroutine(
                TransitionChromaticAberration(targetIntensity)
            );
    }

    private IEnumerator TransitionChromaticAberration(
        float targetIntensity)
    {
        float startIntensity =
            chromaticAberration.intensity.value;

        float elapsed = 0f;

        Log("Chromatic Aberration coroutine started.");

        if (chromaticTransitionDuration <= 0f)
        {
            chromaticAberration.intensity.value =
                targetIntensity;

            Log("Transition duration is zero. Intensity set instantly.");

            chromaticCoroutine = null;
            yield break;
        }

        while (elapsed < chromaticTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / chromaticTransitionDuration
            );

            // Ease-in cubic: slow start, faster finish.
            t = t * t * t;

            chromaticAberration.intensity.value =
                Mathf.Lerp(startIntensity, targetIntensity, t);

            yield return null;
        }

        chromaticAberration.intensity.value =
            targetIntensity;

        Log("Chromatic Aberration transition completed.");
        Log("Final intensity: " +
            (targetIntensity * 100f) + "%");

        chromaticCoroutine = null;
    }

    // ============================================================
    // INPUT
    // ============================================================

    private void OnEnable()
    {
        Log("OnEnable called.");

        if (pauseAction != null)
        {
            pauseAction.action.Enable();
            pauseAction.action.performed += OnPausePressed;

            Log("Pause input action enabled and subscribed.");
        }
        else
        {
            LogWarning("Pause Action is not assigned!");
        }
    }

    private void OnDisable()
    {
        Log("OnDisable called.");

        if (pauseAction != null)
        {
            pauseAction.action.performed -= OnPausePressed;
            pauseAction.action.Disable();

            Log("Pause input action unsubscribed.");
        }

        if (chromaticCoroutine != null)
        {
            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;

            Log("Chromatic Aberration coroutine stopped.");
        }

        if (mainMenuCoroutine != null)
        {
            StopCoroutine(mainMenuCoroutine);
            mainMenuCoroutine = null;

            Log("Main Menu coroutine stopped.");
        }
    }

    private void OnPausePressed(
        InputAction.CallbackContext context)
    {
        Log("ESC / Pause input received.");

        TogglePause();
    }

    // ============================================================
    // TOGGLE PAUSE
    // ============================================================

    public void TogglePause()
    {
        if (isReturningToMainMenu)
        {
            Log("Pause input ignored. Returning to Main Menu.");
            return;
        }

        Log("TogglePause called. Current state: " +
            (isPaused ? "PAUSED" : "RUNNING"));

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
        if (isPaused || isReturningToMainMenu)
        {
            LogWarning("PauseGame ignored.");
            return;
        }

        Log("Pausing game...");

        if (canvasJuiceManager != null)
        {
            canvasJuiceManager.HideInfoBoxImmediate();
            Log("Info box hidden immediately.");
        }
        else
        {
            LogWarning("CanvasJuiceManager unavailable.");
        }

        if (canvasInfoManager != null)
        {
            canvasInfoManager.ClearInfo();
            Log("Character info, ability info and highlights cleared.");
        }
        else
        {
            LogWarning("CanvasInfoManager unavailable.");
        }

        // Nothing stays selected, so no previews follow the mouse.
        UIManager.ClearSelection();

        SetChromaticAberration(pausedChromaticIntensity);

        isPaused = true;
        Time.timeScale = 0f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(true);
            Log("Pause menu activated.");
        }

        Log("GAME PAUSED.");
        Log("Time scale: " + Time.timeScale);
    }

    // ============================================================
    // RESUME
    // ============================================================

    public void ResumeGame()
    {
        if (!isPaused || isReturningToMainMenu)
        {
            LogWarning("ResumeGame ignored.");
            return;
        }

        Log("Resuming game...");

        SetChromaticAberration(0f);

        isPaused = false;

        Time.timeScale = isFastSpeed ? 1.5f : 1f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
            Log("Pause menu deactivated.");
        }

        Log("GAME RESUMED.");
        Log("Time scale: " + Time.timeScale);
    }

    // ============================================================
    // GAME SPEED
    // ============================================================

    public void ToggleGameSpeed()
    {
        isFastSpeed = !isFastSpeed;

        if (!isPaused)
            Time.timeScale = isFastSpeed ? 1.5f : 1f;

        if (speedButtonImage != null)
        {
            speedButtonImage.sprite =
                isFastSpeed ? fastSpeedSprite : normalSpeedSprite;
        }

        Log("Game speed toggled.");
        Log("Fast speed: " + isFastSpeed);
        Log("Current time scale: " + Time.timeScale);
    }

    // ============================================================
    // RETURN TO MAIN MENU
    // ============================================================

    public void GoToMainMenu()
    {
        if (isReturningToMainMenu)
        {
            LogWarning("Already returning to Main Menu.");
            return;
        }

        Log("GoToMainMenu called.");

        isReturningToMainMenu = true;

        // Keep the game paused during the reverse animation.
        isPaused = true;
        Time.timeScale = 0f;

        // Hide pause menu.
        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
            Log("Pause menu deactivated.");
        }

        // Stop any currently running chromatic animation.
        if (chromaticCoroutine != null)
        {
            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;

            Log("Previous Chromatic Aberration animation stopped.");
        }

        // Start the complete return sequence.
        mainMenuCoroutine =
            StartCoroutine(ReturnToMainMenuSequence());
    }

    // ============================================================
    // MAIN MENU RETURN SEQUENCE
    // ============================================================

    private IEnumerator ReturnToMainMenuSequence()
    {
        Log("Starting reverse Chromatic Aberration animation.");

        // Animate from the CURRENT intensity back to zero.
        // This works even when Time.timeScale is zero.
        yield return TransitionChromaticAberration(0f);

        Log("Reverse Chromatic Aberration animation completed.");

        // Make absolutely sure intensity is reset.
        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = 0f;
        }

        // Restore time scale so the scene transition can play.
        Time.timeScale = 1f;

        Log("Time scale restored. Starting scene transition.");

        // Find TransitionManager if necessary.
        if (transitionManager == null)
        {
            Log("Searching for TransitionManager...");

            transitionManager =
                FindFirstObjectByType<TransitionManager>();
        }

        if (transitionManager != null)
        {
            Log("TransitionManager found. Starting transition.");

            transitionManager.PlayBackTransition();
        }
        else
        {
            LogError(
                "Cannot return to main menu. TransitionManager missing!"
            );
        }

        mainMenuCoroutine = null;
    }

    // ============================================================
    // CLEANUP
    // ============================================================

    private void OnDestroy()
    {
        Log("OnDestroy called.");

        if (chromaticCoroutine != null)
        {
            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;
        }

        if (mainMenuCoroutine != null)
        {
            StopCoroutine(mainMenuCoroutine);
            mainMenuCoroutine = null;
        }

        if (runtimeProfile != null)
        {
            Destroy(runtimeProfile);
            runtimeProfile = null;

            Log("Runtime Volume Profile destroyed.");
        }
    }
}
