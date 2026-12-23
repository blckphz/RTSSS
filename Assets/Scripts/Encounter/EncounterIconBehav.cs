using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class IconBehav :
    MonoBehaviour,
    IPointerClickHandler,
    IPointerEnterHandler,
    IPointerExitHandler
{
    private static bool interactionBlocked;

    public static void SetInteractionBlocked(bool blocked)
    {
        interactionBlocked = blocked;
    }

    [Header("Encounter")]
    [SerializeField] private EncounterDefinition encounter;
    [SerializeField] private EncounterManager encounterManager;

    [Header("Map")]
    [SerializeField] private LevelMapManager mapManager;

    [Header("Node State")]
    [SerializeField] private bool isUnlocked;
    [SerializeField] private bool isCompleted;


    [Header("Visuals")]
    [SerializeField] private GameObject lockedVisual;
    [SerializeField] private GameObject unlockedVisual;
    [SerializeField] private GameObject completedVisual;

    [Header("Hover Info")]
    [SerializeField] private bool showMapInfo = true;

    private TMP_Text hoverInfoText;

    [Header("Hover Animation")]
    [SerializeField] private float hoverScale = 1.15f;
    [SerializeField] private float hoverSpeed = 8f;

    [Header("Click Animation")]
    [SerializeField] private float clickScale = 1.3f;
    [SerializeField] private float clickDuration = 0.12f;

    [Header("Transition")]
    [SerializeField] private transitionGameManager transitionManager;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;

    private bool clickedThisFrame;
    private Vector3 originalScale;
    private Coroutine scaleCoroutine;
    private bool isHovering;

    private void Awake()
    {
        originalScale = transform.localScale;

        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (mapManager == null)
            mapManager = FindFirstObjectByType<LevelMapManager>();

        if (transitionManager == null)
            transitionManager = FindFirstObjectByType<transitionGameManager>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        GameAudio.Register(audioSource, AudioChannel.Sfx);
    }

    private void Start()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (mapManager == null)
            mapManager = FindFirstObjectByType<LevelMapManager>();

        if (transitionManager == null)
            transitionManager = FindFirstObjectByType<transitionGameManager>();

        FindLevelDescription();

        RefreshVisuals();

        HideHoverInfo();
    }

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

        if (mapManager != null)
            mapManager.ClearRouteNotes();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (interactionBlocked || EscManager.isPaused)
            return;

        ClickLevel();
    }

    private void OnMouseDown()
    {
        if (interactionBlocked || EscManager.isPaused)
            return;

        ClickLevel();
    }

    // Online: player 1 (the host) decides the path; the pick goes to
    // both PCs.
    private void ClickLevel()
    {
        if (CoopNet.Intercepts)
        {
            // Host: not while the returning player is still loading the run.
            if (CoopNet.IsHost && !CoopNet.RejoinLoading)
                CoopNet.SubmitNode(CoopNet.MapNodeIndex(this));

            return;
        }

        StartLevel();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (interactionBlocked || EscManager.isPaused)
            return;

        isHovering = true;

        StartScaleAnimation(originalScale * hoverScale);

        // The level's info goes into the map's route notes.
        if (mapManager == null)
            mapManager = FindFirstObjectByType<LevelMapManager>();

        if (mapManager != null && encounter != null)
            mapManager.ShowRouteNotes(encounter);

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayMapNodeHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;

        if (mapManager != null)
            mapManager.ClearRouteNotes();

        StartScaleAnimation(originalScale);
    }

    // Clicking it now would start its fight (online: the host's pick
    // waits for this on the other PC).
    public bool CanStart => !interactionBlocked && isUnlocked && !isCompleted && encounter != null;

    public void StartLevel()
    {
        if (interactionBlocked)
            return;

        if (clickedThisFrame)
            return;

        clickedThisFrame = true;

        CancelInvoke(nameof(ResetClickGuard));

        Invoke(nameof(ResetClickGuard), 0.15f);

        if (!isUnlocked)
        {
            return;
        }

        if (isCompleted)
        {
            return;
        }

        if (encounter == null)
        {
            return;
        }

        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (encounterManager == null)
        {
            return;
        }

        if (encounterManager.IsEncounterRunning())
        {
            return;
        }

        if (mapManager == null)
            mapManager = FindFirstObjectByType<LevelMapManager>();

        if (mapManager == null)
        {
            return;
        }

        mapManager.SetCurrentNode(this);

        encounterManager.SetCurrentEncounter(encounter);

        PlayClickSound();

        StartCoroutine(ClickPop());

        if (transitionManager == null)
            transitionManager = FindFirstObjectByType<transitionGameManager>();

        if (transitionManager == null)
        {
            return;
        }

        // Hide the world name when entering an encounter.
        mapManager.ClearRouteNotes();
        mapManager.SetWorldNameVisible(false);

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayLevelEnter();

        transitionManager.TransitionPeakProcess();
    }

    private void ResetClickGuard()
    {
        clickedThisFrame = false;
    }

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

    private void FindLevelDescription()
    {
        GameObject levelDesc = GameObject.Find("LevelDesc");

        if (levelDesc == null)
        {
            return;
        }

        hoverInfoText = levelDesc.GetComponent<TMP_Text>();

        if (hoverInfoText == null)
        {
            hoverInfoText =
                levelDesc.GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void ShowHoverInfo()
    {
        if (hoverInfoText == null || encounter == null)
            return;

        StringBuilder result = new StringBuilder();

        result.Append(
            $"<size=115%><b>{encounter.encounterName}</b></size>"
        );

        if (!string.IsNullOrWhiteSpace(encounter.description))
        {
            result.Append("\n\n");
            result.Append(encounter.description);
        }

        hoverInfoText.text = result.ToString();
        hoverInfoText.enabled = true;
    }

    private string GetMapInfoText()
    {
        string shape;
        string size;

        if (encounter.shape == GridShapeType.Donut)
        {
            shape = "Circle";

            size =
                $"{encounter.maxRadius * 2} × " +
                $"{encounter.maxRadius * 2}";
        }
        else
        {
            shape = encounter.shape.ToString();

            size =
                $"{encounter.width} × " +
                $"{encounter.height}";
        }

        return $"Shape: {shape}  •  Size: {size}";
    }

    private void HideHoverInfo()
    {
        if (hoverInfoText != null)
            hoverInfoText.enabled = false;
    }

    private string GetObjectiveText()
    {
        if (encounter == null)
            return string.Empty;

        switch (encounter.victoryCondition)
        {
            case VictoryCondition.DefeatAllEnemies:
                return "Defeat all enemies.";

            case VictoryCondition.SurviveRounds:
                return $"Survive {encounter.roundsToSurvive} rounds.";

            case VictoryCondition.DefeatSpecificEnemy:

                if (string.IsNullOrWhiteSpace(encounter.targetEnemyId))
                    return "Defeat the target enemy.";

                return $"Defeat {encounter.targetEnemyId}.";

            default:
                return "Unknown objective.";
        }
    }

    public void SetEncounter(EncounterDefinition newEncounter)
    {
        encounter = newEncounter;

        FindLevelDescription();
    }

    public EncounterDefinition GetEncounter()
    {
        return encounter;
    }

    public void SetEncounterManager(EncounterManager manager)
    {
        encounterManager = manager;
    }

    public void SetMapManager(LevelMapManager manager)
    {
        mapManager = manager;
    }

    public void SetTransitionManager(transitionGameManager manager)
    {
        transitionManager = manager;
    }

    public void SetNodeState(bool unlocked, bool completed)
    {
        isUnlocked = unlocked;
        isCompleted = completed;

        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (lockedVisual != null)
            lockedVisual.SetActive(!isUnlocked && !isCompleted);

        if (unlockedVisual != null)
            unlockedVisual.SetActive(isUnlocked && !isCompleted);

        if (completedVisual != null)
            completedVisual.SetActive(isCompleted);
    }

    public bool IsUnlocked()
    {
        return isUnlocked;
    }

    public bool IsCompleted()
    {
        return isCompleted;
    }

    private void PlayClickSound()
    {
        if (audioSource == null || clickSound == null)
            return;

        audioSource.PlayOneShot(clickSound);
    }

    private void OnDisable()
    {
        CancelInvoke(nameof(ResetClickGuard));

        if (scaleCoroutine != null)
        {
            StopCoroutine(scaleCoroutine);
            scaleCoroutine = null;
        }

        StopAllCoroutines();

        transform.localScale = originalScale;

        isHovering = false;
    }
}
