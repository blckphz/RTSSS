using UnityEngine;
using Unity.Cinemachine;

public class ScreenShaker : MonoBehaviour
{
    public static ScreenShaker Instance { get; private set; }

    [Header("Cinemachine")]
    [SerializeField]
    private CinemachineCamera cinemachineCamera;

    private CinemachineBasicMultiChannelPerlin perlin;

    private float shakeTimer;
    private float shakeTimerTotal;
    private float startingIntensity;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (cinemachineCamera == null)
        {
            cinemachineCamera = GetComponent<CinemachineCamera>()
                ?? FindFirstObjectByType<CinemachineCamera>();
        }

        if (cinemachineCamera != null)
        {
            perlin = cinemachineCamera.GetComponent<CinemachineBasicMultiChannelPerlin>();
        }

        if (cinemachineCamera == null)
        {
            return;
        }

        if (perlin == null)
        {
            return;
        }

        ResetPerlin();
    }

    private void Update()
    {
        if (perlin == null || shakeTimer <= 0f)
            return;

        shakeTimer -= Time.unscaledDeltaTime;

        if (shakeTimer > 0f)
        {
            float t = shakeTimer / shakeTimerTotal;
            // Falls off quickly at first, so hits feel sharp rather than wobbly.
            perlin.AmplitudeGain = startingIntensity * t * t;
            perlin.FrequencyGain = 1f;
        }
        else
        {
            ResetPerlin();
        }
    }

    public void Shake(float intensity, float duration = 0.15f)
    {
        if (perlin == null)
        {
            return;
        }

        // A weaker shake never cuts off a stronger one still playing.
        float current = shakeTimer > 0f
            ? startingIntensity * (shakeTimer / shakeTimerTotal) * (shakeTimer / shakeTimerTotal)
            : 0f;
        if (Mathf.Max(0f, intensity) * GameSettings.ScreenShake < current)
            return;

        // Scaled by the Screen Shake slider in the options menu.
        startingIntensity =
            Mathf.Max(0f, intensity) * GameSettings.ScreenShake;
        shakeTimerTotal = Mathf.Max(0.01f, duration);
        shakeTimer = shakeTimerTotal;

        perlin.AmplitudeGain = startingIntensity;
        perlin.FrequencyGain = 1f;
    }

    public static void ShakeScreen(float intensity, float duration = 0.15f)
    {
        if (Instance == null)
        {
            return;
        }

        Instance.Shake(intensity, duration);
    }

    private void ResetPerlin()
    {
        if (perlin != null)
        {
            perlin.AmplitudeGain = 0f;
            perlin.FrequencyGain = 0f;
        }
    }
}
