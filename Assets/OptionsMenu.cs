using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class OptionsMenu : MonoBehaviour
{
    public static OptionsMenu Instance { get; private set; }

    [Header("Options Panel")]
    [SerializeField] private GameObject optionsPanel;

    [Header("Volume Sliders")]
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    [Header("Juice")]
    [SerializeField] private float openDuration = 0.28f;
    [SerializeField] private float closeDuration = 0.14f;
    [SerializeField] private float openStartScale = 0.82f;
    [SerializeField] private float openOvershoot = 1.6f;
    [Tooltip("Each row of the panel pops in a little after the one above.")]
    [SerializeField] private float rowStagger = 0.045f;
    [SerializeField] private float rowPopDuration = 0.22f;
    [SerializeField] private float handlePunch = 0.35f;
    [SerializeField] private float handlePunchDuration = 0.18f;
    [Tooltip("Seconds between slider ticks.")]
    [SerializeField] private float sliderTickInterval = 0.08f;

    private bool isInitializingSliders;

    private Coroutine panelRoutine;
    private bool closing;
    private Vector3 panelScale = Vector3.one;
    private Vector3[] rowScales = new Vector3[0];
    private float lastTickTime = -1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        InitializeSliders();

        if (optionsPanel != null)
        {
            RememberScales();
            optionsPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        GameSettings.Changed += UpdateSliders;
    }

    private void OnDisable()
    {
        GameSettings.Changed -= UpdateSliders;
    }

    private void InitializeSliders()
    {
        isInitializingSliders = true;

        if (musicSlider != null)
        {
            musicSlider.minValue = 0f;
            musicSlider.maxValue = 1f;
            musicSlider.value = GameSettings.MusicVolume;

            musicSlider.onValueChanged.AddListener(SetMusicVolume);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.value = GameSettings.SfxVolume;

            sfxSlider.onValueChanged.AddListener(SetSfxVolume);
        }

        isInitializingSliders = false;
    }

    public void SetMusicVolume(float value)
    {
        if (isInitializingSliders)
            return;

        GameSettings.MusicVolume = value;
        SliderJuice(musicSlider, false);
    }

    public void SetSfxVolume(float value)
    {
        if (isInitializingSliders)
            return;

        GameSettings.SfxVolume = value;
        SliderJuice(sfxSlider, true);
    }

    private void UpdateSliders()
    {
        if (musicSlider != null)
            musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);

        if (sfxSlider != null)
            sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
    }

    // Closing counts as closed straight away (the panel only plays out).
    public bool IsOpen => optionsPanel != null && optionsPanel.activeSelf && !closing;

    public void OpenOptions()
    {
        if (optionsPanel == null)
            return;

        UpdateSliders();
        PlayOpen();
    }

    public void CloseOptions()
    {
        if (optionsPanel == null)
            return;

        PlayClose();
        GameSettings.Save();
    }

    public void ToggleOptions()
    {
        if (optionsPanel == null)
            return;

        if (IsOpen)
            CloseOptions();
        else
            OpenOptions();
    }

    // ------------------------------------------------------------
    // Juice. Unscaled time: the options also open from the pause menu.
    // ------------------------------------------------------------

    private void RememberScales()
    {
        Transform panel = optionsPanel.transform;

        panelScale = panel.localScale;
        rowScales = new Vector3[panel.childCount];

        for (int i = 0; i < rowScales.Length; i++)
            rowScales[i] = panel.GetChild(i).localScale;
    }

    private Vector3 RowScale(int index) =>
        index < rowScales.Length ? rowScales[index] : Vector3.one;

    private void PlayOpen()
    {
        StopPanelRoutine();

        closing = false;
        optionsPanel.SetActive(true);

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayUiClick();

        panelRoutine = StartCoroutine(OpenRoutine());
    }

    private void PlayClose()
    {
        if (!optionsPanel.activeSelf || closing)
            return;

        StopPanelRoutine();

        closing = true;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayUiClick();

        panelRoutine = StartCoroutine(CloseRoutine());
    }

    private void StopPanelRoutine()
    {
        if (panelRoutine != null)
        {
            StopCoroutine(panelRoutine);
            panelRoutine = null;
        }

        RestoreScales();
    }

    private IEnumerator OpenRoutine()
    {
        Transform panel = optionsPanel.transform;
        int rows = panel.childCount;

        // Rows start small and pop in one after another.
        for (int i = 0; i < rows; i++)
            panel.GetChild(i).localScale = Vector3.zero;

        float total = Mathf.Max(openDuration, rowStagger * rows + rowPopDuration);

        for (float time = 0f; time < total; time += Time.unscaledDeltaTime)
        {
            float t = openDuration > 0f ? Mathf.Clamp01(time / openDuration) : 1f;
            panel.localScale = panelScale * Mathf.LerpUnclamped(openStartScale, 1f, EaseOutBack(t, openOvershoot));

            for (int i = 0; i < rows; i++)
            {
                float rowT = rowPopDuration > 0f ? Mathf.Clamp01((time - rowStagger * i) / rowPopDuration) : 1f;
                panel.GetChild(i).localScale = RowScale(i) * Mathf.Max(0f, EaseOutBack(rowT, openOvershoot));
            }

            yield return null;
        }

        RestoreScales();
        panelRoutine = null;
    }

    private IEnumerator CloseRoutine()
    {
        Transform panel = optionsPanel.transform;
        Vector3 from = panel.localScale;

        for (float time = 0f; time < closeDuration; time += Time.unscaledDeltaTime)
        {
            float t = Mathf.Clamp01(time / closeDuration);
            panel.localScale = Vector3.LerpUnclamped(from, panelScale * 0.85f, t * t);
            yield return null;
        }

        RestoreScales();
        optionsPanel.SetActive(false);
        closing = false;
        panelRoutine = null;
    }

    private void RestoreScales()
    {
        if (optionsPanel == null)
            return;

        Transform panel = optionsPanel.transform;
        panel.localScale = panelScale;

        for (int i = 0; i < panel.childCount; i++)
            panel.GetChild(i).localScale = RowScale(i);
    }

    // A slider moved: its handle punches and a soft tick plays.
    private void SliderJuice(Slider slider, bool sfx)
    {
        if (slider == null || !isActiveAndEnabled)
            return;

        if (Time.unscaledTime - lastTickTime < sliderTickInterval)
            return;

        lastTickTime = Time.unscaledTime;

        if (slider.handleRect != null)
            StartCoroutine(PunchRoutine(slider.handleRect));

        if (AudioFXManager.Instance == null)
            return;

        // The SFX slider plays a click at the new volume, so you hear it.
        if (sfx)
            AudioFXManager.Instance.PlayUiClick();
        else
            AudioFXManager.Instance.PlayUiHover();
    }

    private IEnumerator PunchRoutine(RectTransform handle)
    {
        for (float time = 0f; time < handlePunchDuration; time += Time.unscaledDeltaTime)
        {
            if (handle == null)
                yield break;

            float t = Mathf.Clamp01(time / handlePunchDuration);
            handle.localScale = Vector3.one * (1f + handlePunch * Mathf.Sin(t * Mathf.PI) * (1f - t));
            yield return null;
        }

        if (handle != null)
            handle.localScale = Vector3.one;
    }

    private static float EaseOutBack(float t, float overshoot)
    {
        t -= 1f;
        return t * t * ((overshoot + 1f) * t + overshoot) + 1f;
    }

    private void OnDestroy()
    {
        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(SetMusicVolume);

        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(SetSfxVolume);

        if (Instance == this)
            Instance = null;
    }
}
