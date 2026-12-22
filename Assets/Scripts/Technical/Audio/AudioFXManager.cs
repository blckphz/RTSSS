using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AudioFXManager : MonoBehaviour
{
    public static AudioFXManager Instance { get; private set; }

    [Header("Audio Source")]
    [SerializeField] private AudioSource audioSource;

    [Header("Random Pitch")]
    [SerializeField] private bool randomizePitch = true;

    [SerializeField, Range(0f, 0.5f)]
    private float pitchVariation = 0.08f;

    [Header("Cursor Enter")]
    [SerializeField] private AudioClip cursorEnterClip;
    [SerializeField, Range(0f, 1f)]
    private float cursorEnterVolume = 0.6f;
    [SerializeField] private bool randomizeCursorEnterPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cursorEnterPitchVariation = 0.06f;

    [Header("Unit Hover")]
    [SerializeField] private AudioClip unitHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float unitHoverVolume = 1f;

    [Header("Card Hover")]
    [SerializeField] private AudioClip cardHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float cardHoverVolume = 1f;
    [SerializeField] private bool randomizeCardHoverPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardHoverPitchVariation = 0.08f;

    [Header("Card Drag Start")]
    [SerializeField] private AudioClip cardDragStartClip;
    [SerializeField, Range(0f, 1f)]
    private float cardDragStartVolume = 1f;
    [SerializeField] private bool randomizeCardDragPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardDragPitchVariation = 0.08f;

    [Header("Card Drag Cancel")]
    [SerializeField] private AudioClip cardDragCancelClip;
    [SerializeField, Range(0f, 1f)]
    private float cardDragCancelVolume = 1f;
    [SerializeField] private bool randomizeCardCancelPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardCancelPitchVariation = 0.08f;

    [Header("Card Placement")]
    [SerializeField] private AudioClip cardPlacementClip;
    [SerializeField, Range(0f, 1f)]
    private float cardPlacementVolume = 1f;
    [SerializeField] private bool randomizeCardPlacementPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardPlacementPitchVariation = 0.08f;

    [Header("Card Tile Hover")]
    [SerializeField] private AudioClip cardTileHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float cardTileHoverVolume = 1f;
    [SerializeField] private bool randomizeCardTileHoverPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardTileHoverPitchVariation = 0.08f;

    [Header("Unit Click")]
    [SerializeField] private AudioClip unitClickClip;
    [SerializeField, Range(0f, 1f)]
    private float unitClickVolume = 1f;

    [Header("Ability Select")]
    [SerializeField] private AudioClip abilitySelectClip;
    [SerializeField, Range(0f, 1f)]
    private float abilitySelectVolume = 1f;

    [Header("Unit Deselect")]
    [SerializeField] private AudioClip unitDeselectClip;
    [SerializeField, Range(0f, 1f)]
    private float unitDeselectVolume = 1f;

    [Header("Unit Heal")]
    [SerializeField] private AudioClip unitHealClip;
    [SerializeField, Range(0f, 1f)]
    private float unitHealVolume = 1f;

    [Header("Unit Footstep")]
    [SerializeField] private AudioClip unitFootstepClip;
    [SerializeField, Range(0f, 1f)]
    private float unitFootstepVolume = 1f;

    [Header("Map Node Hover")]
    [SerializeField] private AudioClip mapNodeHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float mapNodeHoverVolume = 1f;

    [Header("Level Enter")]
    [SerializeField] private AudioClip levelEnterClip;
    [SerializeField, Range(0f, 1f)]
    private float levelEnterVolume = 1f;

    [Header("Transitions")]
    [Tooltip("Plays every time a screen transition starts (map, combat, menu).")]
    [SerializeField] private AudioClip transitionWooshClip;
    [SerializeField, Range(0f, 1f)]
    private float transitionWooshVolume = 0.8f;

    [Header("Static")]
    [SerializeField] private AudioClip staticClip;
    [SerializeField, Range(0f, 1f)]
    private float staticVolume = 0.5f;

    [Header("Turn Banner")]
    [SerializeField] private AudioClip turnBannerClip;
    [SerializeField, Range(0f, 1f)]
    private float turnBannerVolume = 0.8f;

    [Header("Explosion")]
    [SerializeField] private AudioClip explosionClip;
    [SerializeField, Range(0f, 1f)]
    private float explosionVolume = 1f;

    [Header("Typewriter")]
    [SerializeField] private AudioClip typewriterCharacterClip;
    [SerializeField, Range(0f, 1f)]
    private float typewriterCharacterVolume = 0.35f;
    [SerializeField] private bool randomizeTypewriterPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float typewriterPitchVariation = 0.12f;

    [Header("UI Elements")]
    [Tooltip("Every button and toggle in the scene gets these hover and click sounds.")]
    [SerializeField] private bool autoUISounds = true;
    [SerializeField] private AudioClip uiHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float uiHoverVolume = 0.5f;
    [SerializeField] private AudioClip uiClickClip;
    [SerializeField, Range(0f, 1f)]
    private float uiClickVolume = 0.7f;

    [Header("Enemy Hover / Select")]
    [Tooltip("Empty = the Unit Hover sound.")]
    [SerializeField] private AudioClip enemyHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float enemyHoverVolume = 0.7f;
    [Tooltip("Empty = the Unit Click sound.")]
    [SerializeField] private AudioClip enemySelectClip;
    [SerializeField, Range(0f, 1f)]
    private float enemySelectVolume = 0.8f;

    [Header("Main Menu")]
    [SerializeField] private AudioClip newGameClip;
    [SerializeField, Range(0f, 1f)]
    private float newGameVolume = 0.9f;
    [SerializeField] private AudioClip characterNextClip;
    [SerializeField] private AudioClip characterPreviousClip;
    [SerializeField, Range(0f, 1f)]
    private float characterSwitchVolume = 0.75f;

    // A button with its own sound plays it instead of the generic click.
    private int ownSoundFrame = -1;

    private void Awake()
    {
        // The main menu and the game scene each have one. While a scene
        // loads, the old one can still exist: the new scene's takes over.
        // A second one in the same scene removes only itself.
        if (Instance != null && Instance != this &&
            Instance.gameObject.scene == gameObject.scene)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;

        GameAudio.Register(audioSource, AudioChannel.Sfx);
    }

    private void Start()
    {
        if (autoUISounds)
            AddUISounds();
    }

    // Gives every button and toggle in the scene (inactive ones too)
    // the hover and click sounds, once.
    public void AddUISounds()
    {
        Selectable[] selectables = FindObjectsByType<Selectable>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Selectable selectable in selectables)
        {
            if (selectable == null ||
                selectable is InputField ||
                selectable is TMPro.TMP_InputField ||
                selectable is Scrollbar)
                continue;

            if (selectable.GetComponent<UISelectableSound>() == null)
                selectable.gameObject.AddComponent<UISelectableSound>();
        }
    }

    public void PlayUiHover()
    {
        PlayWithRandomPitch(uiHoverClip != null ? uiHoverClip : cursorEnterClip,
            uiHoverVolume, true, 0.05f);
    }

    public void PlayUiClick()
    {
        if (ownSoundFrame == Time.frameCount)
            return;

        PlayWithRandomPitch(uiClickClip, uiClickVolume, true, 0.05f);
    }

    public void PlayEnemyHover()
    {
        if (enemyHoverClip == null)
        {
            PlayUnitHover();
            return;
        }

        PlayWithRandomPitch(enemyHoverClip, enemyHoverVolume, true, 0.06f);
    }

    public void PlayEnemySelect()
    {
        if (enemySelectClip == null)
        {
            PlayUnitClick();
            return;
        }

        PlayWithRandomPitch(enemySelectClip, enemySelectVolume, true, 0.04f);
    }

    public void PlayNewGame()
    {
        ownSoundFrame = Time.frameCount;
        PlayWithRandomPitch(newGameClip, newGameVolume, false, 0f);
    }

    public void PlayCharacterNext()
    {
        ownSoundFrame = Time.frameCount;
        PlayWithRandomPitch(characterNextClip, characterSwitchVolume, true, 0.04f);
    }

    // A character's select sting. Has its own source, so switching
    // again quickly cuts the last sting (and its long reverb) off
    // instead of piling them up.
    private AudioSource stingSource;

    public void PlayCharacterSting(AudioClip clip, float volume)
    {
        if (clip == null || audioSource == null)
            return;

        ownSoundFrame = Time.frameCount;

        if (stingSource == null)
        {
            stingSource = audioSource.gameObject.AddComponent<AudioSource>();
            stingSource.playOnAwake = false;
            stingSource.loop = false;
            stingSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            stingSource.spatialBlend = 0f;
            stingSource.volume = audioSource.volume;
            GameAudio.Register(stingSource, AudioChannel.Sfx);
        }

        stingSource.Stop();
        stingSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    public void PlayCharacterPrevious()
    {
        ownSoundFrame = Time.frameCount;
        PlayWithRandomPitch(
            characterPreviousClip != null ? characterPreviousClip : characterNextClip,
            characterSwitchVolume, true, 0.04f);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void Play(AudioClip clip, float volume = 1f)
    {
        PlayWithRandomPitch(
            clip,
            volume,
            randomizePitch,
            pitchVariation
        );
    }

    private void PlayWithRandomPitch(
        AudioClip clip,
        float volume,
        bool randomize,
        float variation)
    {
        if (clip == null || audioSource == null)
            return;

        if (!randomize || variation <= 0f)
        {
            // The same sound overlapping itself gets quieter instead of
            // louder (see GameAudio.GetOverlapVolume).
            volume = GameAudio.GetOverlapVolume(clip, volume, audioSource.pitch);

            if (volume > 0f)
                audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));

            return;
        }

        // A one-shot follows its source's pitch for as long as it plays,
        // so each varied sound gets its own voice. Setting the pitch on the
        // shared source and resetting it right after undid the variation.
        float pitch = audioSource.pitch * UnityEngine.Random.Range(1f - variation, 1f + variation);

        volume = GameAudio.GetOverlapVolume(clip, volume, pitch);

        if (volume <= 0f)
            return;

        AudioSource voice = NextVoice();
        voice.volume = audioSource.volume;
        voice.pitch = pitch;
        voice.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    // A transition can load another scene halfway through, which would
    // cut off a sound played from this scene's source. The woosh plays
    // from one source that survives scene loads.
    private static AudioSource persistentVoice;

    // Both transitions (the scene one and the map/fight one) have a woosh
    // event, and they can fire together. Only one woosh per transition.
    private static float lastTransitionWooshTime = -10f;
    private const float TransitionWooshCooldown = 0.5f;

    public void PlayTransitionWoosh()
    {
        if (transitionWooshClip == null)
            return;

        if (Time.unscaledTime - lastTransitionWooshTime < TransitionWooshCooldown)
            return;

        lastTransitionWooshTime = Time.unscaledTime;

        if (persistentVoice == null)
        {
            GameObject voiceObject = new GameObject("Transition SFX Voice");
            DontDestroyOnLoad(voiceObject);

            persistentVoice = voiceObject.AddComponent<AudioSource>();
            persistentVoice.playOnAwake = false;
            persistentVoice.spatialBlend = 0f;

            if (audioSource != null)
                persistentVoice.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;

            GameAudio.Register(persistentVoice, AudioChannel.Sfx);
        }

        persistentVoice.PlayOneShot(transitionWooshClip, Mathf.Clamp01(transitionWooshVolume));
    }

    public void PlayStatic()
    {
        PlayWithRandomPitch(staticClip, staticVolume, false, 0f);
    }

    private const int VoiceCount = 6;
    private AudioSource[] voices;
    private int nextVoice;

    private AudioSource NextVoice()
    {
        if (voices == null)
        {
            voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                AudioSource voice = audioSource.gameObject.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
                voice.spatialBlend = audioSource.spatialBlend;
                voice.priority = audioSource.priority;
                voice.bypassEffects = audioSource.bypassEffects;
                voices[i] = voice;
            }
        }

        AudioSource next = voices[nextVoice];
        nextVoice = (nextVoice + 1) % VoiceCount;
        return next;
    }

    public void PlayCursorEnter()
    {
        PlayWithRandomPitch(
            cursorEnterClip,
            cursorEnterVolume,
            randomizeCursorEnterPitch,
            cursorEnterPitchVariation
        );
    }

    public void PlayUnitHover()
    {
        Play(unitHoverClip, unitHoverVolume);
    }

    public void PlayCardHover()
    {
        PlayWithRandomPitch(
            cardHoverClip,
            cardHoverVolume,
            randomizeCardHoverPitch,
            cardHoverPitchVariation
        );
    }

    public void PlayCardDragStart()
    {
        PlayWithRandomPitch(
            cardDragStartClip,
            cardDragStartVolume,
            randomizeCardDragPitch,
            cardDragPitchVariation
        );
    }

    public void PlayCardDragCancel()
    {
        PlayWithRandomPitch(
            cardDragCancelClip,
            cardDragCancelVolume,
            randomizeCardCancelPitch,
            cardCancelPitchVariation
        );
    }

    public void PlayCardPlacement()
    {
        PlayWithRandomPitch(
            cardPlacementClip,
            cardPlacementVolume,
            randomizeCardPlacementPitch,
            cardPlacementPitchVariation
        );
    }

    public void PlayCardTileHover()
    {
        PlayWithRandomPitch(
            cardTileHoverClip,
            cardTileHoverVolume,
            randomizeCardTileHoverPitch,
            cardTileHoverPitchVariation
        );
    }

    public void PlayUnitClick()
    {
        Play(unitClickClip, unitClickVolume);
    }

    public void PlayAbilitySelect()
    {
        Play(abilitySelectClip, abilitySelectVolume);
    }

    public void PlayUnitDeselect()
    {
        Play(unitDeselectClip, unitDeselectVolume);
    }

    public void PlayUnitDamage(AudioClip clip, float volume = 1f)
    {
        Play(clip, volume);
    }

    public void PlayUnitHeal()
    {
        Play(unitHealClip, unitHealVolume);
    }

    public void PlayUnitFootstep()
    {
        Play(unitFootstepClip, unitFootstepVolume);
    }

    public void PlayMapNodeHover()
    {
        Play(mapNodeHoverClip, mapNodeHoverVolume);
    }

    public void PlayLevelEnter()
    {
        Play(levelEnterClip, levelEnterVolume);
    }

    public void PlayTurnBanner()
    {
        Play(turnBannerClip, turnBannerVolume);
    }

    public void PlayExplosion()
    {
        Play(explosionClip, explosionVolume);
    }

    public void PlayTypewriterCharacter()
    {
        PlayWithRandomPitch(
            typewriterCharacterClip,
            typewriterCharacterVolume,
            randomizeTypewriterPitch,
            typewriterPitchVariation
        );
    }
}
