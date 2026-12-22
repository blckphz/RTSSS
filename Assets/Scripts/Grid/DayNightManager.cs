using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Day or night for the current fight: sets the global 2D light and is
// asked by abilities (Day Only / Night Only) and units (day / night
// bonuses). The encounter sets it when the fight starts.
public class DayNightManager : MonoBehaviour
{
    [Header("Global Light")]
    [SerializeField]
    private Light2D globalLight;

    [Header("Current State")]
    [SerializeField]
    private DayNight currentDayNight = DayNight.Day;

    [Header("Day Settings")]
    [SerializeField]
    private Color dayColor = Color.white;

    [SerializeField]
    [Range(0f, 1f)]
    private float dayIntensity = 1f;

    [Header("Night Settings")]
    [SerializeField]
    private Color nightColor = new Color(0.25f, 0.3f, 0.5f);

    [SerializeField]
    [Range(0f, 1f)]
    private float nightIntensity = 0.35f;

    [Header("Change")]
    [Tooltip("Seconds the light takes to fade when it turns day or night " +
             "during play. 0 = at once. The first light of a scene is always at once.")]
    [SerializeField, Min(0f)]
    private float fadeDuration = 0.8f;

    // The manager of the loaded scene (null when there is none).
    public static DayNightManager Instance { get; private set; }

    // Fired when it turns day or night (not when set to what it already is).
    public static event Action<DayNight> Changed;

    private Coroutine fadeRoutine;

    private void Awake()
    {
        Instance = this;

        if (globalLight == null)
            globalLight = FindGlobalLight();

        ApplyCurrentLighting(true);
    }

    private void OnEnable()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        if (Instance == this)
            Instance = null;

        // Never stay stuck halfway through a fade.
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
            ApplyCurrentLighting(true);
        }
    }

    // The scene's global light. Any Light2D was picked before, so a
    // spot or point light could be dimmed instead of the whole scene.
    private static Light2D FindGlobalLight()
    {
        Light2D[] lights = FindObjectsByType<Light2D>(FindObjectsSortMode.None);

        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].lightType == Light2D.LightType.Global)
                return lights[i];
        }

        return lights.Length > 0 ? lights[0] : null;
    }

    public void SetDayNight(DayNight dayNight)
    {
        if (dayNight == DayNight.Day)
        {
            SetDay();
        }
        else
        {
            SetNight();
        }
    }

    public void SetDay()
    {
        SetState(DayNight.Day);
    }

    public void SetNight()
    {
        SetState(DayNight.Night);
    }

    private void SetState(DayNight state)
    {
        bool changed = currentDayNight != state;

        currentDayNight = state;
        ApplyCurrentLighting(false);

        if (changed)
            Changed?.Invoke(state);
    }

    private void ApplyCurrentLighting(bool instant)
    {
        if (globalLight == null)
            return;

        Color color = IsDay() ? dayColor : nightColor;
        float intensity = IsDay() ? dayIntensity : nightIntensity;

        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }

        if (instant || fadeDuration <= 0f || !isActiveAndEnabled)
        {
            globalLight.color = color;
            globalLight.intensity = intensity;
            return;
        }

        fadeRoutine = StartCoroutine(FadeLight(color, intensity));
    }

    private IEnumerator FadeLight(Color color, float intensity)
    {
        Color startColor = globalLight.color;
        float startIntensity = globalLight.intensity;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / fadeDuration)
        {
            float ease = Mathf.SmoothStep(0f, 1f, t);

            globalLight.color = Color.Lerp(startColor, color, ease);
            globalLight.intensity = Mathf.Lerp(startIntensity, intensity, ease);

            yield return null;
        }

        globalLight.color = color;
        globalLight.intensity = intensity;
        fadeRoutine = null;
    }

    public DayNight GetCurrentDayNight()
    {
        return currentDayNight;
    }

    public bool IsDay()
    {
        return currentDayNight == DayNight.Day;
    }

    public bool IsNight()
    {
        return currentDayNight == DayNight.Night;
    }
}