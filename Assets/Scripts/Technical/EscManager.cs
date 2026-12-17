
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

    // ============================================================
    // PAUSE AUDIO
    // ============================================================

    [Header("Pause Audio")]
    [SerializeField] private AudioClip pauseSound;
    [SerializeField, Range(0f, 1f)]
    private float pauseVolume = 1f;

    [Header("Resume Audio")]
    [SerializeField] private AudioClip resumeSound;
    [SerializeField, Range(0f, 1f)]
    private float resumeVolume = 1f;

    [Header("Main Menu Audio")]
    [SerializeField] private AudioClip mainMenuSound;
    [SerializeField, Range(0f, 1f)]
    private float mainMenuVolume = 1f;

    // ============================================================
    // CHROMATIC ABERRATION
    // ============================================================

    [Header("Chromatic Aberration")]
    [SerializeField] private Volume postProcessingVolume;

    [SerializeField] private float chromaticTransitionDuration = 0.5f;

    [Range(0f, 1f)]
    [SerializeField] private float pausedChromaticIntensity = 1f;

    // ============================================================
    // DEBUG
    // ============================================================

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
    // AUDIO
    // ============================================================

    private void PlayUISound(AudioClip clip, float volume)
    {
        if (clip == null)
        {
            LogWarning("UI audio clip is not assigned!");
            return;
        }

        if (AudioFXManager.Instance != null)
        {
            AudioFXManager.Instance.Play(clip, volume);
        }
        else
        {
            LogWarning("AudioFXManager instance not found!");
        }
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

        if (canvasJuiceManager == null)
        {
            canvasJuiceManager =
                FindFirstObjectByType<CanvasJuiceManager>();
        }

        if (canvasInfoManager == null)
        {
            canvasInfoManager =
                FindFirstObjectByType<CanvasInfoManager>();
        }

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
            postProcessingVolume =
                FindFirstObjectByType<Volume>();
        }

        if (postProcessingVolume == null)
        {
            LogError("No Volume found in the scene!");
            return;
        }

        if (postProcessingVolume.profile == null)
        {
            LogError("Volume Profile is missing!");
            return;
        }

        runtimeProfile =
            Instantiate(postProcessingVolume.profile);

        runtimeProfile.name =
            postProcessingVolume.profile.name + " (Runtime)";

        postProcessingVolume.profile = runtimeProfile;

        if (!runtimeProfile.TryGet(
            out chromaticAberration))
        {
            LogWarning(
                "Chromatic Aberration not found. Adding override..."
            );

            chromaticAberration =
                runtimeProfile.Add<ChromaticAberration>(true);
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
    }

    // ============================================================
    // CHROMATIC ABERRATION TRANSITION
    // ============================================================

    private void SetChromaticAberration(float targetIntensity)
    {
        if (chromaticAberration == null)
        {
            LogWarning(
                "Cannot change Chromatic Aberration: override missing."
            );
            return;
        }

        if (chromaticCoroutine != null)
        {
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

        Log("Chromatic Aberration transition started.");

        if (chromaticTransitionDuration <= 0f)
        {
            chromaticAberration.intensity.value =
                targetIntensity;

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
        }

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
            return;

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
            return;

        Log("Pausing game...");

        // PLAY PAUSE SOUND
        PlayUISound(pauseSound, pauseVolume);

        if (canvasJuiceManager != null)
        {
            canvasJuiceManager.HideInfoBoxImmediate();
        }

        if (canvasInfoManager != null)
        {
            canvasInfoManager.ClearInfo();
        }

        // Clear all selections.
        UIManager.ClearSelection();

        // Start Chromatic Aberration transition.
        SetChromaticAberration(pausedChromaticIntensity);

        isPaused = true;
        Time.timeScale = 0f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(true);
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
            return;

        Log("Resuming game...");

        // PLAY RESUME SOUND
        PlayUISound(resumeSound, resumeVolume);

        // Reset Chromatic Aberration.
        SetChromaticAberration(0f);

        isPaused = false;

        Time.timeScale = isFastSpeed ? 1.5f : 1f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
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
        {
            Time.timeScale = isFastSpeed ? 1.5f : 1f;
        }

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

        // PLAY MAIN MENU SOUND
        PlayUISound(mainMenuSound, mainMenuVolume);

        isReturningToMainMenu = true;

        // Keep the game paused during reverse animation.
        isPaused = true;
        Time.timeScale = 0f;

        // Hide pause menu.
        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        // Stop previous Chromatic Aberration animation.
        if (chromaticCoroutine != null)
        {
            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;
        }

        // Start return sequence.
        mainMenuCoroutine =
            StartCoroutine(ReturnToMainMenuSequence());
    }

    // ============================================================
    // MAIN MENU RETURN SEQUENCE
    // ============================================================

    private IEnumerator ReturnToMainMenuSequence()
    {
        Log("Starting reverse Chromatic Aberration animation.");

        // Animate from current intensity back to zero.
        yield return TransitionChromaticAberration(0f);

        Log("Reverse Chromatic Aberration animation completed.");

        // Make absolutely sure intensity is reset.
        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = 0f;
        }

        // Restore time scale for scene transition.
        Time.timeScale = 1f;

        Log("Time scale restored. Starting scene transition.");

        // Find TransitionManager if necessary.
        if (transitionManager == null)
        {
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
                "Cannot return to Main Menu. TransitionManager missing!"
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

    public void OpenOptionsMenu()
    {
        if (OptionsMenu.Instance != null)
        {
            OptionsMenu.Instance.OpenOptions();
        }
        else
        {
            Debug.LogWarning("[EscManager] OptionsMenu instance not found!");
        }
    }


}
