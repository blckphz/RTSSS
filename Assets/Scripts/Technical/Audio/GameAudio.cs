using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Which volume slider an AudioSource follows.
public enum AudioChannel
{
    Sfx,
    Music
}

// The one place volume is controlled.
//
// - Master volume is the AudioListener volume, so it covers every
//   sound in the game.
// - Music and SFX: every AudioSource belongs to one channel. Its own
//   volume (the value set in the inspector) is kept as the "base", and
//   the real volume is base x channel slider.
//
// A script that owns an AudioSource registers it once:
//
//     GameAudio.Register(mySource, AudioChannel.Sfx);
//
// Sources nobody registered are picked up when a scene loads: looping
// ones count as music, the rest as SFX.
//
// For a one-off sound in the world use GameAudio.PlaySfxAtPoint.
public static class GameAudio
{
    private class Entry
    {
        public AudioSource source;
        public AudioChannel channel;
        public float baseVolume;
    }

    private static readonly List<Entry> entries = new List<Entry>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        entries.Clear();

        GameSettings.Changed -= ApplyAll;
        GameSettings.Changed += ApplyAll;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        ApplyAll();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Prune();

        // Runs after every Awake in the new scene, so sources that a
        // script registered itself already have their channel.
        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        for (int i = 0; i < sources.Length; i++)
        {
            if (Find(sources[i]) != null)
                continue;

            Register(
                sources[i],
                sources[i].loop ? AudioChannel.Music : AudioChannel.Sfx);
        }

        ApplyAll();
    }

    // Puts a source on a channel. Safe to call more than once.
    public static void Register(AudioSource source, AudioChannel channel)
    {
        if (source == null)
            return;

        Entry entry = Find(source);

        if (entry == null)
        {
            entry = new Entry
            {
                source = source,
                baseVolume = source.volume
            };

            entries.Add(entry);
        }

        entry.channel = channel;

        Apply(entry);
    }

    // Changes a registered source's own volume (0-1, before the
    // sliders). Use this instead of writing source.volume directly,
    // for example for a music fade.
    public static void SetBaseVolume(AudioSource source, float volume)
    {
        if (source == null)
            return;

        Entry entry = Find(source);

        if (entry == null)
        {
            source.volume = Mathf.Clamp01(volume);
            Register(source, AudioChannel.Sfx);
            return;
        }

        entry.baseVolume = Mathf.Clamp01(volume);

        Apply(entry);
    }

    // A sound at a position in the world, at SFX volume.
    public static void PlaySfxAtPoint(
        AudioClip clip,
        Vector3 position,
        float volume = 1f)
    {
        if (clip == null)
            return;

        // Like AudioSource.PlayClipAtPoint, with a slight random pitch so
        // repeated hits and explosions don't sound identical.
        GameObject go = new GameObject("One shot audio");
        go.transform.position = position;
        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.spatialBlend = 1f;
        source.pitch = Random.Range(1f - WorldPitchVariation, 1f + WorldPitchVariation);
        source.volume = Mathf.Clamp01(volume) * GameSettings.SfxVolume;
        source.Play();
        // Destroy counts scaled time; never count less than real time, so a hit-stop
        // or the fast-speed toggle cannot cut the sound short.
        Object.Destroy(go, clip.length / source.pitch * Mathf.Max(1f, Time.timeScale) + 0.1f);
    }

    private const float WorldPitchVariation = 0.06f;

    public static float GetChannelVolume(AudioChannel channel)
    {
        return channel == AudioChannel.Music
            ? GameSettings.MusicVolume
            : GameSettings.SfxVolume;
    }

    private static void ApplyAll()
    {
        AudioListener.volume = GameSettings.MasterVolume;

        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].source == null)
            {
                entries.RemoveAt(i);
                continue;
            }

            Apply(entries[i]);
        }
    }

    private static void Apply(Entry entry)
    {
        if (entry == null || entry.source == null)
            return;

        entry.source.volume =
            entry.baseVolume * GetChannelVolume(entry.channel);
    }

    private static Entry Find(AudioSource source)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].source == source)
                return entries[i];
        }

        return null;
    }

    // Drops sources that were destroyed with their scene.
    private static void Prune()
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (entries[i].source == null)
                entries.RemoveAt(i);
        }
    }
}
