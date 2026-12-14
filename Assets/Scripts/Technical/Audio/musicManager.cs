
using UnityEngine;

public class musicManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioSource musicSource;

    [Header("Music")]
    [SerializeField] private AudioClip mapMusic;

    private void Awake()
    {
        if (musicSource == null)
            musicSource = GetComponent<AudioSource>();

        if (musicSource == null)
        {
            Debug.LogError("[MusicManager] No AudioSource found.", this);
            return;
        }

        musicSource.loop = true;
        musicSource.playOnAwake = false;

        GameAudio.Register(musicSource, AudioChannel.Music);
    }

    // ========================================================
    // MAP MUSIC
    // ========================================================

    public void PlayMapMusic()
    {
        if (mapMusic == null)
        {
            Debug.LogWarning("[MusicManager] Map music is not assigned.", this);
            return;
        }

        PlayMusic(mapMusic);
    }

    // ========================================================
    // PLAY MUSIC
    // ========================================================

    public void PlayMusic(AudioClip clip)
    {
        if (musicSource == null || clip == null)
            return;

        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    // ========================================================
    // STOP MUSIC
    // ========================================================

    public void StopMusic()
    {
        if (musicSource == null)
            return;

        musicSource.Stop();
        musicSource.clip = null;
    }

    // ========================================================
    // RETURN TO MAP
    // ========================================================

    public void ReturnToMapMusic()
    {
        PlayMapMusic();
    }

    // ========================================================
    // GETTERS
    // ========================================================

    public bool IsPlaying()
    {
        return musicSource != null && musicSource.isPlaying;
    }

    public AudioClip GetCurrentMusic()
    {
        return musicSource != null ? musicSource.clip : null;
    }

    private void OnDestroy()
    {
        if (musicSource != null)
            musicSource.Stop();
    }
}
