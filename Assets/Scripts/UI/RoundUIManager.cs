using System.Collections;
using TMPro;
using UnityEngine;

public class RoundUIManager : MonoBehaviour
{
    [Header("References")]

    [SerializeField]
    private RoundManager roundManager;

    [SerializeField]
    private TextMeshProUGUI currentRoundText;

    [Tooltip("The line under the round: what this level asks of you.")]
    [SerializeField]
    private TextMeshProUGUI goalText;

    [SerializeField]
    private EncounterManager encounterManager;

    [Header("Display")]

    [SerializeField]
    private string roundPrefix = "Round ";

    [Header("Fantasy Juice")]

    [Tooltip("Maximum scale during the round announcement.")]
    [SerializeField]
    private float popScale = 1.16f;

    [Tooltip("How far the text rises during the announcement.")]
    [SerializeField]
    private float floatHeight = 6f;

    [Tooltip("Small rotation during the impact.")]
    [SerializeField]
    private float rotationAmount = 1.5f;

    [Tooltip("Time spent expanding into the announcement.")]
    [SerializeField]
    private float impactDuration = 0.12f;

    [Tooltip("Time spent settling back to normal.")]
    [SerializeField]
    private float settleDuration = 0.28f;

    [Tooltip("How quickly the magical color fades.")]
    [SerializeField]
    private float flashDuration = 0.20f;

    [Tooltip("Color used for the magical flash.")]
    [SerializeField]
    private Color flashColor = new Color(1f, 0.75f, 0.25f, 1f);

    [Header("Optional Glow")]

    [Tooltip("Adds a subtle TMP glow during the announcement.")]
    [SerializeField]
    private bool useGlow = true;

    [Tooltip("Strength of the temporary TMP glow.")]
    [SerializeField]
    [Range(0f, 1f)]
    private float glowStrength = 0.75f;

    private Vector3 originalScale;
    private Vector3 originalPosition;
    private Quaternion originalRotation;

    private Color originalColor;

    private float originalGlow;

    private Coroutine juiceCoroutine;

    private void Awake()
    {
        if (roundManager == null)
        {
            roundManager = FindFirstObjectByType<RoundManager>();
        }

        if (currentRoundText != null)
        {
            Transform textTransform =
                currentRoundText.transform;

            originalScale =
                textTransform.localScale;

            originalPosition =
                textTransform.localPosition;

            originalRotation =
                textTransform.localRotation;

            originalColor =
                currentRoundText.color;

            originalGlow =
                currentRoundText.fontMaterial.GetFloat(
                    ShaderUtilities.ID_GlowPower
                );
        }
    }

    private void OnEnable()
    {
        if (roundManager == null)
        {
            return;
        }

        roundManager.OnRoundChanged += UpdateRoundText;
    }

    private void Start()
    {
        if (roundManager == null)
        {
            UpdateRoundText(1);
            return;
        }

        UpdateRoundText(
            roundManager.GetCurrentRound()
        );
    }

    private void OnDisable()
    {
        if (roundManager == null)
        {
            return;
        }

        roundManager.OnRoundChanged -= UpdateRoundText;
    }

    private void UpdateRoundText(int round)
    {
        if (currentRoundText == null)
        {
            return;
        }

        roundNumber = round;
        RefreshRoundAndGoal();

        // Do not play the effect while Unity
        // is simply initializing the UI.
        if (!Application.isPlaying)
        {
            return;
        }

        PlayRoundChangeJuice();
    }

    // ------------------------------------------------------------
    // Round + goal
    // ------------------------------------------------------------

    private int roundNumber = 1;
    private EncounterDefinition shownEncounter;
    private int shownAltarHealth = -1;

    // The goal line follows the level and the altar's health.
    private void LateUpdate()
    {
        if (goalText == null)
            return;

        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        bool show = encounterManager != null &&
                    encounterManager.IsEncounterRunning() &&
                    encounterManager.CurrentEncounter != null;

        if (goalText.enabled != show)
            goalText.enabled = show;

        if (!show)
            return;

        if (shownEncounter != encounterManager.CurrentEncounter ||
            shownAltarHealth != GetAltarHealth())
            RefreshRoundAndGoal();
    }

    private static int GetAltarHealth()
    {
        BeaconBehav beacon = BeaconBehav.Instance;

        return beacon != null && beacon.Health != null
            ? beacon.Health.GetHealth()
            : -1;
    }

    private void RefreshRoundAndGoal()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        shownEncounter = encounterManager != null
            ? encounterManager.CurrentEncounter
            : null;

        shownAltarHealth = GetAltarHealth();

        bool timed = shownEncounter != null &&
            (shownEncounter.victoryCondition == VictoryCondition.SurviveRounds ||
             shownEncounter.victoryCondition == VictoryCondition.ProtectObject);

        // "Round 3 / 8" when the level lasts a set number of rounds.
        if (currentRoundText != null)
        {
            currentRoundText.text = timed
                ? $"{roundPrefix}{roundNumber} / {Mathf.Max(1, shownEncounter.roundsToSurvive)}"
                : roundPrefix + roundNumber;
        }

        if (goalText == null)
            return;

        if (shownEncounter == null)
        {
            goalText.text = "";
            return;
        }

        switch (shownEncounter.victoryCondition)
        {
            case VictoryCondition.SurviveRounds:
                goalText.text = "Survive the waves";
                break;

            case VictoryCondition.ProtectObject:
                goalText.text = shownAltarHealth < 0
                    ? "Protect the altar"
                    : $"Protect the altar   {shownAltarHealth} HP";
                break;

            case VictoryCondition.DefeatSpecificEnemy:
                goalText.text = "Defeat " + shownEncounter.encounterName;
                break;

            default:
                goalText.text = "Defeat all enemies";
                break;
        }
    }

    private void PlayRoundChangeJuice()
    {
        if (juiceCoroutine != null)
        {
            StopCoroutine(juiceCoroutine);
        }

        if (indicatorJuice == null && currentRoundText != null)
            indicatorJuice = currentRoundText.GetComponentInParent<roundindicatorJuice>();

        // The indicator's juice moves the text every frame. It does the
        // punch itself; here only the gold flash and glow, so the two
        // don't fight over the text's position and size.
        if (indicatorJuice != null && indicatorJuice.isActiveAndEnabled)
            indicatorJuice.PlayRoundPunch();

        juiceCoroutine =
            StartCoroutine(RoundChangeAnimation());
    }

    private roundindicatorJuice indicatorJuice;

    private bool JuiceMovesText =>
        indicatorJuice != null && indicatorJuice.isActiveAndEnabled;

    private IEnumerator RoundChangeAnimation()
    {
        Transform textTransform =
            currentRoundText.transform;

        if (!JuiceMovesText)
        {
            textTransform.localScale = originalScale;
            textTransform.localPosition = originalPosition;
            textTransform.localRotation = originalRotation;
        }

        currentRoundText.color =
            originalColor;

        SetGlow(originalGlow);

        float elapsed = 0f;

        while (elapsed < impactDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t =
                Mathf.Clamp01(
                    elapsed / impactDuration
                );

            // Fast magical "arrival".
            float eased =
                1f - Mathf.Pow(1f - t, 3f);

            if (!JuiceMovesText)
            {
                textTransform.localScale =
                    Vector3.Lerp(originalScale, originalScale * popScale, eased);

                textTransform.localPosition =
                    Vector3.Lerp(originalPosition, originalPosition + Vector3.up * floatHeight, eased);

                textTransform.localRotation =
                    Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, rotationAmount, eased)) * originalRotation;
            }

            // Golden color
            float colorT =
                Mathf.Clamp01(
                    elapsed / flashDuration
                );

            currentRoundText.color =
                Color.Lerp(
                    originalColor,
                    flashColor,
                    colorT
                );

            // Glow
            if (useGlow)
            {
                float glowT =
                    Mathf.Sin(
                        t * Mathf.PI
                    );

                SetGlow(
                    Mathf.Lerp(
                        originalGlow,
                        glowStrength,
                        glowT
                    )
                );
            }

            yield return null;
        }

        elapsed = 0f;

        Vector3 peakScale =
            originalScale * popScale;

        Vector3 peakPosition =
            originalPosition +
            Vector3.up * floatHeight;

        Quaternion peakRotation =
            Quaternion.Euler(
                0f,
                0f,
                rotationAmount
            ) *
            originalRotation;

        while (elapsed < settleDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t =
                Mathf.Clamp01(
                    elapsed / settleDuration
                );

            // Smooth, graceful settle.
            float eased =
                Mathf.Sin(
                    t * Mathf.PI * 0.5f
                );

            if (!JuiceMovesText)
            {
                textTransform.localScale = Vector3.Lerp(peakScale, originalScale, eased);
                textTransform.localPosition = Vector3.Lerp(peakPosition, originalPosition, eased);
                textTransform.localRotation = Quaternion.Lerp(peakRotation, originalRotation, eased);
            }

            // Color back to normal
            currentRoundText.color =
                Color.Lerp(
                    flashColor,
                    originalColor,
                    Mathf.Clamp01(
                        t * 1.25f
                    )
                );

            // Glow fades out
            if (useGlow)
            {
                float glowT =
                    1f - t;

                SetGlow(
                    Mathf.Lerp(
                        originalGlow,
                        glowStrength,
                        glowT
                    )
                );
            }

            yield return null;
        }

        if (!JuiceMovesText)
        {
            textTransform.localScale = originalScale;
            textTransform.localPosition = originalPosition;
            textTransform.localRotation = originalRotation;
        }

        currentRoundText.color =
            originalColor;

        SetGlow(originalGlow);

        juiceCoroutine = null;
    }

    private void SetGlow(float value)
    {
        if (!useGlow ||
            currentRoundText == null ||
            currentRoundText.fontMaterial == null)
        {
            return;
        }

        currentRoundText.fontMaterial.SetFloat(
            ShaderUtilities.ID_GlowPower,
            value
        );
    }
}
