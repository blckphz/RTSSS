using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// The options menu: audio sliders, video settings and the tutorial
// switch. It builds itself in code and lives across scene loads, so
// it needs nothing in any scene.
//
// How it opens:
// - Main menu: an "Options" button and a "Tutorial" checkbox appear in
//   the top right corner.
// - In game: the "Options" button appears while the game is paused.
//
// To use your own button instead, put the OptionsMenuButton component
// on it. The automatic button is then hidden in that scene. The same
// works for the tutorial checkbox with the TutorialToggle component.
//
// From code: OptionsMenu.Open() / OptionsMenu.Close().
public class OptionsMenu : MonoBehaviour
{
    private static OptionsMenu instance;

    private GameObject launcher;
    private GameObject launcherTutorial;
    private GameObject panel;

    private Slider masterSlider;
    private Slider musicSlider;
    private Slider sfxSlider;
    private Slider shakeSlider;

    private TextMeshProUGUI masterValue;
    private TextMeshProUGUI musicValue;
    private TextMeshProUGUI sfxValue;
    private TextMeshProUGUI shakeValue;

    private Toggle fullscreenToggle;
    private Toggle vSyncToggle;
    private Toggle tutorialToggle;
    private Toggle launcherTutorialToggle;

    private bool inMainMenu;
    private bool sceneHasOwnOptionsButton;
    private bool sceneHasOwnTutorialToggle;
    private bool openedWhilePaused;

    // ============================================================
    // STARTUP
    // ============================================================

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();
    }

    private static void EnsureExists()
    {
        if (instance != null)
            return;

        GameObject root = new GameObject("OptionsMenu");
        DontDestroyOnLoad(root);

        instance = root.AddComponent<OptionsMenu>();
        instance.Build();
        instance.RefreshSceneInfo();
        instance.RefreshValues();
    }

    // ============================================================
    // PUBLIC API
    // ============================================================

    public static bool IsOpen =>
        instance != null &&
        instance.panel != null &&
        instance.panel.activeSelf;

    public static void Open()
    {
        EnsureExists();

        instance.openedWhilePaused = EscManager.isPaused;
        instance.RefreshValues();
        instance.panel.SetActive(true);
    }

    public static void Close()
    {
        if (instance == null || instance.panel == null)
            return;

        if (!instance.panel.activeSelf)
            return;

        instance.panel.SetActive(false);

        GameSettings.Save();
    }

    // ============================================================
    // UNITY
    // ============================================================

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        GameSettings.Changed += RefreshValues;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        GameSettings.Changed -= RefreshValues;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A menu left open does not follow you into the next scene.
        Close();
        RefreshSceneInfo();
    }

    private void RefreshSceneInfo()
    {
        inMainMenu =
            FindFirstObjectByType<MainMenuClassSelector>() != null;

        sceneHasOwnOptionsButton =
            FindFirstObjectByType<OptionsMenuButton>(
                FindObjectsInactive.Include) != null;

        sceneHasOwnTutorialToggle =
            FindFirstObjectByType<TutorialToggle>(
                FindObjectsInactive.Include) != null;
    }

    private void Update()
    {
        if (panel == null)
            return;

        bool paused = EscManager.isPaused;
        bool open = panel.activeSelf;

        // Opened from the pause menu: resuming the game closes it.
        if (open && openedWhilePaused && !paused)
        {
            Close();
            open = false;
        }

        bool showLauncher =
            !open &&
            !sceneHasOwnOptionsButton &&
            (inMainMenu || paused);

        if (launcher.activeSelf != showLauncher)
            launcher.SetActive(showLauncher);

        bool showTutorial =
            !open &&
            inMainMenu &&
            !sceneHasOwnTutorialToggle;

        if (launcherTutorial.activeSelf != showTutorial)
            launcherTutorial.SetActive(showTutorial);
    }

    // ============================================================
    // BUILD
    // ============================================================

    private void Build()
    {
        // Above the game UI, below nothing: this is the top layer.
        RuntimeUI.CreateCanvas(gameObject, 6000);

        BuildLauncher();
        BuildPanel();

        launcher.SetActive(false);
        launcherTutorial.SetActive(false);
        panel.SetActive(false);
    }

    private void BuildLauncher()
    {
        Vector2 topRight = new Vector2(1f, 1f);

        Button openButton = RuntimeUI.CreateButton(
            "OptionsButton",
            transform,
            "Options",
            new Vector2(-30f, -30f),
            new Vector2(220f, 60f),
            RuntimeUI.PanelColor,
            Color.white);

        RuntimeUI.Anchor((RectTransform)openButton.transform, topRight);
        openButton.onClick.AddListener(Open);

        launcher = openButton.gameObject;

        Image tutorialBack = RuntimeUI.CreatePanel(
            "TutorialToggle",
            transform,
            new Vector2(-30f, -100f),
            new Vector2(220f, 60f),
            RuntimeUI.PanelColor);

        RuntimeUI.Anchor(tutorialBack.rectTransform, topRight);

        launcherTutorialToggle = RuntimeUI.CreateToggle(
            "Toggle",
            tutorialBack.transform,
            "Tutorial",
            Vector2.zero,
            new Vector2(190f, 40f),
            28f);

        launcherTutorialToggle.onValueChanged.AddListener(
            value => GameSettings.TutorialEnabled = value);

        launcherTutorial = tutorialBack.gameObject;
    }

    private void BuildPanel()
    {
        // Backdrop: dims the game and swallows clicks behind the menu.
        Image backdrop = RuntimeUI.CreatePanel(
            "OptionsPanel",
            transform,
            Vector2.zero,
            Vector2.zero,
            new Color(0f, 0f, 0f, 0.7f));

        RuntimeUI.Stretch(backdrop.rectTransform);
        panel = backdrop.gameObject;

        Image window = RuntimeUI.CreatePanel(
            "Window",
            backdrop.transform,
            Vector2.zero,
            new Vector2(820f, 860f),
            RuntimeUI.PanelColor);

        Transform w = window.transform;

        RuntimeUI.CreateText(
            "Title", w, "Options", 56f,
            new Vector2(0f, 370f), new Vector2(760f, 80f));

        // ---- Audio ----
        CreateSectionTitle(w, "Audio", 295f);

        masterSlider = CreateSliderRow(
            w, "Master volume", 235f, out masterValue);
        musicSlider = CreateSliderRow(
            w, "Music", 175f, out musicValue);
        sfxSlider = CreateSliderRow(
            w, "Sound effects", 115f, out sfxValue);

        masterSlider.onValueChanged.AddListener(
            value => GameSettings.MasterVolume = value);
        musicSlider.onValueChanged.AddListener(
            value => GameSettings.MusicVolume = value);
        sfxSlider.onValueChanged.AddListener(
            value => GameSettings.SfxVolume = value);

        // ---- Video ----
        CreateSectionTitle(w, "Video", 40f);

        fullscreenToggle = CreateToggleRow(w, "Fullscreen", -20f);
        vSyncToggle = CreateToggleRow(w, "VSync", -80f);

        shakeSlider = CreateSliderRow(
            w, "Screen shake", -140f, out shakeValue);

        fullscreenToggle.onValueChanged.AddListener(
            value => GameSettings.Fullscreen = value);
        vSyncToggle.onValueChanged.AddListener(
            value => GameSettings.VSync = value);
        shakeSlider.onValueChanged.AddListener(
            value => GameSettings.ScreenShake = value);

        // ---- Game ----
        CreateSectionTitle(w, "Game", -215f);

        tutorialToggle = CreateToggleRow(
            w, "Show the tutorial on a new run", -275f);

        tutorialToggle.onValueChanged.AddListener(
            value => GameSettings.TutorialEnabled = value);

        Button closeButton = RuntimeUI.CreateButton(
            "CloseButton",
            w,
            "Close",
            new Vector2(0f, -365f),
            new Vector2(300f, 76f),
            RuntimeUI.AccentColor,
            Color.black);

        closeButton.onClick.AddListener(Close);
    }

    private static void CreateSectionTitle(
        Transform parent,
        string title,
        float y)
    {
        TextMeshProUGUI text = RuntimeUI.CreateText(
            title + "Title",
            parent,
            title,
            34f,
            new Vector2(0f, y),
            new Vector2(720f, 50f),
            TextAlignmentOptions.Left);

        text.color = RuntimeUI.AccentColor;
    }

    private static Slider CreateSliderRow(
        Transform parent,
        string label,
        float y,
        out TextMeshProUGUI valueText)
    {
        RuntimeUI.CreateText(
            label + "Label",
            parent,
            label,
            30f,
            new Vector2(-220f, y),
            new Vector2(280f, 50f),
            TextAlignmentOptions.Left);

        Slider slider = RuntimeUI.CreateSlider(
            label + "Slider",
            parent,
            new Vector2(100f, y),
            new Vector2(340f, 40f));

        valueText = RuntimeUI.CreateText(
            label + "Value",
            parent,
            "100%",
            30f,
            new Vector2(320f, y),
            new Vector2(80f, 50f),
            TextAlignmentOptions.Right);

        return slider;
    }

    private static Toggle CreateToggleRow(
        Transform parent,
        string label,
        float y)
    {
        return RuntimeUI.CreateToggle(
            label + "Toggle",
            parent,
            label,
            new Vector2(0f, y),
            new Vector2(720f, 44f));
    }

    // ============================================================
    // VALUES
    // ============================================================

    // Shows the current settings without firing the change events.
    private void RefreshValues()
    {
        if (panel == null)
            return;

        SetSlider(masterSlider, masterValue, GameSettings.MasterVolume);
        SetSlider(musicSlider, musicValue, GameSettings.MusicVolume);
        SetSlider(sfxSlider, sfxValue, GameSettings.SfxVolume);
        SetSlider(shakeSlider, shakeValue, GameSettings.ScreenShake);

        fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        vSyncToggle.SetIsOnWithoutNotify(GameSettings.VSync);

        tutorialToggle.SetIsOnWithoutNotify(
            GameSettings.TutorialEnabled);

        launcherTutorialToggle.SetIsOnWithoutNotify(
            GameSettings.TutorialEnabled);
    }

    private static void SetSlider(
        Slider slider,
        TextMeshProUGUI valueText,
        float value)
    {
        slider.SetValueWithoutNotify(value);

        valueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
