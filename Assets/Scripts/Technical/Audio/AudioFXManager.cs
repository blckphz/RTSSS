
using UnityEngine;

public class AudioFXManager : MonoBehaviour
{
    public static AudioFXManager Instance { get; private set; }

    [Header("Audio Source")]
    [SerializeField] private AudioSource audioSource;

    // ============================================================
    // RANDOM PITCH
    // ============================================================

    [Header("Random Pitch")]
    [SerializeField] private bool randomizePitch = true;

    [SerializeField, Range(0f, 0.5f)]
    private float pitchVariation = 0.08f;

    // ============================================================
    // UNIT HOVER
    // ============================================================

    [Header("Unit Hover")]
    [SerializeField] private AudioClip unitHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float unitHoverVolume = 1f;

    // ============================================================
    // CARD HOVER
    // ============================================================

    [Header("Card Hover")]
    [SerializeField] private AudioClip cardHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float cardHoverVolume = 1f;

    [SerializeField] private bool randomizeCardHoverPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardHoverPitchVariation = 0.08f;

    // ============================================================
    // CARD DRAG START
    // ============================================================

    [Header("Card Drag Start")]
    [SerializeField] private AudioClip cardDragStartClip;
    [SerializeField, Range(0f, 1f)]
    private float cardDragStartVolume = 1f;

    [SerializeField] private bool randomizeCardDragPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardDragPitchVariation = 0.08f;

    // ============================================================
    // CARD DRAG CANCEL
    // ============================================================

    [Header("Card Drag Cancel")]
    [SerializeField] private AudioClip cardDragCancelClip;
    [SerializeField, Range(0f, 1f)]
    private float cardDragCancelVolume = 1f;

    [SerializeField] private bool randomizeCardCancelPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardCancelPitchVariation = 0.08f;

    // ============================================================
    // CARD PLACEMENT
    // ============================================================

    [Header("Card Placement")]
    [SerializeField] private AudioClip cardPlacementClip;
    [SerializeField, Range(0f, 1f)]
    private float cardPlacementVolume = 1f;

    [SerializeField] private bool randomizeCardPlacementPitch = true;
    [SerializeField, Range(0f, 0.5f)]
    private float cardPlacementPitchVariation = 0.08f;

    // ============================================================
    // UNIT CLICK
    // ============================================================

    [Header("Unit Click")]
    [SerializeField] private AudioClip unitClickClip;
    [SerializeField, Range(0f, 1f)]
    private float unitClickVolume = 1f;

    // ============================================================
    // ABILITY SELECT
    // ============================================================

    [Header("Ability Select")]
    [SerializeField] private AudioClip abilitySelectClip;
    [SerializeField, Range(0f, 1f)]
    private float abilitySelectVolume = 1f;

    // ============================================================
    // UNIT DESELECT
    // ============================================================

    [Header("Unit Deselect")]
    [SerializeField] private AudioClip unitDeselectClip;
    [SerializeField, Range(0f, 1f)]
    private float unitDeselectVolume = 1f;

    // ============================================================
    // UNIT HEAL
    // ============================================================

    [Header("Unit Heal")]
    [SerializeField] private AudioClip unitHealClip;
    [SerializeField, Range(0f, 1f)]
    private float unitHealVolume = 1f;

    // ============================================================
    // UNIT FOOTSTEP
    // ============================================================

    [Header("Unit Footstep")]
    [SerializeField] private AudioClip unitFootstepClip;
    [SerializeField, Range(0f, 1f)]
    private float unitFootstepVolume = 1f;

    // ============================================================
    // MAP NODE HOVER
    // ============================================================

    [Header("Map Node Hover")]
    [SerializeField] private AudioClip mapNodeHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float mapNodeHoverVolume = 1f;

    // ============================================================
    // LEVEL ENTER
    // ============================================================

    [Header("Level Enter")]
    [SerializeField] private AudioClip levelEnterClip;
    [SerializeField, Range(0f, 1f)]
    private float levelEnterVolume = 1f;

    // ============================================================
    // TURN BANNER
    // ============================================================

    [Header("Turn Banner")]
    [SerializeField] private AudioClip turnBannerClip;
    [SerializeField, Range(0f, 1f)]
    private float turnBannerVolume = 0.8f;

    // ============================================================
    // EXPLOSION
    // ============================================================

    [Header("Explosion")]
    [SerializeField] private AudioClip explosionClip;
    [SerializeField, Range(0f, 1f)]
    private float explosionVolume = 1f;

    // ============================================================
    // UNITY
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

    // ============================================================
    // STANDARD PLAY
    // ============================================================

    public void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null || audioSource == null)
            return;

        float originalPitch = audioSource.pitch;

        if (randomizePitch)
        {
            audioSource.pitch = Random.Range(
                1f - pitchVariation,
                1f + pitchVariation
            );
        }

        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));

        audioSource.pitch = originalPitch;
    }

    // ============================================================
    // CUSTOM RANDOM PITCH PLAYBACK
    // ============================================================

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
            audioSource.pitch = Random.Range(
                1f - variation,
                1f + variation
            );
        }

        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));

        audioSource.pitch = originalPitch;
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
    // CARD DRAG START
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

    // ============================================================
    // CARD DRAG CANCEL
    // ============================================================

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
    // UNIT CLICK
    // ============================================================

    public void PlayUnitClick()
    {
        Play(unitClickClip, unitClickVolume);
    }

    // ============================================================
    // ABILITY SELECT
    // ============================================================

    public void PlayAbilitySelect()
    {
        Play(abilitySelectClip, abilitySelectVolume);
    }

    // ============================================================
    // UNIT DESELECT
    // ============================================================

    public void PlayUnitDeselect()
    {
        Play(unitDeselectClip, unitDeselectVolume);
    }

    // ============================================================
    // UNIT DAMAGE
    // ============================================================

    public void PlayUnitDamage(AudioClip clip, float volume = 1f)
    {
        Play(clip, volume);
    }

    // ============================================================
    // UNIT HEAL
    // ============================================================

    public void PlayUnitHeal()
    {
        Play(unitHealClip, unitHealVolume);
    }

    // ============================================================
    // UNIT FOOTSTEP
    // ============================================================

    public void PlayUnitFootstep()
    {
        Play(unitFootstepClip, unitFootstepVolume);
    }

    // ============================================================
    // MAP NODE HOVER
    // ============================================================

    public void PlayMapNodeHover()
    {
        Play(mapNodeHoverClip, mapNodeHoverVolume);
    }

    // ============================================================
    // LEVEL ENTER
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
}
