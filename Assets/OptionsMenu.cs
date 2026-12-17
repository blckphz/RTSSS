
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

    private bool isInitializingSliders;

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
            optionsPanel.SetActive(false);
    }

    private void OnEnable()
    {
        GameSettings.Changed += UpdateSliders;
    }

    private void OnDisable()
    {
        GameSettings.Changed -= UpdateSliders;
    }

    // ============================================================
    // INITIALIZATION
    // ============================================================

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

    // ============================================================
    // MUSIC VOLUME
    // ============================================================

    public void SetMusicVolume(float value)
    {
        if (isInitializingSliders)
            return;

        GameSettings.MusicVolume = value;
    }

    // ============================================================
    // SFX VOLUME
    // ============================================================

    public void SetSfxVolume(float value)
    {
        if (isInitializingSliders)
            return;

        GameSettings.SfxVolume = value;
    }

    // ============================================================
    // UPDATE SLIDERS
    // ============================================================

    private void UpdateSliders()
    {
        if (musicSlider != null)
            musicSlider.SetValueWithoutNotify(GameSettings.MusicVolume);

        if (sfxSlider != null)
            sfxSlider.SetValueWithoutNotify(GameSettings.SfxVolume);
    }

    // ============================================================
    // OPTIONS PANEL
    // ============================================================

    public void OpenOptions()
    {
        if (optionsPanel == null)
            return;

        UpdateSliders();
        optionsPanel.SetActive(true);
    }

    public void CloseOptions()
    {
        if (optionsPanel == null)
            return;

        optionsPanel.SetActive(false);
        GameSettings.Save();
    }

    public void ToggleOptions()
    {
        if (optionsPanel == null)
            return;

        bool opening = !optionsPanel.activeSelf;

        if (opening)
            UpdateSliders();

        optionsPanel.SetActive(opening);

        if (!opening)
            GameSettings.Save();
    }

    // ============================================================
    // CLEANUP
    // ============================================================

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
