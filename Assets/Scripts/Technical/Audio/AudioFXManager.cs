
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

    // ============================================================
    // AWAKE
    // ============================================================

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

    // ============================================================
    // GENERAL AUDIO
    // ============================================================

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

        float originalPitch = audioSource.pitch;

        if (randomize)
        {
            audioSource.pitch = UnityEngine.Random.Range(
                1f - variation,
                1f + variation
            );
        }

        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));

        audioSource.pitch = originalPitch;
    }

    // ============================================================
    // CURSOR ENTER
    // ============================================================

    public void PlayCursorEnter()
    {
        PlayWithRandomPitch(
            cursorEnterClip,
            cursorEnterVolume,
            randomizeCursorEnterPitch,
            cursorEnterPitchVariation
        );
    }

    // ============================================================
    // UNIT HOVER
    // ============================================================

    public void PlayUnitHover()
    {
        Play(unitHoverClip, unitHoverVolume);
    }

    // ============================================================
    // CARD HOVER
    // ============================================================

    public void PlayCardHover()
    {
        PlayWithRandomPitch(
            cardHoverClip,
            cardHoverVolume,
            randomizeCardHoverPitch,
            cardHoverPitchVariation
        );
    }

    // ============================================================
    // CARD DRAG
    // ============================================================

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

    // ============================================================
    // CARD PLACEMENT
    // ============================================================

    public void PlayCardPlacement()
    {
        PlayWithRandomPitch(
            cardPlacementClip,
            cardPlacementVolume,
            randomizeCardPlacementPitch,
            cardPlacementPitchVariation
        );
    }

    // ============================================================
    // CARD TILE HOVER
    // ============================================================

    public void PlayCardTileHover()
    {
        PlayWithRandomPitch(
            cardTileHoverClip,
            cardTileHoverVolume,
            randomizeCardTileHoverPitch,
            cardTileHoverPitchVariation
        );
    }

    // ============================================================
    // UNIT INTERACTIONS
    // ============================================================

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

    // ============================================================
    // MAP
    // ============================================================

    public void PlayMapNodeHover()
    {
        Play(mapNodeHoverClip, mapNodeHoverVolume);
    }

    // ============================================================
    // LEVEL
    // ============================================================

    public void PlayLevelEnter()
    {
        Play(levelEnterClip, levelEnterVolume);
    }

    // ============================================================
    // TURN BANNER
    // ============================================================

    public void PlayTurnBanner()
    {
        Play(turnBannerClip, turnBannerVolume);
    }

    // ============================================================
    // EXPLOSION
    // ============================================================

    public void PlayExplosion()
    {
        Play(explosionClip, explosionVolume);
    }

    // ============================================================
    // TYPEWRITER
    // ============================================================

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
