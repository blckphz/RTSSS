using System;
using UnityEngine;

// The player's settings: volumes, video and the tutorial switch.
//
// They are stored with PlayerPrefs, so they belong to the player and
// the machine, not to a run or a save file. Anything that wants to
// react to a change listens to Changed.
public static class GameSettings
{
    private const string MasterKey = "settings.volume.master";
    private const string MusicKey = "settings.volume.music";
    private const string SfxKey = "settings.volume.sfx";
    private const string TutorialKey = "settings.tutorial";
    private const string FullscreenKey = "settings.video.fullscreen";
    private const string VSyncKey = "settings.video.vsync";
    private const string ScreenShakeKey = "settings.video.screenshake";

    // Raised after any setting changes.
    public static event Action Changed;

    private static bool loaded;

    private static float masterVolume = 1f;
    private static float musicVolume = 1f;
    private static float sfxVolume = 1f;
    private static bool tutorialEnabled = true;
    private static bool fullscreen = true;
    private static bool vSync = true;
    private static float screenShake = 1f;

    // Runs when play mode starts, also when the editor does not
    // reload scripts between plays.
    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        Changed = null;
    }

    private static void EnsureLoaded()
    {
        if (loaded)
            return;

        loaded = true;

        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
        tutorialEnabled = PlayerPrefs.GetInt(TutorialKey, 1) == 1;

        // Without a saved choice, keep whatever the game started with.
        fullscreen = PlayerPrefs.HasKey(FullscreenKey)
            ? PlayerPrefs.GetInt(FullscreenKey) == 1
            : Screen.fullScreen;

        vSync = PlayerPrefs.HasKey(VSyncKey)
            ? PlayerPrefs.GetInt(VSyncKey) == 1
            : QualitySettings.vSyncCount > 0;

        screenShake =
            Mathf.Clamp01(PlayerPrefs.GetFloat(ScreenShakeKey, 1f));
    }

    // ============================================================
    // VIDEO
    // ============================================================

    // Applies the saved video settings when the game starts, but only
    // the ones the player has actually chosen.
    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySavedVideoSettings()
    {
        EnsureLoaded();

        if (PlayerPrefs.HasKey(FullscreenKey))
            ApplyFullscreen();

        if (PlayerPrefs.HasKey(VSyncKey))
            ApplyVSync();
    }

    private static void ApplyFullscreen()
    {
        Screen.fullScreenMode = fullscreen
            ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;
    }

    private static void ApplyVSync()
    {
        QualitySettings.vSyncCount = vSync ? 1 : 0;
    }

    public static bool Fullscreen
    {
        get
        {
            EnsureLoaded();
            return fullscreen;
        }
        set
        {
            EnsureLoaded();

            if (fullscreen == value)
                return;

            fullscreen = value;

            PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
            ApplyFullscreen();
            Changed?.Invoke();
        }
    }

    public static bool VSync
    {
        get
        {
            EnsureLoaded();
            return vSync;
        }
        set
        {
            EnsureLoaded();

            if (vSync == value)
                return;

            vSync = value;

            PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0);
            ApplyVSync();
            Changed?.Invoke();
        }
    }

    // Screen shake strength, 0 (off) to 1 (full). ScreenShaker
    // multiplies every shake by this.
    public static float ScreenShake
    {
        get
        {
            EnsureLoaded();
            return screenShake;
        }
        set
        {
            SetVolume(ref screenShake, value, ScreenShakeKey);
        }
    }

    // ============================================================
    // VOLUME (0 - 1)
    // ============================================================

    public static float MasterVolume
    {
        get
        {
            EnsureLoaded();
            return masterVolume;
        }
        set
        {
            SetVolume(ref masterVolume, value, MasterKey);
        }
    }

    public static float MusicVolume
    {
        get
        {
            EnsureLoaded();
            return musicVolume;
        }
        set
        {
            SetVolume(ref musicVolume, value, MusicKey);
        }
    }

    public static float SfxVolume
    {
        get
        {
            EnsureLoaded();
            return sfxVolume;
        }
        set
        {
            SetVolume(ref sfxVolume, value, SfxKey);
        }
    }

    // Stores a 0-1 slider value.
    private static void SetVolume(ref float field, float value, string key)
    {
        EnsureLoaded();

        value = Mathf.Clamp01(value);

        if (Mathf.Approximately(field, value))
            return;

        field = value;

        PlayerPrefs.SetFloat(key, value);
        Changed?.Invoke();
    }

    // ============================================================
    // TUTORIAL
    // ============================================================

    // True when a new run should start with the tutorial.
    public static bool TutorialEnabled
    {
        get
        {
            EnsureLoaded();
            return tutorialEnabled;
        }
        set
        {
            EnsureLoaded();

            if (tutorialEnabled == value)
                return;

            tutorialEnabled = value;

            PlayerPrefs.SetInt(TutorialKey, value ? 1 : 0);
            Changed?.Invoke();
        }
    }

    // Writes the settings to disk now. Unity also does this when the
    // game quits; call it when a menu closes so nothing is lost if
    // the game is killed.
    public static void Save()
    {
        PlayerPrefs.Save();
    }
}
