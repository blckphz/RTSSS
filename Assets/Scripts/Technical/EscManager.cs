using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class EscManager : MonoBehaviour
{
    [Header("Pause UI")]
    [SerializeField] private GameObject pauseMenu;

    [Header("Input")]
    [SerializeField] private InputActionReference pauseAction;

    [Header("Game Speed")]
    [SerializeField] private Image speedButtonImage;
    [SerializeField] private Sprite normalSpeedSprite;
    [SerializeField] private Sprite fastSpeedSprite;

    [Header("Info UI")]
    [SerializeField] private CanvasJuiceManager canvasJuiceManager;
    [SerializeField] private CanvasInfoManager canvasInfoManager;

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

    [Header("Chromatic Aberration")]
    [SerializeField] private Volume postProcessingVolume;

    [SerializeField] private float chromaticTransitionDuration = 0.5f;

    [Range(0f, 1f)]
    [SerializeField] private float pausedChromaticIntensity = 1f;

    public static bool isPaused = false;

    private bool isFastSpeed = false;
    private bool isReturningToMainMenu = false;

    private ChromaticAberration chromaticAberration;

    private Coroutine chromaticCoroutine;
    private Coroutine mainMenuCoroutine;

    private VolumeProfile runtimeProfile;

    private void PlayUISound(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        if (AudioFXManager.Instance != null)
        {
            AudioFXManager.Instance.Play(clip, volume);
        }
    }

    private void Awake()
    {
        Time.timeScale = 1f;
        isPaused = false;
        isFastSpeed = false;
        isReturningToMainMenu = false;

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
        }

        if (speedButtonImage != null)
        {
            speedButtonImage.sprite = normalSpeedSprite;
        }

        InitializeChromaticAberration();
    }

    private void InitializeChromaticAberration()
    {
        if (postProcessingVolume == null)
        {
            postProcessingVolume =
                FindFirstObjectByType<Volume>();
        }

        if (postProcessingVolume == null)
            return;

        if (postProcessingVolume.profile == null)
            return;

        runtimeProfile =
            Instantiate(postProcessingVolume.profile);

        runtimeProfile.name =
            postProcessingVolume.profile.name + " (Runtime)";

        postProcessingVolume.profile = runtimeProfile;

        if (!runtimeProfile.TryGet(
            out chromaticAberration))
        {
            chromaticAberration =
                runtimeProfile.Add<ChromaticAberration>(true);
        }

        if (chromaticAberration == null)
            return;

        chromaticAberration.active = true;
        chromaticAberration.intensity.overrideState = true;
        chromaticAberration.intensity.value = 0f;
    }

    private void SetChromaticAberration(float targetIntensity)
    {
        if (chromaticAberration == null)
            return;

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

            t = t * t * t;

            chromaticAberration.intensity.value =
                Mathf.Lerp(startIntensity, targetIntensity, t);

            yield return null;
        }

        chromaticAberration.intensity.value =
            targetIntensity;

        chromaticCoroutine = null;
    }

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
        TogglePause();
    }

    public void TogglePause()
    {
        if (isReturningToMainMenu)
            return;

        // Esc with the options open goes back to the pause menu first.
        if (isPaused && CloseOptionsIfOpen())
            return;

        if (isPaused)
            ResumeGame();
        else
            PauseGame();
    }

    public void PauseGame()
    {
        if (isPaused || isReturningToMainMenu)
            return;

        PlayUISound(pauseSound, pauseVolume);

        if (canvasJuiceManager != null)
        {
            canvasJuiceManager.HideInfoBoxImmediate();
        }

        if (canvasInfoManager != null)
        {
            canvasInfoManager.ClearInfo();
        }

        UIManager.ClearSelection();

        SetChromaticAberration(pausedChromaticIntensity);

        isPaused = true;
        Time.timeScale = 0f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(true);
        }
    }

    public void ResumeGame()
    {
        if (!isPaused || isReturningToMainMenu)
            return;

        PlayUISound(resumeSound, resumeVolume);

        // The options panel lives outside the pause menu; left open it
        // would cover the board and swallow every click.
        CloseOptionsIfOpen();

        SetChromaticAberration(0f);

        isPaused = false;

        Time.timeScale = isFastSpeed ? 1.5f : 1f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }
    }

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
    }

    public void GoToMainMenu()
    {
        if (isReturningToMainMenu)
            return;

        PlayUISound(mainMenuSound, mainMenuVolume);

        // The options panel survives scene changes, so close it here.
        CloseOptionsIfOpen();

        isReturningToMainMenu = true;

        isPaused = true;
        Time.timeScale = 0f;

        if (pauseMenu != null)
        {
            pauseMenu.SetActive(false);
        }

        if (chromaticCoroutine != null)
        {
            StopCoroutine(chromaticCoroutine);
            chromaticCoroutine = null;
        }

        mainMenuCoroutine =
            StartCoroutine(ReturnToMainMenuSequence());
    }

    private IEnumerator ReturnToMainMenuSequence()
    {
        yield return TransitionChromaticAberration(0f);

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.value = 0f;
        }

        // Plays the menu transition, and still loads the menu when the
        // transition object is switched off or missing.
        RunFlow.ReturnToMainMenu();

        mainMenuCoroutine = null;
    }

    private void OnDestroy()
    {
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
        }
    }

    private bool CloseOptionsIfOpen()
    {
        if (OptionsMenu.Instance == null || !OptionsMenu.Instance.IsOpen)
            return false;

        OptionsMenu.Instance.CloseOptions();
        return true;
    }

    public void OpenOptionsMenu()
    {
        if (OptionsMenu.Instance != null)
        {
            OptionsMenu.Instance.OpenOptions();
        }
    }
}
