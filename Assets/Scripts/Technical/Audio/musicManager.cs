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
            return;
        }

        musicSource.loop = true;
        musicSource.playOnAwake = false;

        GameAudio.Register(musicSource, AudioChannel.Music);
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

        if (musicSource.clip == clip && musicSource.isPlaying)
            return;

        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    public void StopMusic()
    {
        if (musicSource == null)
            return;

        musicSource.Stop();
        musicSource.clip = null;
    }

    public void ReturnToMapMusic()
    {
        PlayMapMusic();
    }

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
