
using UnityEngine;

public class AudioFXManager : MonoBehaviour
{
    public static AudioFXManager Instance { get; private set; }

    [Header("Audio Source")]
    [SerializeField]
    private AudioSource audioSource;

    // ============================================================
    // UNIT HOVER
    // ============================================================

    [Header("Unit Hover")]
    [SerializeField] private AudioClip unitHoverClip;
    [SerializeField, Range(0f, 1f)]
    private float unitHoverVolume = 1f;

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
    // ABILITY LAUNCH
    // ============================================================

    [Header("Ability Launch")]
    [SerializeField] private AudioClip abilityLaunchClip;
    [SerializeField, Range(0f, 1f)]
    private float abilityLaunchVolume = 1f;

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

        // Follows the SFX slider in the options menu.
        GameAudio.Register(audioSource, AudioChannel.Sfx);
    }

    // ============================================================
    // PLAY
    // ============================================================

    // Every sound effect goes through here. "volume" is the clip's own
    // loudness (0-1); the SFX and master sliders are applied on top by
    // GameAudio.
    public void Play(AudioClip clip, float volume = 1f)
    {
        if (clip == null || audioSource == null)
            return;

        audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    // ============================================================
    // UNIT HOVER
    // ============================================================

    public void PlayUnitHover()
    {
        Play(unitHoverClip, unitHoverVolume);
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
    // ABILITY LAUNCH
    // ============================================================

    public void PlayAbilityLaunch()
    {
        Play(abilityLaunchClip, abilityLaunchVolume);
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

    // Receives the damage sound directly from HealthManager.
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
}
