using System.Collections;
using TMPro;
using UnityEngine;

public class NextRoundTextManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private RectTransform animationTarget;
    [SerializeField] private TMP_Text turnText;

    [Header("Cinematic Bars")]
    [SerializeField] private RectTransform topBar;
    [SerializeField] private RectTransform bottomBar;

    [Header("Text")]
    [SerializeField] private string enemyTurnText = "ENEMY TURN";
    [SerializeField] private string playerTurnText = "PLAYER TURN";

    [Header("Text Colors")]
    [SerializeField] private Color playerTurnColor = Color.white;
    [SerializeField] private Color enemyTurnColor = Color.red;

    [Header("Round Start Audio")]
    [SerializeField] private AudioSource roundAudioSource;
    [SerializeField] private AudioClip enemyRoundStartClip;

    [SerializeField, Range(0f, 1f)]
    private float enemyRoundStartVolume = 0.8f;

    [SerializeField] private AudioClip playerRoundStartClip;

    [SerializeField, Range(0f, 1f)]
    private float playerRoundStartVolume = 0.8f;

    [Header("Timing")]
    [SerializeField] private float fadeInDuration = 0.18f;
    [SerializeField] private float visibleDuration = 0.25f;
    [SerializeField] private float fadeOutDuration = 0.22f;

    [Header("Movement")]
    [SerializeField] private Vector2 startOffset = new Vector2(0f, -40f);
    [SerializeField] private Vector2 endOffset = new Vector2(0f, 40f);

    [Header("Scale")]
    [SerializeField] private float startScale = 0.85f;
    [SerializeField] private float endScale = 0.95f;

    [Header("Tilt")]
    [SerializeField] private float tiltAngle = 2f;

    // ============================================================
    // TEXT IDLE WAVE
    // ============================================================

    [Header("Idle Text Wave")]
    [SerializeField] private bool enableIdleWave = true;

    [SerializeField] private float waveAmplitude = 3f;
    [SerializeField] private float waveSpeed = 3f;
    [SerializeField] private float waveFrequency = 0.65f;

    [Header("Letter Juice")]
    [SerializeField] private bool enableLetterPulse = true;
    [SerializeField, Range(0f, 0.08f)]
    private float letterScalePulse = 0.012f;

    [SerializeField, Range(0f, 0.35f)]
    private float letterGlowPulse = 0.12f;

    [SerializeField] private float letterPulseSpeed = 2.4f;

    [Header("Idle Text Rotation")]
    [SerializeField] private bool enableIdleRotation = true;
    [SerializeField] private float idleRotationAmount = 1.2f;
    [SerializeField] private float idleRotationSpeed = 2f;

    private bool idleWaveActive;

    // Cached pristine TMP geometry prevents per-frame vertex offsets accumulating.
    private Vector3[][] idleBaseVertices;
    private Color32[][] idleBaseColors;

    // ============================================================
    // BACKGROUND JUICE
    // ============================================================

    [Header("Background Juice")]
    [SerializeField] private RectTransform backgroundTarget;
    [SerializeField] private CanvasGroup backgroundCanvasGroup;

    [SerializeField] private bool enableBackgroundJuice = true;

    [SerializeField] private float backgroundStartScale = 0.85f;
    [SerializeField] private float backgroundOvershootScale = 1.06f;
    [SerializeField] private float backgroundSettleScale = 1f;

    [SerializeField] private float backgroundFadeDuration = 0.22f;

    [SerializeField] private float backgroundExitScale = 0.96f;

    [Header("Background Idle Pulse")]
    [SerializeField] private bool enableBackgroundPulse = true;
    [SerializeField] private float backgroundPulseAmount = 0.008f;
    [SerializeField] private float backgroundPulseSpeed = 2f;

    [SerializeField, Range(0f, 0.08f)]
    private float backgroundAlphaPulse = 0.025f;

    private bool backgroundPulseActive;

    // ============================================================
    // CINEMATIC BAR SETTINGS
    // ============================================================

    [Header("Cinematic Bar Settings")]
    [SerializeField] private float barMoveDistance = 120f;
    [SerializeField] private float barMoveDuration = 0.25f;

    [SerializeField, Range(0f, 0.3f)]
    private float barOvershootAmount = 0.08f;

    // ============================================================
    // INTERNAL
    // ============================================================

    private Coroutine animationCoroutine;
    private Coroutine barCoroutine;

    private Vector3 originalPosition;
    private Vector3 originalScale;

    private Vector3 originalBackgroundScale;
    private Vector3 originalBackgroundPosition;

    private Vector3 originalTopBarPosition;
    private Vector3 originalBottomBarPosition;

    private RoundManager roundManager;

    // ============================================================
    // PUBLIC STATE
    // ============================================================

    public bool IsAnimating { get; private set; }

    // ============================================================
    // UNITY
    // ============================================================

    private void Awake()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        if (animationTarget == null)
            animationTarget = GetComponent<RectTransform>();

        if (roundAudioSource == null)
            roundAudioSource = GetComponent<AudioSource>();

        if (roundAudioSource == null)
            roundAudioSource = gameObject.AddComponent<AudioSource>();

        roundAudioSource.playOnAwake = false;

        GameAudio.Register(roundAudioSource, AudioChannel.Sfx);

        if (animationTarget != null)
        {
            originalPosition = animationTarget.localPosition;
            originalScale = animationTarget.localScale;
        }

        if (backgroundTarget != null)
        {
            originalBackgroundScale = backgroundTarget.localScale;
            originalBackgroundPosition = backgroundTarget.localPosition;
        }

        if (topBar != null)
            originalTopBarPosition = topBar.localPosition;

        if (bottomBar != null)
            originalBottomBarPosition = bottomBar.localPosition;

        if (turnText != null)
        {
            turnText.text = enemyTurnText;
            turnText.color = enemyTurnColor;
        }

        HideImmediate();

        roundManager = FindFirstObjectByType<RoundManager>();

        if (roundManager != null)
        {
            roundManager.OnEnemyTurnStarted += ShowEnemyTurn;
        }
        else
        {
            Debug.LogWarning(
                "NextRoundTextManager: RoundManager was not found in Awake()."
            );
        }
    }

    private void OnDestroy()
    {
        if (roundManager != null)
            roundManager.OnEnemyTurnStarted -= ShowEnemyTurn;
    }

    private void Update()
    {
        if (idleWaveActive)
            AnimateIdleText();

        if (backgroundPulseActive)
            AnimateBackgroundPulse();
    }

    // ============================================================
    // ENEMY TURN
    // ============================================================

    public void ShowEnemyTurn()
    {
        PlayEnemyRoundStartSound();

        ShowTurnBanner(
            enemyTurnText,
            true,
            enemyTurnColor
        );
    }

    // ============================================================
    // PLAYER TURN
    // ============================================================

    public void ShowPlayerTurn()
    {
        PlayPlayerRoundStartSound();

        ShowTurnBanner(
            playerTurnText,
            false,
            playerTurnColor
        );
    }

    // ============================================================
    // AUDIO
    // ============================================================

    private void PlayEnemyRoundStartSound()
    {
        if (enemyRoundStartClip == null || roundAudioSource == null)
            return;

        roundAudioSource.PlayOneShot(
            enemyRoundStartClip,
            enemyRoundStartVolume
        );
    }

    private void PlayPlayerRoundStartSound()
    {
        if (playerRoundStartClip == null || roundAudioSource == null)
            return;

        roundAudioSource.PlayOneShot(
            playerRoundStartClip,
            playerRoundStartVolume
        );
    }

    // ============================================================
    // GENERIC BANNER CONTROLLER
    // ============================================================

    private void ShowTurnBanner(
        string textToDisplay,
        bool showCinematicBars,
        Color bannerColor
    )
    {
        IsAnimating = true;

        idleWaveActive = false;
        backgroundPulseActive = false;

        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        if (barCoroutine != null)
        {
            StopCoroutine(barCoroutine);
            barCoroutine = null;
        }

        if (showCinematicBars)
        {
            barCoroutine = StartCoroutine(
                MoveCinematicBars(true)
            );
        }

        animationCoroutine = StartCoroutine(
            TurnBannerAnimation(
                textToDisplay,
                bannerColor
            )
        );
    }

    // ============================================================
    // MAIN BANNER ANIMATION
    // ============================================================

    private IEnumerator TurnBannerAnimation(
        string textToDisplay,
        Color bannerColor
    )
    {
        if (turnText != null)
        {
            turnText.text = textToDisplay;
            turnText.color = bannerColor;
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        // RANDOM TILT

        float tiltDirection = Random.value < 0.5f ? -1f : 1f;

        float startTilt = tiltAngle * tiltDirection;
        float endTilt = -startTilt;

        // START POSITION

        Vector3 startPosition = originalPosition +
            new Vector3(startOffset.x, startOffset.y, 0f);

        // INITIAL TEXT STATE

        if (animationTarget != null)
        {
            animationTarget.localPosition = startPosition;
            animationTarget.localScale = originalScale * startScale;

            animationTarget.localRotation = Quaternion.Euler(
                0f, 0f, startTilt
            );
        }

        // INITIAL BACKGROUND STATE

        if (enableBackgroundJuice && backgroundTarget != null)
        {
            backgroundTarget.localScale =
                originalBackgroundScale * backgroundStartScale;

            backgroundTarget.localPosition =
                originalBackgroundPosition;
        }

        if (enableBackgroundJuice && backgroundCanvasGroup != null)
        {
            backgroundCanvasGroup.alpha = 0f;
        }

        // ========================================================
        // FADE IN
        // ========================================================

        float elapsed = 0f;

        while (elapsed < fadeInDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = fadeInDuration <= 0f
                ? 1f
                : Mathf.Clamp01(elapsed / fadeInDuration);

            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            // TEXT FADE

            if (canvasGroup != null)
                canvasGroup.alpha = smoothT;

            // TEXT MOVEMENT

            if (animationTarget != null)
            {
                animationTarget.localPosition = Vector3.Lerp(
                    startPosition,
                    originalPosition,
                    smoothT
                );

                animationTarget.localScale = Vector3.Lerp(
                    originalScale * startScale,
                    originalScale,
                    smoothT
                );

                animationTarget.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    Mathf.Lerp(startTilt, 0f, smoothT)
                );
            }

            // BACKGROUND JUICE

            if (enableBackgroundJuice && backgroundTarget != null)
            {
                float backgroundScale;

                if (t < 0.7f)
                {
                    float punchT = t / 0.7f;
                    punchT = Mathf.SmoothStep(0f, 1f, punchT);

                    backgroundScale = Mathf.Lerp(
                        backgroundStartScale,
                        backgroundOvershootScale,
                        punchT
                    );
                }
                else
                {
                    float settleT = (t - 0.7f) / 0.3f;
                    settleT = Mathf.SmoothStep(0f, 1f, settleT);

                    backgroundScale = Mathf.Lerp(
                        backgroundOvershootScale,
                        backgroundSettleScale,
                        settleT
                    );
                }

                backgroundTarget.localScale =
                    originalBackgroundScale * backgroundScale;
            }

            if (enableBackgroundJuice && backgroundCanvasGroup != null)
            {
                float bgFade = backgroundFadeDuration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsed / backgroundFadeDuration
                    );

                backgroundCanvasGroup.alpha =
                    Mathf.SmoothStep(0f, 1f, bgFade);
            }

            yield return null;
        }

        // ========================================================
        // RESET TO CENTER
        // ========================================================

        if (canvasGroup != null)
            canvasGroup.alpha = 1f;

        if (animationTarget != null)
        {
            animationTarget.localPosition = originalPosition;
            animationTarget.localScale = originalScale;
            animationTarget.localRotation = Quaternion.identity;
        }

        if (backgroundTarget != null && enableBackgroundJuice)
        {
            backgroundTarget.localScale =
                originalBackgroundScale * backgroundSettleScale;
        }

        if (backgroundCanvasGroup != null && enableBackgroundJuice)
            backgroundCanvasGroup.alpha = 1f;

        // START IDLE ANIMATIONS

        CacheIdleTextGeometry();

        idleWaveActive = enableIdleWave || enableLetterPulse;

        backgroundPulseActive =
            enableBackgroundJuice && enableBackgroundPulse;

        // ========================================================
        // VISIBLE
        // ========================================================

        if (visibleDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(
                visibleDuration
            );
        }

        // ========================================================
        // FADE OUT
        // ========================================================

        idleWaveActive = false;
        backgroundPulseActive = false;

        RestoreIdleTextGeometry();

        elapsed = 0f;

        Vector3 endPosition = originalPosition +
            new Vector3(endOffset.x, endOffset.y, 0f);

        Vector3 backgroundEndScale =
            originalBackgroundScale * backgroundExitScale;

        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = fadeOutDuration <= 0f
                ? 1f
                : Mathf.Clamp01(elapsed / fadeOutDuration);

            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (canvasGroup != null)
            {
                canvasGroup.alpha = Mathf.Lerp(
                    1f,
                    0f,
                    smoothT
                );
            }

            if (animationTarget != null)
            {
                animationTarget.localPosition = Vector3.Lerp(
                    originalPosition,
                    endPosition,
                    smoothT
                );

                animationTarget.localScale = Vector3.Lerp(
                    originalScale,
                    originalScale * endScale,
                    smoothT
                );

                animationTarget.localRotation = Quaternion.Euler(
                    0f,
                    0f,
                    Mathf.Lerp(0f, endTilt, smoothT)
                );
            }

            if (enableBackgroundJuice && backgroundTarget != null)
            {
                backgroundTarget.localScale = Vector3.Lerp(
                    originalBackgroundScale * backgroundSettleScale,
                    backgroundEndScale,
                    smoothT
                );
            }

            if (enableBackgroundJuice && backgroundCanvasGroup != null)
            {
                backgroundCanvasGroup.alpha = Mathf.Lerp(
                    1f,
                    0f,
                    smoothT
                );
            }

            yield return null;
        }

        // ========================================================
        // COMPLETE
        // ========================================================

        HideTextImmediate();

        IsAnimating = false;
        animationCoroutine = null;
    }

    // ============================================================
    // CACHE TEXT GEOMETRY
    // ============================================================

    private void CacheIdleTextGeometry()
    {
        if (turnText == null)
            return;

        turnText.ForceMeshUpdate();

        TMP_TextInfo textInfo = turnText.textInfo;

        idleBaseVertices = new Vector3[textInfo.meshInfo.Length][];
        idleBaseColors = new Color32[textInfo.meshInfo.Length][];

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
        {
            idleBaseVertices[i] =
                (Vector3[])textInfo.meshInfo[i].vertices.Clone();

            idleBaseColors[i] =
                (Color32[])textInfo.meshInfo[i].colors32.Clone();
        }
    }

    private void RestoreIdleTextGeometry()
    {
        if (turnText == null || idleBaseVertices == null)
            return;

        turnText.ForceMeshUpdate();

        TMP_TextInfo textInfo = turnText.textInfo;

        for (int i = 0; i < idleBaseVertices.Length; i++)
        {
            if (i >= textInfo.meshInfo.Length)
                break;

            if (idleBaseVertices[i] == null)
                continue;

            System.Array.Copy(
                idleBaseVertices[i],
                textInfo.meshInfo[i].vertices,
                idleBaseVertices[i].Length
            );

            System.Array.Copy(
                idleBaseColors[i],
                textInfo.meshInfo[i].colors32,
                idleBaseColors[i].Length
            );

            turnText.UpdateGeometry(
                textInfo.meshInfo[i].mesh,
                i
            );
        }

        idleBaseVertices = null;
        idleBaseColors = null;
    }

    // ============================================================
    // IDLE TEXT WAVE + LETTER JUICE
    // ============================================================

    private void AnimateIdleText()
    {
        if (turnText == null)
            return;

        if (idleBaseVertices == null)
            CacheIdleTextGeometry();

        if (idleBaseVertices == null)
            return;

        turnText.ForceMeshUpdate();

        TMP_TextInfo textInfo = turnText.textInfo;

        float time = Time.unscaledTime;

        for (int m = 0; m < textInfo.meshInfo.Length; m++)
        {
            if (m >= idleBaseVertices.Length ||
                idleBaseVertices[m] == null)
                continue;

            System.Array.Copy(
                idleBaseVertices[m],
                textInfo.meshInfo[m].vertices,
                idleBaseVertices[m].Length
            );

            System.Array.Copy(
                idleBaseColors[m],
                textInfo.meshInfo[m].colors32,
                idleBaseColors[m].Length
            );
        }

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo charInfo =
                textInfo.characterInfo[i];

            if (!charInfo.isVisible)
                continue;

            int materialIndex = charInfo.materialReferenceIndex;
            int vertexIndex = charInfo.vertexIndex;

            if (materialIndex >= textInfo.meshInfo.Length ||
                materialIndex >= idleBaseVertices.Length)
                continue;

            Vector3[] vertices =
                textInfo.meshInfo[materialIndex].vertices;

            Color32[] colors =
                textInfo.meshInfo[materialIndex].colors32;

            Vector3[] baseVertices =
                idleBaseVertices[materialIndex];

            Color32[] baseColors =
                idleBaseColors[materialIndex];

            float phase = time * letterPulseSpeed +
                          i * waveFrequency;

            float wave = enableIdleWave
                ? Mathf.Sin(time * waveSpeed + i * waveFrequency) *
                  waveAmplitude
                : 0f;

            float scale = enableLetterPulse
                ? 1f + Mathf.Sin(phase) * letterScalePulse
                : 1f;

            Vector3 center = (
                baseVertices[vertexIndex] +
                baseVertices[vertexIndex + 2]
            ) * 0.5f;

            for (int j = 0; j < 4; j++)
            {
                int index = vertexIndex + j;

                Vector3 original = baseVertices[index];

                vertices[index] =
                    center + (original - center) * scale;

                vertices[index].y += wave;

                if (enableLetterPulse && letterGlowPulse > 0f)
                {
                    float glow = (
                        Mathf.Sin(phase) * 0.5f + 0.5f
                    ) * letterGlowPulse;

                    Color tint = Color.Lerp(
                        baseColors[index],
                        Color.white,
                        glow
                    );

                    colors[index] = tint;
                }
            }
        }

        turnText.UpdateVertexData(
            TMP_VertexDataUpdateFlags.Vertices |
            TMP_VertexDataUpdateFlags.Colors32
        );

        if (enableIdleRotation && animationTarget != null)
        {
            float rotation = Mathf.Sin(
                time * idleRotationSpeed
            ) * idleRotationAmount;

            animationTarget.localRotation =
                Quaternion.Euler(0f, 0f, rotation);
        }
    }

    // ============================================================
    // BACKGROUND IDLE PULSE
    // ============================================================

    private void AnimateBackgroundPulse()
    {
        if (backgroundTarget == null)
            return;

        float pulse = Mathf.Sin(
            Time.unscaledTime * backgroundPulseSpeed
        ) * backgroundPulseAmount;

        backgroundTarget.localScale =
            originalBackgroundScale *
            (backgroundSettleScale + pulse);

        if (backgroundCanvasGroup != null)
        {
            float alphaPulse = Mathf.Abs(
                Mathf.Sin(Time.unscaledTime * backgroundPulseSpeed)
            ) * backgroundAlphaPulse;

            backgroundCanvasGroup.alpha = 1f - alphaPulse;
        }
    }

    // ============================================================
    // CINEMATIC BARS
    // ============================================================

    private IEnumerator MoveCinematicBars(bool show)
    {
        Vector3 topStart = topBar != null
            ? topBar.localPosition
            : Vector3.zero;

        Vector3 bottomStart = bottomBar != null
            ? bottomBar.localPosition
            : Vector3.zero;

        Vector3 normalTopTarget =
            originalTopBarPosition +
            Vector3.down * barMoveDistance;

        Vector3 normalBottomTarget =
            originalBottomBarPosition +
            Vector3.up * barMoveDistance;

        Vector3 overshootTopTarget =
            originalTopBarPosition +
            Vector3.down *
            (barMoveDistance * (1f + barOvershootAmount));

        Vector3 overshootBottomTarget =
            originalBottomBarPosition +
            Vector3.up *
            (barMoveDistance * (1f + barOvershootAmount));

        float elapsed = 0f;

        float halfDuration = barMoveDuration * 0.7f;
        float remainingDuration = barMoveDuration * 0.3f;

        // PHASE 1

        while (elapsed < halfDuration && halfDuration > 0f)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / halfDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (topBar != null)
            {
                topBar.localPosition = Vector3.Lerp(
                    topStart,
                    show ? overshootTopTarget : originalTopBarPosition,
                    smoothT
                );
            }

            if (bottomBar != null)
            {
                bottomBar.localPosition = Vector3.Lerp(
                    bottomStart,
                    show ? overshootBottomTarget : originalBottomBarPosition,
                    smoothT
                );
            }

            yield return null;
        }

        // PHASE 2

        Vector3 currentTopOvershoot = topBar != null
            ? topBar.localPosition
            : normalTopTarget;

        Vector3 currentBottomOvershoot = bottomBar != null
            ? bottomBar.localPosition
            : normalBottomTarget;

        elapsed = 0f;

        while (
            elapsed < remainingDuration &&
            remainingDuration > 0f
        )
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / remainingDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (topBar != null)
            {
                topBar.localPosition = Vector3.Lerp(
                    currentTopOvershoot,
                    show ? normalTopTarget : originalTopBarPosition,
                    smoothT
                );
            }

            if (bottomBar != null)
            {
                bottomBar.localPosition = Vector3.Lerp(
                    currentBottomOvershoot,
                    show ? normalBottomTarget : originalBottomBarPosition,
                    smoothT
                );
            }

            yield return null;
        }

        if (topBar != null)
        {
            topBar.localPosition =
                show ? normalTopTarget : originalTopBarPosition;
        }

        if (bottomBar != null)
        {
            bottomBar.localPosition =
                show ? normalBottomTarget : originalBottomBarPosition;
        }

        barCoroutine = null;
    }

    // ============================================================
    // HIDE CINEMATIC BARS
    // ============================================================

    public IEnumerator HideCinematicBars()
    {
        if (barCoroutine != null)
        {
            StopCoroutine(barCoroutine);
            barCoroutine = null;
        }

        yield return StartCoroutine(
            HideCinematicBarsCoroutine()
        );
    }

    private IEnumerator HideCinematicBarsCoroutine()
    {
        Vector3 topStart = topBar != null
            ? topBar.localPosition
            : Vector3.zero;

        Vector3 bottomStart = bottomBar != null
            ? bottomBar.localPosition
            : Vector3.zero;

        float elapsed = 0f;

        while (elapsed < barMoveDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = barMoveDuration <= 0f
                ? 1f
                : Mathf.Clamp01(elapsed / barMoveDuration);

            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (topBar != null)
            {
                topBar.localPosition = Vector3.Lerp(
                    topStart,
                    originalTopBarPosition,
                    smoothT
                );
            }

            if (bottomBar != null)
            {
                bottomBar.localPosition = Vector3.Lerp(
                    bottomStart,
                    originalBottomBarPosition,
                    smoothT
                );
            }

            yield return null;
        }

        if (topBar != null)
            topBar.localPosition = originalTopBarPosition;

        if (bottomBar != null)
            bottomBar.localPosition = originalBottomBarPosition;

        barCoroutine = null;
    }

    // ============================================================
    // HIDE TEXT ONLY
    // ============================================================

    private void HideTextImmediate()
    {
        idleWaveActive = false;
        backgroundPulseActive = false;

        RestoreIdleTextGeometry();

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        if (animationTarget != null)
        {
            animationTarget.localPosition = originalPosition;
            animationTarget.localScale = originalScale;
            animationTarget.localRotation = Quaternion.identity;
        }

        if (backgroundTarget != null)
        {
            backgroundTarget.localScale = originalBackgroundScale;
            backgroundTarget.localPosition = originalBackgroundPosition;
        }

        if (backgroundCanvasGroup != null)
            backgroundCanvasGroup.alpha = 0f;
    }

    // ============================================================
    // HIDE EVERYTHING
    // ============================================================

    public void HideImmediate()
    {
        HideTextImmediate();

        if (topBar != null)
            topBar.localPosition = originalTopBarPosition;

        if (bottomBar != null)
            bottomBar.localPosition = originalBottomBarPosition;
    }

    // ============================================================
    // HIDE CINEMATIC + RETURN CAMERA
    // ============================================================

    public void HideCinematicBarsAndReturnCamera()
    {
        if (barCoroutine != null)
        {
            StopCoroutine(barCoroutine);
            barCoroutine = null;
        }

        barCoroutine = StartCoroutine(
            MoveCameraThenHideCinematicBarsSequence()
        );
    }

    private IEnumerator MoveCameraThenHideCinematicBarsSequence()
    {
        if (CanvasJuiceManager.Instance != null)
        {
            CanvasJuiceManager.Instance
                .MoveCameraToNormalPosition();
        }

        yield return new WaitForSecondsRealtime(0.25f);

        yield return StartCoroutine(
            HideCinematicBarsCoroutine()
        );

        barCoroutine = null;
    }


}