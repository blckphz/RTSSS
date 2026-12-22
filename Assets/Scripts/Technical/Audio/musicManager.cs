using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Plays the music of a scene: the map music, an encounter's music, the
// main menu music.
//
// Music never cuts in or out: switching songs fades the old one out and
// the new one in, and stopping fades out. Fades use real time, so they
// also run while the game is paused. The music volume slider still
// applies (the fades go through GameAudio).
public class musicManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioSource musicSource;

    [Header("Music")]
    [SerializeField] private AudioClip mapMusic;

    [Tooltip("Play the map music as soon as the scene starts (main menu).")]
    [SerializeField] private bool playMapMusicOnStart;

    [Header("Fades")]
    [SerializeField, Min(0f)] private float fadeInDuration = 1.2f;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.8f;

    [Tooltip("Volume of the music before the slider (0-1).")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 1f;

    // The song that is playing or fading in (null while fading out to
    // silence). Used so asking for the same song twice does nothing.
    private AudioClip wantedClip;
    private Coroutine fadeRoutine;
    private float currentVolume;

    private static readonly List<musicManager> instances = new List<musicManager>();

    // Fades out every music player (a scene change is coming: the music
    // shouldn't cut off when the scene unloads).
    public static void FadeOutAllMusic()
    {
        for (int i = 0; i < instances.Count; i++)
        {
            if (instances[i] != null)
                instances[i].StopMusic();
        }
    }

    private void OnEnable()
    {
        if (!instances.Contains(this))
            instances.Add(this);
    }

    private void OnDisable()
    {
        instances.Remove(this);
    }

    private void Awake()
    {
        if (musicSource == null)
            musicSource = GetComponent<AudioSource>();

        if (musicSource == null)
        {
            return;
        }

        musicSource.loop = true;
        musicSource.playOnAwake = false;

        // An empty source set to play on awake starts nothing, but one
        // with a clip would blast it at full volume before any fade.
        if (musicSource.isPlaying && musicSource.clip == null)
            musicSource.Stop();

        GameAudio.Register(musicSource, AudioChannel.Music);

        currentVolume = 0f;
        GameAudio.SetBaseVolume(musicSource, 0f);
    }

    private void Start()
    {
        if (playMapMusicOnStart)
        {
            PlayMapMusic();
        }
        else if (wantedClip == null &&
                 musicSource != null &&
                 musicSource.isPlaying &&
                 musicSource.clip != null)
        {
            // The AudioSource started its own clip (Play On Awake):
            // keep it, but fade it in instead of starting at full volume.
            PlayMusic(musicSource.clip);
        }
    }

    public void PlayMapMusic()
    {
        if (mapMusic == null)
        {
            return;
        }

        PlayMusic(mapMusic);
    }

    public void PlayMusic(AudioClip clip)
    {
        if (musicSource == null || clip == null)
            return;

        // Already playing (or fading in) this song.
        if (wantedClip == clip && musicSource.clip == clip && musicSource.isPlaying)
            return;

        wantedClip = clip;
        StartFade(SwitchTo(clip));
    }

    public void StopMusic()
    {
        if (musicSource == null)
            return;

        wantedClip = null;

        if (!musicSource.isPlaying)
        {
            musicSource.clip = null;
            return;
        }

        StartFade(SwitchTo(null));
    }

    public void ReturnToMapMusic()
    {
        PlayMapMusic();
    }

    public bool IsPlaying()
    {
        return musicSource != null && musicSource.isPlaying && wantedClip != null;
    }

    public AudioClip GetCurrentMusic()
    {
        return musicSource != null ? wantedClip : null;
    }

    private void StartFade(IEnumerator routine)
    {
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);

        // Switched off (scene closing): no coroutine, change right away.
        if (!isActiveAndEnabled)
        {
            SetVolume(0f);

            if (wantedClip == null)
            {
                musicSource.Stop();
                musicSource.clip = null;
            }
            else
            {
                musicSource.clip = wantedClip;
                musicSource.Play();
                SetVolume(musicVolume);
            }

            fadeRoutine = null;
            return;
        }

        fadeRoutine = StartCoroutine(routine);
    }

    // Fades out what is playing (if it is not already the right song),
    // then starts "clip" and fades it in. null = fade out and stop.
    private IEnumerator SwitchTo(AudioClip clip)
    {
        bool sameSong = clip != null && musicSource.clip == clip && musicSource.isPlaying;

        if (!sameSong && musicSource.isPlaying)
        {
            yield return FadeTo(0f, fadeOutDuration);

            musicSource.Stop();
        }

        if (clip == null)
        {
            musicSource.clip = null;
            fadeRoutine = null;
            yield break;
        }

        if (!sameSong)
        {
            musicSource.clip = clip;
            musicSource.loop = true;
            SetVolume(0f);
            musicSource.Play();
        }

        yield return FadeTo(musicVolume, fadeInDuration);

        fadeRoutine = null;
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        float start = currentVolume;

        if (duration <= 0f)
        {
            SetVolume(target);
            yield break;
        }

        // Shorter when it only has part of the way to go.
        float time = duration * Mathf.Abs(target - start) / Mathf.Max(0.0001f, Mathf.Max(musicVolume, start, target));
        float elapsed = 0f;

        while (elapsed < time)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / time);
            t = t * t * (3f - 2f * t);

            SetVolume(Mathf.Lerp(start, target, t));

            yield return null;
        }

        SetVolume(target);
    }

    private void SetVolume(float volume)
    {
        currentVolume = Mathf.Clamp01(volume);

        if (musicSource != null)
            GameAudio.SetBaseVolume(musicSource, currentVolume);
    }

    private void OnDestroy()
    {
        if (musicSource != null)
            musicSource.Stop();
    }
}