
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

public class roundindicatorJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    [SerializeField] private TMP_Text roundText;
    [SerializeField] private RectTransform textTransform;
    [SerializeField] private RectTransform backgroundTransform;
    [SerializeField] private CanvasGroup backgroundCanvasGroup;

    // =========================================================
    // LETTER WAVE
    // =========================================================

    [Header("Letter Wave")]
    [SerializeField] private bool enableLetterWave = true;

    [SerializeField] private float letterWaveSpeed = 5f;
    [SerializeField] private float letterWaveSpacing = 0.8f;

    [SerializeField] private float letterScaleAmount = 0.25f;
    [SerializeField] private float letterWaveHeight = 3f;
    [SerializeField] private float letterWaveCooldown = 0.6f;

    // =========================================================
    // HOVER WAVE SPEED
    // =========================================================

    [Header("Hover Wave Speed")]
    [SerializeField] private float normalWaveSpeed = 5f;
    [SerializeField] private float hoverWaveSpeed = 8f;

    private bool isHovered;

    // =========================================================
    // TEXT IDLE JUICE
    // =========================================================

    [Header("Text Idle Juice")]
    [SerializeField] private float textBreathingAmount = 0.025f;
    [SerializeField] private float textBreathingSpeed = 2f;

    [SerializeField] private float textFloatAmount = 1.5f;
    [SerializeField] private float textFloatSpeed = 1.5f;

    [SerializeField] private float textRotationAmount = 0.8f;
    [SerializeField] private float textRotationSpeed = 1.2f;

    // =========================================================
    // BACKGROUND JUICE
    // =========================================================

    [Header("Background Idle Juice")]
    [SerializeField] private bool enableBackgroundBreathing = true;

    [SerializeField] private float backgroundScaleAmount = 0.025f;
    [SerializeField] private float backgroundPulseSpeed = 1.8f;

    [SerializeField] private float backgroundAlphaAmount = 0.08f;

    // =========================================================
    // ROUND CHANGE PUNCH
    // =========================================================

    [Header("Round Change Punch")]
    [SerializeField] private float punchScale = 1.25f;
    [SerializeField] private float punchDuration = 0.35f;

    [SerializeField] private float backgroundPunchScale = 1.15f;
    [SerializeField] private float backgroundPunchDuration = 0.4f;

    [SerializeField] private float textSquashAmount = 0.12f;
    [SerializeField] private float rotationPunchAmount = 5f;

    // =========================================================
    // INTERNAL
    // =========================================================

    private Vector3 originalTextScale;
    private Vector3 originalTextPosition;
    private Quaternion originalTextRotation;

    private Vector3 originalBackgroundScale;

    private Vector3[][] baseVertices;

    private string cachedText;

    private Coroutine punchCoroutine;

    // =========================================================
    // UNITY
    // =========================================================

    private void Awake()
    {
        if (roundText != null && textTransform == null)
            textTransform = roundText.rectTransform;

        if (textTransform != null)
        {
            originalTextScale = textTransform.localScale;
            originalTextPosition = textTransform.localPosition;
            originalTextRotation = textTransform.localRotation;
        }

        if (backgroundTransform != null)
            originalBackgroundScale = backgroundTransform.localScale;

        CacheBaseVertices();
    }

    private void OnEnable()
    {
        CacheBaseVertices();
    }

    private void OnDisable()
    {
        isHovered = false;

        if (punchCoroutine != null)
        {
            StopCoroutine(punchCoroutine);
            punchCoroutine = null;
        }

        RestoreTextTransform();

        if (backgroundTransform != null)
            backgroundTransform.localScale = originalBackgroundScale;

        if (backgroundCanvasGroup != null)
            backgroundCanvasGroup.alpha = 1f;

        RestoreBaseVertices();
    }

    private void Update()
    {
        AnimateLetterWave();
        AnimateIdleText();
        AnimateBackground();
    }

    // =========================================================
    // MOUSE HOVER
    // =========================================================

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }

    // =========================================================
    // CACHE TMP GEOMETRY
    // =========================================================

    private void CacheBaseVertices()
    {
        if (roundText == null)
            return;

        roundText.ForceMeshUpdate();

        TMP_TextInfo textInfo = roundText.textInfo;

        cachedText = roundText.text;

        baseVertices = new Vector3[textInfo.meshInfo.Length][];

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
        {
            baseVertices[i] =
                (Vector3[])textInfo.meshInfo[i].vertices.Clone();
        }
    }

    private void RestoreBaseVertices()
    {
        if (roundText == null || baseVertices == null)
            return;

        roundText.ForceMeshUpdate();

        TMP_TextInfo textInfo = roundText.textInfo;

        int meshCount = Mathf.Min(
            baseVertices.Length,
            textInfo.meshInfo.Length
        );

        for (int i = 0; i < meshCount; i++)
        {
            if (baseVertices[i] == null)
                continue;

            if (baseVertices[i].Length != textInfo.meshInfo[i].vertices.Length)
                continue;

            System.Array.Copy(
                baseVertices[i],
                textInfo.meshInfo[i].vertices,
                baseVertices[i].Length
            );
        }

        roundText.UpdateVertexData(
            TMP_VertexDataUpdateFlags.Vertices
        );
    }

    // =========================================================
    // LETTER WAVE
    // =========================================================

    private void AnimateLetterWave()
    {
        if (roundText == null || !enableLetterWave)
            return;

        // Refresh geometry only when the text changes.
        if (cachedText != roundText.text)
        {
            CacheBaseVertices();
            return;
        }

        TMP_TextInfo textInfo = roundText.textInfo;

        if (baseVertices == null ||
            baseVertices.Length != textInfo.meshInfo.Length)
        {
            CacheBaseVertices();
            return;
        }

        // Reset vertices to their original positions.
        for (int m = 0; m < textInfo.meshInfo.Length; m++)
        {
            if (baseVertices[m] == null)
                continue;

            if (baseVertices[m].Length != textInfo.meshInfo[m].vertices.Length)
            {
                CacheBaseVertices();
                return;
            }

            System.Array.Copy(
                baseVertices[m],
                textInfo.meshInfo[m].vertices,
                baseVertices[m].Length
            );
        }

        // Choose wave speed depending on mouse hover.
        float currentWaveSpeed = isHovered
            ? hoverWaveSpeed
            : normalWaveSpeed;

        // Wave duration + cooldown.
        float time = Time.unscaledTime;

        float waveDuration = Mathf.Max(
            0.01f,
            6.28f / currentWaveSpeed
        );

        float cycleDuration = waveDuration + letterWaveCooldown;

        float cycleTime = time % cycleDuration;

        // During cooldown, leave all letters resting.
        if (cycleTime >= waveDuration)
        {
            roundText.UpdateVertexData(
                TMP_VertexDataUpdateFlags.Vertices
            );

            return;
        }

        float waveTime = cycleTime * currentWaveSpeed;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo character =
                textInfo.characterInfo[i];

            if (!character.isVisible)
                continue;

            int materialIndex = character.materialReferenceIndex;
            int vertexIndex = character.vertexIndex;

            if (materialIndex >= baseVertices.Length ||
                baseVertices[materialIndex] == null)
                continue;

            Vector3[] vertices =
                textInfo.meshInfo[materialIndex].vertices;

            Vector3[] originalVertices =
                baseVertices[materialIndex];

            if (vertexIndex + 3 >= originalVertices.Length)
                continue;

            float wave = Mathf.Sin(
                waveTime - i * letterWaveSpacing
            );

            float intensity = Mathf.Max(0f, wave);

            float scale = 1f +
                intensity * letterScaleAmount;

            Vector3 center = (
                originalVertices[vertexIndex] +
                originalVertices[vertexIndex + 2]
            ) * 0.5f;

            for (int j = 0; j < 4; j++)
            {
                int index = vertexIndex + j;

                Vector3 original = originalVertices[index];

                vertices[index] =
                    center + (original - center) * scale;

                vertices[index].y +=
                    intensity * letterWaveHeight;
            }
        }

        roundText.UpdateVertexData(
            TMP_VertexDataUpdateFlags.Vertices
        );
    }

    // =========================================================
    // TEXT IDLE JUICE
    // =========================================================

    private void AnimateIdleText()
    {
        if (textTransform == null)
            return;

        float time = Time.unscaledTime;

        float breathing = Mathf.Sin(
            time * textBreathingSpeed
        ) * textBreathingAmount;

        textTransform.localScale =
            originalTextScale * (1f + breathing);

        float floatY = Mathf.Sin(
            time * textFloatSpeed
        ) * textFloatAmount;

        textTransform.localPosition =
            originalTextPosition + Vector3.up * floatY;

        float rotation = Mathf.Sin(
            time * textRotationSpeed
        ) * textRotationAmount;

        textTransform.localRotation =
            originalTextRotation *
            Quaternion.Euler(0f, 0f, rotation);
    }

    // =========================================================
    // BACKGROUND JUICE
    // =========================================================

    private void AnimateBackground()
    {
        if (backgroundTransform == null ||
            !enableBackgroundBreathing)
            return;

        float pulse = Mathf.Sin(
            Time.unscaledTime * backgroundPulseSpeed
        );

        float scale = 1f +
            pulse * backgroundScaleAmount;

        backgroundTransform.localScale =
            originalBackgroundScale * scale;

        if (backgroundCanvasGroup != null)
        {
            backgroundCanvasGroup.alpha =
                1f - Mathf.Abs(pulse) * backgroundAlphaAmount;
        }
    }

    // =========================================================
    // ROUND CHANGE PUNCH
    // =========================================================

    public void PlayRoundPunch()
    {
        if (punchCoroutine != null)
            StopCoroutine(punchCoroutine);

        punchCoroutine = StartCoroutine(RoundPunch());
    }

    private IEnumerator RoundPunch()
    {
        float elapsed = 0f;

        // TEXT PUNCH
        while (elapsed < punchDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / punchDuration
            );

            float punch = Mathf.Sin(t * Mathf.PI);

            float scale = Mathf.Lerp(
                punchScale,
                1f,
                Mathf.SmoothStep(0f, 1f, t)
            );

            float squash =
                punch * textSquashAmount;

            if (textTransform != null)
            {
                textTransform.localScale = new Vector3(
                    originalTextScale.x * (scale + squash),
                    originalTextScale.y * (scale - squash),
                    originalTextScale.z
                );

                float rotation =
                    Mathf.Sin(t * Mathf.PI * 2f) *
                    rotationPunchAmount *
                    (1f - t);

                textTransform.localRotation =
                    originalTextRotation *
                    Quaternion.Euler(0f, 0f, rotation);
            }

            yield return null;
        }

        // BACKGROUND PUNCH
        elapsed = 0f;

        while (elapsed < backgroundPunchDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / backgroundPunchDuration
            );

            float punch = Mathf.Sin(t * Mathf.PI);

            if (backgroundTransform != null)
            {
                backgroundTransform.localScale =
                    originalBackgroundScale *
                    (1f + punch *
                    (backgroundPunchScale - 1f));
            }

            yield return null;
        }

        RestoreTextTransform();

        punchCoroutine = null;
    }

    // =========================================================
    // RESTORE
    // =========================================================

    private void RestoreTextTransform()
    {
        if (textTransform == null)
            return;

        textTransform.localScale = originalTextScale;
        textTransform.localPosition = originalTextPosition;
        textTransform.localRotation = originalTextRotation;
    }
}
