using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

// Juice for the round indicator (top of the screen).
//
// - Idle: the text breathes, floats and tilts a little; the background
//   pulses; now and then a wave runs through the letters.
// - Round change (PlayRoundPunch, called by RoundUIManager): the text
//   punches big with a squash and a wobble, the background bumps at the
//   same time, and a letter wave starts right away.
// - Hover: the wave runs faster and a tooltip shows the level's mode
//   and how many rounds are left.
//
// Everything is worked out in one place each frame (idle x punch), so
// nothing fights over the text's transform. Unscaled time: also runs
// while paused.
public class roundindicatorJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    [SerializeField] private TMP_Text roundText;
    [SerializeField] private RectTransform textTransform;
    [SerializeField] private RectTransform backgroundTransform;
    [SerializeField] private CanvasGroup backgroundCanvasGroup;

    [Header("Letter Wave")]
    [SerializeField] private bool enableLetterWave = true;

    [Tooltip("Not used any more: the wave speed is Normal / Hover Wave Speed below.")]
    [SerializeField] private float letterWaveSpeed = 5f;
    [SerializeField] private float letterWaveSpacing = 0.8f;

    [SerializeField] private float letterScaleAmount = 0.25f;
    [SerializeField] private float letterWaveHeight = 3f;
    [Tooltip("Pause between two waves (seconds).")]
    [SerializeField] private float letterWaveCooldown = 0.6f;

    [Header("Hover Wave Speed")]
    [SerializeField] private float normalWaveSpeed = 5f;
    [SerializeField] private float hoverWaveSpeed = 8f;

    [Header("Text Idle Juice")]
    [SerializeField] private float textBreathingAmount = 0.025f;
    [SerializeField] private float textBreathingSpeed = 2f;

    [SerializeField] private float textFloatAmount = 1.5f;
    [SerializeField] private float textFloatSpeed = 1.5f;

    [SerializeField] private float textRotationAmount = 0.8f;
    [SerializeField] private float textRotationSpeed = 1.2f;

    [Header("Background Idle Juice")]
    [SerializeField] private bool enableBackgroundBreathing = true;

    [SerializeField] private float backgroundScaleAmount = 0.025f;
    [SerializeField] private float backgroundPulseSpeed = 1.8f;

    [SerializeField] private float backgroundAlphaAmount = 0.08f;

    [Header("Round Change Punch")]
    [SerializeField] private float punchScale = 1.25f;
    [SerializeField] private float punchDuration = 0.35f;

    [SerializeField] private float backgroundPunchScale = 1.15f;
    [SerializeField] private float backgroundPunchDuration = 0.4f;

    [SerializeField] private float textSquashAmount = 0.12f;
    [SerializeField] private float rotationPunchAmount = 5f;

    [Header("Mode Tooltip")]
    [Tooltip("Hovering the round indicator shows the level's mode and how many rounds are left. It opens down and to the left.")]
    [SerializeField] private bool showModeTooltip = true;

    private Vector3 originalTextScale;
    private Vector3 originalTextPosition;
    private Quaternion originalTextRotation;
    private Vector3 originalBackgroundScale;
    private bool originalsCaptured;

    private Vector3[][] baseVertices;
    private string cachedText;

    // Letter wave: how far the current wave has run (radians), and the
    // pause left before the next one.
    private float wavePhase;
    private float waveCooldownLeft;

    // Time since the last round punch (big = no punch running).
    private float punchElapsed = 999f;

    private bool isHovered;
    private tooltipManager tooltip;
    private bool tooltipShown;
    private string tooltipText;

    private void Awake()
    {
        if (roundText != null && textTransform == null)
            textTransform = roundText.rectTransform;

        CaptureOriginals();
        CacheBaseVertices();
    }

    private void CaptureOriginals()
    {
        if (originalsCaptured)
            return;

        if (textTransform != null)
        {
            originalTextScale = textTransform.localScale;
            originalTextPosition = textTransform.localPosition;
            originalTextRotation = textTransform.localRotation;
        }

        if (backgroundTransform != null)
            originalBackgroundScale = backgroundTransform.localScale;

        originalsCaptured = true;
    }

    private void OnEnable()
    {
        CacheBaseVertices();
    }

    private void OnDisable()
    {
        isHovered = false;
        HideTooltip();

        punchElapsed = 999f;

        RestoreTextTransform();

        if (backgroundTransform != null)
            backgroundTransform.localScale = originalBackgroundScale;

        if (backgroundCanvasGroup != null)
            backgroundCanvasGroup.alpha = 1f;

        RestoreBaseVertices();
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        punchElapsed += dt;

        AnimateLetterWave(dt);
        AnimateText();
        AnimateBackground();
        RefreshTooltip();
    }

    // ------------------------------------------------------------
    // Round change
    // ------------------------------------------------------------

    public void PlayRoundPunch()
    {
        punchElapsed = 0f;

        // A wave right away, instead of waiting for the next one.
        wavePhase = 0f;
        waveCooldownLeft = 0f;
    }

    // 0..1 progress of the text punch, or -1 when none is running.
    private float TextPunchT()
    {
        return punchDuration > 0f && punchElapsed < punchDuration
            ? punchElapsed / punchDuration
            : -1f;
    }

    // ------------------------------------------------------------
    // Text and background
    // ------------------------------------------------------------

    private void AnimateText()
    {
        if (textTransform == null)
            return;

        float time = Time.unscaledTime;

        float breathing = 1f + Mathf.Sin(time * textBreathingSpeed) * textBreathingAmount;
        float floatY = Mathf.Sin(time * textFloatSpeed) * textFloatAmount;
        float rotation = Mathf.Sin(time * textRotationSpeed) * textRotationAmount;

        Vector3 scale = originalTextScale * breathing;

        float t = TextPunchT();

        if (t >= 0f)
        {
            // Big at once, settling back with a squash and a wobble.
            float size = Mathf.Lerp(punchScale, 1f, Mathf.SmoothStep(0f, 1f, t));
            float squash = Mathf.Sin(t * Mathf.PI) * textSquashAmount;

            scale = new Vector3(
                scale.x * (size + squash),
                scale.y * (size - squash),
                scale.z);

            rotation += Mathf.Sin(t * Mathf.PI * 2f) * rotationPunchAmount * (1f - t);
        }

        textTransform.localScale = scale;
        textTransform.localPosition = originalTextPosition + Vector3.up * floatY;
        textTransform.localRotation = originalTextRotation * Quaternion.Euler(0f, 0f, rotation);
    }

    private void AnimateBackground()
    {
        if (backgroundTransform == null)
            return;

        float scale = 1f;
        float pulse = 0f;

        if (enableBackgroundBreathing)
        {
            pulse = Mathf.Sin(Time.unscaledTime * backgroundPulseSpeed);
            scale += pulse * backgroundScaleAmount;
        }

        // Bumps together with the text.
        if (backgroundPunchDuration > 0f && punchElapsed < backgroundPunchDuration)
        {
            float t = punchElapsed / backgroundPunchDuration;
            scale *= 1f + Mathf.Sin(t * Mathf.PI) * (backgroundPunchScale - 1f);
        }

        backgroundTransform.localScale = originalBackgroundScale * scale;

        if (backgroundCanvasGroup != null)
        {
            backgroundCanvasGroup.alpha = enableBackgroundBreathing
                ? 1f - (pulse * 0.5f + 0.5f) * backgroundAlphaAmount
                : 1f;
        }
    }

    private void RestoreTextTransform()
    {
        if (textTransform == null || !originalsCaptured)
            return;

        textTransform.localScale = originalTextScale;
        textTransform.localPosition = originalTextPosition;
        textTransform.localRotation = originalTextRotation;
    }

    // ------------------------------------------------------------
    // Letter wave
    // ------------------------------------------------------------

    private void CacheBaseVertices()
    {
        if (roundText == null)
            return;

        roundText.ForceMeshUpdate();

        TMP_TextInfo textInfo = roundText.textInfo;

        cachedText = roundText.text;
        baseVertices = new Vector3[textInfo.meshInfo.Length][];

        for (int i = 0; i < textInfo.meshInfo.Length; i++)
            baseVertices[i] = (Vector3[])textInfo.meshInfo[i].vertices.Clone();
    }

    private void RestoreBaseVertices()
    {
        if (roundText == null || baseVertices == null)
            return;

        roundText.ForceMeshUpdate();
    }

    private void AnimateLetterWave(float dt)
    {
        if (roundText == null || !enableLetterWave)
            return;

        // The text changed (new round): fresh letter positions.
        if (cachedText != roundText.text || baseVertices == null)
            CacheBaseVertices();

        TMP_TextInfo textInfo = roundText.textInfo;

        if (baseVertices.Length != textInfo.meshInfo.Length)
        {
            CacheBaseVertices();
            return;
        }

        // Back to the resting letters.
        for (int m = 0; m < textInfo.meshInfo.Length; m++)
        {
            if (baseVertices[m] == null ||
                baseVertices[m].Length != textInfo.meshInfo[m].vertices.Length)
            {
                CacheBaseVertices();
                return;
            }

            System.Array.Copy(baseVertices[m], textInfo.meshInfo[m].vertices, baseVertices[m].Length);
        }

        // The wave is done once the LAST letter has finished its jump
        // (the old version cut the later letters off mid-jump).
        float waveLength = Mathf.PI + Mathf.Max(0, textInfo.characterCount - 1) * Mathf.Max(0f, letterWaveSpacing);

        if (waveCooldownLeft > 0f)
        {
            waveCooldownLeft -= dt;
            roundText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            return;
        }

        // Speed can change mid-wave (hover) without jumping.
        wavePhase += dt * (isHovered ? hoverWaveSpeed : normalWaveSpeed);

        if (wavePhase >= waveLength)
        {
            wavePhase = 0f;
            waveCooldownLeft = letterWaveCooldown;
            roundText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
            return;
        }

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo character = textInfo.characterInfo[i];

            if (!character.isVisible)
                continue;

            int materialIndex = character.materialReferenceIndex;
            int vertexIndex = character.vertexIndex;

            if (materialIndex >= baseVertices.Length || baseVertices[materialIndex] == null)
                continue;

            Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;
            Vector3[] originalVertices = baseVertices[materialIndex];

            if (vertexIndex + 3 >= originalVertices.Length)
                continue;

            // Each letter does one hop (half a sine), a bit after the
            // one before it.
            float local = wavePhase - i * letterWaveSpacing;

            if (local <= 0f || local >= Mathf.PI)
                continue;

            float intensity = Mathf.Sin(local);
            float scale = 1f + intensity * letterScaleAmount;

            Vector3 center = (originalVertices[vertexIndex] + originalVertices[vertexIndex + 2]) * 0.5f;

            for (int j = 0; j < 4; j++)
            {
                int index = vertexIndex + j;

                vertices[index] = center + (originalVertices[index] - center) * scale;
                vertices[index].y += intensity * letterWaveHeight;
            }
        }

        roundText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    // ------------------------------------------------------------
    // Tooltip
    // ------------------------------------------------------------

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovered = true;
        ShowModeTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        HideTooltip();
    }

    private void ShowModeTooltip()
    {
        if (!showModeTooltip)
            return;

        if (tooltip == null)
            tooltip = FindFirstObjectByType<tooltipManager>();

        string text = BuildModeText();

        if (tooltip == null || string.IsNullOrEmpty(text))
            return;

        tooltip.ShowTooltipLowerLeft(text);
        tooltipText = text;
        tooltipShown = true;
    }

    private void HideTooltip()
    {
        if (tooltipShown && tooltip != null)
            tooltip.HideTooltip();

        tooltipShown = false;
        tooltipText = null;
    }

    // The round can change while the mouse is on it: keep it current.
    private void RefreshTooltip()
    {
        if (!tooltipShown || !isHovered)
            return;

        string text = BuildModeText();

        if (text != tooltipText)
            ShowModeTooltip();
    }

    private static string BuildModeText()
    {
        EncounterManager encounter = FindFirstObjectByType<EncounterManager>();

        if (encounter == null || encounter.CurrentEncounter == null)
            return null;

        RoundManager rounds = FindFirstObjectByType<RoundManager>();
        EncounterDefinition level = encounter.CurrentEncounter;
        int round = rounds != null ? Mathf.Max(1, rounds.GetCurrentRound()) : 1;

        switch (level.victoryCondition)
        {
            case VictoryCondition.SurviveRounds:
            case VictoryCondition.ProtectObject:
            {
                int total = Mathf.Max(1, encounter.RoundsToSurvive);
                string mode = level.victoryCondition == VictoryCondition.ProtectObject
                    ? "Protect"
                    : "Survival";
                int left = Mathf.Max(0, total - round + 1);

                return mode + " " + Mathf.Min(round, total) + "/" + total +
                       "\n" + (left == 1 ? "Last round!" : left + " rounds left");
            }

            case VictoryCondition.DefeatSpecificEnemy:
                return "Hunt\nDefeat " + level.encounterName;

            default:
                return "Clear the field\nDefeat all enemies";
        }
    }
}