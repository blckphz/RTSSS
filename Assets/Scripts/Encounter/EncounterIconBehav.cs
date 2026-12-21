
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

public class IconBehav :
    MonoBehaviour,
    IPointerClickHandler,
    IPointerEnterHandler,
    IPointerExitHandler
{
    // ============================================================
    // GLOBAL INTERACTION LOCK
    // ============================================================

    private static bool interactionBlocked;
    public static bool InteractionBlocked => interactionBlocked;
    public static event System.Action<bool> InteractionChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInteraction()
    {
        interactionBlocked = false;
        InteractionChanged = null;
    }

    public static void SetInteractionBlocked(bool blocked)
    {
        interactionBlocked = blocked;
        InteractionChanged?.Invoke(!blocked);
    }

    // ============================================================
    // ENCOUNTER
    // ============================================================

    [Header("Encounter")]
    [SerializeField] private EncounterDefinition encounter;
    [SerializeField] private EncounterManager encounterManager;

    // ============================================================
    // MAP
    // ============================================================

    [Header("Map")]
    [SerializeField] private LevelMapManager mapManager;

    // ============================================================
    // NODE STATE
    // ============================================================

    [Header("Node State")]
    [SerializeField] private bool isUnlocked;
    [SerializeField] private bool isCompleted;

    [Header("Tooltip")]
    [SerializeField] private tooltipManager tooltipManager;

    // ============================================================
    // VISUALS
    // ============================================================

    [Header("Visuals")]
    [SerializeField] private GameObject lockedVisual;
    [SerializeField] private GameObject unlockedVisual;
    [SerializeField] private GameObject completedVisual;

    // ============================================================
    // HOVER ANIMATION
    // ============================================================

    [Header("Hover Animation")]
    [SerializeField] private float hoverScale = 1.15f;
    [SerializeField] private float hoverSpeed = 8f;

    // ============================================================
    // CLICK ANIMATION
    // ============================================================

    [Header("Click Animation")]
    [SerializeField] private float clickScale = 1.3f;
    [SerializeField] private float clickDuration = 0.12f;

    // ============================================================
    // TRANSITION
    // ============================================================

    [Header("Transition")]
    [SerializeField] private transitionGameManager transitionManager;

    // ============================================================
    // AUDIO
    // ============================================================

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;

    // ============================================================
    // INTERNAL
    // ============================================================

    private bool clickedThisFrame;
    private Vector3 originalScale;
    private Coroutine scaleCoroutine;
    private bool isHovering;

    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        originalScale = transform.localScale;

        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (mapManager == null)
            mapManager = FindAnyObjectByType<LevelMapManager>();

        if (transitionManager == null)
            transitionManager = FindAnyObjectByType<transitionGameManager>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        GameAudio.Register(audioSource, AudioChannel.Sfx);
    }

    // ============================================================
    // START
    // ============================================================

    private void Start()
    {
        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (mapManager == null)
            mapManager = FindAnyObjectByType<LevelMapManager>();

        if (transitionManager == null)
            transitionManager = FindAnyObjectByType<transitionGameManager>();

        RefreshVisuals();
    }

    // ============================================================
    // UPDATE
    // ============================================================

    private void Update()
    {
        if (!interactionBlocked || !isHovering)
            return;

        isHovering = false;

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }

        transform.localScale = originalScale;

        if ((mapManager == null || !mapManager.Inspect(this, false)) && tooltipManager != null)
            tooltipManager.HideTooltip();
    }

    // ============================================================
    // POINTER CLICK
    // ============================================================

    public void OnPointerClick(PointerEventData eventData)
    {
        if (interactionBlocked || EscManager.isPaused ||
            eventData.button != PointerEventData.InputButton.Left)
            return;

        StartLevel();
    }

    // ============================================================
    // MOUSE CLICK
    // ============================================================

    private void OnMouseDown()
    {
        if (interactionBlocked || EscManager.isPaused)
            return;

        StartLevel();
    }

    // ============================================================
    // POINTER ENTER
    // ============================================================

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (interactionBlocked || EscManager.isPaused)
            return;

        isHovering = true;

        StartScaleAnimation(originalScale * hoverScale);

        if (mapManager == null || !mapManager.Inspect(this, true))
        {
            if (tooltipManager == null)
                tooltipManager = FindAnyObjectByType<tooltipManager>();
            if (tooltipManager != null && encounter != null)
                tooltipManager.ShowEncounterTooltip(encounter);
        }

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayMapNodeHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;

        if ((mapManager == null || !mapManager.Inspect(this, false)) && tooltipManager != null)
            tooltipManager.HideTooltip();

        if (isActiveAndEnabled)
            StartScaleAnimation(originalScale);
    }

    // ============================================================
    // START LEVEL
    // ============================================================

    public void StartLevel()
    {
        if (interactionBlocked || (transitionManager != null && transitionManager.IsTransitionPlaying))
            return;

        if (clickedThisFrame)
            return;

        clickedThisFrame = true;

        CancelInvoke(nameof(ResetClickGuard));

        Invoke(nameof(ResetClickGuard), 0.15f);

        if (!isUnlocked || isCompleted)
            return;

        if (encounter == null)
        {
            Debug.LogError("[IconBehav] Encounter is missing!", this);
            return;
        }

        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (encounterManager == null)
        {
            Debug.LogError("[IconBehav] EncounterManager was not found!", this);
            return;
        }

        if (encounterManager.IsEncounterRunning())
        {
            Debug.LogWarning("[IconBehav] An encounter is already running.", this);
            return;
        }

        if (mapManager == null)
            mapManager = FindAnyObjectByType<LevelMapManager>();

        if (mapManager == null)
        {
            Debug.LogError("[IconBehav] LevelMapManager was not found!", this);
            return;
        }

        if (!mapManager.SetCurrentNode(this))
            return;

        encounterManager.SetCurrentEncounter(encounter);

        PlayClickSound();

        StartCoroutine(ClickPop());

        if (transitionManager == null)
            transitionManager = FindAnyObjectByType<transitionGameManager>();

        if (transitionManager == null)
        {
            Debug.LogError("[IconBehav] transitionGameManager was not found!", this);
            return;
        }

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayLevelEnter();

        transitionManager.TransitionPeakProcess();
    }

    // ============================================================
    // CLICK GUARD RESET
    // ============================================================

    private void ResetClickGuard()
    {
        clickedThisFrame = false;
    }

    // ============================================================
    // HOVER SCALE ANIMATION
    // ============================================================

    private void StartScaleAnimation(Vector3 targetScale)
    {
        if (scaleCoroutine != null)
            StopCoroutine(scaleCoroutine);

        scaleCoroutine = StartCoroutine(ScaleTo(targetScale));
    }

    private IEnumerator ScaleTo(Vector3 targetScale)
    {
        Vector3 startScale = transform.localScale;

        float time = 0f;

        while (time < 1f)
        {
            time += Time.unscaledDeltaTime * hoverSpeed;

            float t = Mathf.SmoothStep(0f, 1f, time);

            transform.localScale = Vector3.Lerp(
                startScale,
                targetScale,
                t
            );

            yield return null;
        }

        transform.localScale = targetScale;

        scaleCoroutine = null;
    }

    // ============================================================
    // CLICK POP ANIMATION
    // ============================================================

    private IEnumerator ClickPop()
    {
        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }

        Vector3 startScale = transform.localScale;

        Vector3 bigScale = originalScale * clickScale;
        Vector3 smallScale = originalScale * 0.9f;

        float time = 0f;

        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / clickDuration;

            float t = Mathf.SmoothStep(0f, 1f, time);

            transform.localScale = Vector3.Lerp(
                startScale,
                bigScale,
                t
            );

            yield return null;
        }

        time = 0f;

        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / clickDuration;

            float t = Mathf.SmoothStep(0f, 1f, time);

            transform.localScale = Vector3.Lerp(
                bigScale,
                smallScale,
                t
            );

            yield return null;
        }

        time = 0f;

        while (time < 1f)
        {
            time += Time.unscaledDeltaTime / clickDuration;

            float t = Mathf.SmoothStep(0f, 1f, time);

            transform.localScale = Vector3.Lerp(
                smallScale,
                originalScale,
                t
            );

            yield return null;
        }

        transform.localScale = originalScale;
    }

    // ============================================================
    // SET ENCOUNTER
    // ============================================================

    public void SetEncounter(EncounterDefinition newEncounter)
    {
        encounter = newEncounter;

        originalScale = transform.localScale;
    }

    // ============================================================
    // GET ENCOUNTER
    // ============================================================

    public EncounterDefinition GetEncounter()
    {
        return encounter;
    }

    // ============================================================
    // SET ENCOUNTER MANAGER
    // ============================================================

    public void SetEncounterManager(EncounterManager manager)
    {
        encounterManager = manager;
    }

    // ============================================================
    // SET MAP MANAGER
    // ============================================================

    public void SetMapManager(LevelMapManager manager)
    {
        mapManager = manager;
    }

    // ============================================================
    // SET TRANSITION MANAGER
    // ============================================================

    public void SetTransitionManager(transitionGameManager manager)
    {
        transitionManager = manager;
    }

    // ============================================================
    // SET NODE STATE
    // ============================================================

    public void SetNodeState(bool unlocked, bool completed)
    {
        isUnlocked = unlocked;
        isCompleted = completed;

        RefreshVisuals();
    }

    // ============================================================
    // REFRESH VISUALS
    // ============================================================

    private void RefreshVisuals()
    {
        if (lockedVisual != null)
            lockedVisual.SetActive(!isUnlocked && !isCompleted);

        if (unlockedVisual != null)
            unlockedVisual.SetActive(isUnlocked && !isCompleted);

        if (completedVisual != null)
            completedVisual.SetActive(isCompleted);
    }

    // ============================================================
    // STATE GETTERS
    // ============================================================

    public bool IsUnlocked()
    {
        return isUnlocked;
    }

    public bool IsCompleted()
    {
        return isCompleted;
    }

    // ============================================================
    // CLICK SOUND
    // ============================================================

    private void PlayClickSound()
    {
        if (audioSource == null || clickSound == null)
            return;

        audioSource.PlayOneShot(clickSound);
    }

    // ============================================================
    // DISABLE
    // ============================================================

    private void OnDisable()
    {
        CancelInvoke(nameof(ResetClickGuard));

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }

        StopAllCoroutines();
        clickedThisFrame = false;
        if (isHovering && mapManager != null)
            mapManager.Inspect(this, false);

        transform.localScale = originalScale;

        isHovering = false;
    }
}
