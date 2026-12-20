
using System.Collections.Generic;
using UnityEngine;

public class ConditionManager : MonoBehaviour, IconditionsPuller
{
    // ============================================================
    // SHADER
    // ============================================================

    private const string StunIntensityProperty = "_StunIntensity";

    private static readonly int StunIntensityID =
        Shader.PropertyToID(StunIntensityProperty);

    private const float StunIntensityOn = 0.3f;
    private const float StunIntensityOff = 0f;

    // ============================================================
    // STUN VISUAL
    // ============================================================

    [Header("Stun Visual")]

    [SerializeField]
    private bool useStunVisual = true;

    [SerializeField]
    private bool smoothStunVisual = true;

    [SerializeField, Min(0.01f)]
    private float visualFadeSpeed = 8f;

    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propertyBlock;
    private float currentStunIntensity;

    // Last value written to the renderers. The property block is only
    // written again when the intensity actually changes, instead of on
    // every renderer of every unit every frame.
    private float appliedStunIntensity = float.NaN;

    // ============================================================
    // CONDITION REMOVAL SHAKE
    // ============================================================

    [Header("Condition Removal Shake")]

    [SerializeField]
    private bool useRemovalShake = true;

    [SerializeField, Min(0.01f)]
    private float shakeDuration = 0.18f;

    [SerializeField, Min(0f)]
    private float shakeStrength = 0.06f;

    private Transform shakeTransform;
    private Vector3 shakeOriginalPosition;
    private float shakeTimer;
    private bool isShaking;

    // ============================================================
    // UNITY
    // ============================================================

    private void Awake()
    {
        cachedRenderers =
            GetComponentsInChildren<Renderer>(true);

        propertyBlock = new MaterialPropertyBlock();

        currentStunIntensity = StunIntensityOff;

        shakeTransform = transform;

        SetStunVisualImmediate(StunIntensityOff);
    }

    private void Update()
    {
        UpdateStunVisual();
        UpdateRemovalShake();
    }

    // ============================================================
    // STUN VISUAL
    // ============================================================

    private void UpdateStunVisual()
    {
        if (!useStunVisual)
            return;

        bool stunned =
            StatusEffectManager.IsStunned(gameObject);

        float targetIntensity =
            stunned ? StunIntensityOn : StunIntensityOff;

        if (smoothStunVisual)
        {
            currentStunIntensity = Mathf.MoveTowards(
                currentStunIntensity,
                targetIntensity,
                visualFadeSpeed * Time.deltaTime
            );
        }
        else
        {
            currentStunIntensity = targetIntensity;
        }

        SetStunVisual(currentStunIntensity);
    }

    // ============================================================
    // CONDITIONS
    // ============================================================

    public List<string> GetConditions()
    {
        List<string> conditions = new List<string>();

        StatusEffectManager.AppendConditionLabels(
            gameObject,
            conditions
        );

        return conditions;
    }

    // ============================================================
    // CONDITION REMOVAL SHAKE
    // ============================================================

    public void TriggerRemovalShake()
    {
        if (!useRemovalShake || shakeTransform == null)
            return;

        if (isShaking)
        {
            shakeTransform.localPosition =
                shakeOriginalPosition;
        }

        shakeOriginalPosition =
            shakeTransform.localPosition;

        shakeTimer = shakeDuration;

        isShaking = true;
    }

    private void UpdateRemovalShake()
    {
        if (!isShaking || shakeTransform == null)
            return;

        shakeTimer -= Time.deltaTime;

        if (shakeTimer <= 0f)
        {
            shakeTransform.localPosition =
                shakeOriginalPosition;

            isShaking = false;

            return;
        }

        float intensity =
            shakeTimer / shakeDuration;

        Vector2 randomOffset =
            Random.insideUnitCircle *
            shakeStrength *
            intensity;

        shakeTransform.localPosition =
            shakeOriginalPosition +
            new Vector3(
                randomOffset.x,
                randomOffset.y,
                0f
            );
    }

    // ============================================================
    // SHADER VISUAL
    // ============================================================

    private void SetStunVisual(float intensity)
    {
        if (!useStunVisual || cachedRenderers == null)
            return;

        if (intensity == appliedStunIntensity)
            return;

        appliedStunIntensity = intensity;

        for (int i = 0; i < cachedRenderers.Length; i++)
        {
            Renderer renderer = cachedRenderers[i];

            if (renderer == null)
                continue;

            if (renderer.sharedMaterial == null ||
                !renderer.sharedMaterial.HasProperty(StunIntensityID))
            {
                continue;
            }

            renderer.GetPropertyBlock(propertyBlock);

            propertyBlock.SetFloat(
                StunIntensityID,
                intensity
            );

            renderer.SetPropertyBlock(propertyBlock);
        }
    }

    // ============================================================
    // IMMEDIATE SHADER UPDATE
    // ============================================================

    private void SetStunVisualImmediate(float intensity)
    {
        currentStunIntensity = intensity;

        SetStunVisual(intensity);
    }
}
