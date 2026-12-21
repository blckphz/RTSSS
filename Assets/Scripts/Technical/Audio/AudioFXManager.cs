using UnityEngine;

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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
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
            audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
            return;
        }

        // A one-shot follows its source's pitch for as long as it plays,
        // so each varied sound gets its own voice. Setting the pitch on the
        // shared source and resetting it right after undid the variation.
        AudioSource voice = NextVoice();
        voice.volume = audioSource.volume;
        voice.pitch = audioSource.pitch * UnityEngine.Random.Range(1f - variation, 1f + variation);
        voice.PlayOneShot(clip, Mathf.Clamp01(volume));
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
