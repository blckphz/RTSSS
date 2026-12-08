
using UnityEngine;
using Unity.Cinemachine;
using StackTrace = System.Diagnostics.StackTrace;
using StackFrame = System.Diagnostics.StackFrame;
using System.IO;

public class ScreenShaker : MonoBehaviour
{
    public static ScreenShaker Instance { get; private set; }

    // =====================================================
    // CINEMACHINE
    // =====================================================

    [Header("Cinemachine")]
    [SerializeField]
    private CinemachineCamera cinemachineCamera;

    private CinemachineBasicMultiChannelPerlin perlin;

    // =====================================================
    // SHAKE STATE
    // =====================================================

    private float shakeTimer;
    private float shakeTimerTotal;
    private float startingIntensity;

    // =====================================================
    // DEBUG
    // =====================================================

    [Header("Debug")]
    [SerializeField]
    private bool debugShakeCalls = true;

    [SerializeField]
    private bool showFullStackTrace = false;

    // =====================================================
    // UNITY
    // =====================================================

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
            Debug.LogError("[ScreenShaker] Could not find a CinemachineCamera!");
            return;
        }

        if (perlin == null)
        {
            Debug.LogError(
                "[ScreenShaker] CinemachineBasicMultiChannelPerlin missing!",
                cinemachineCamera
            );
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
            perlin.AmplitudeGain = Mathf.Lerp(0f, startingIntensity, t);
            perlin.FrequencyGain = 1f;
        }
        else
        {
            ResetPerlin();
        }
    }

    // =====================================================
    // SHAKE
    // =====================================================

    public void Shake(float intensity, float duration = 0.15f)
    {
        if (perlin == null)
        {
            Debug.LogWarning("[ScreenShaker] Shake requested, but Perlin noise is not connected!");
            return;
        }

        // -------------------------------------------------
        // DEBUG CALLER INFORMATION
        // -------------------------------------------------

        if (debugShakeCalls)
        {
            StackTrace stackTrace = new StackTrace(1, true);

            StackFrame callerFrame = stackTrace.GetFrame(0);

            string callerInfo = "Unknown caller";

            if (callerFrame != null)
            {
                var method = callerFrame.GetMethod();

                string scriptName = method?.DeclaringType?.Name ?? "Unknown Script";
                string methodName = method?.Name ?? "Unknown Method";

                string fileName = callerFrame.GetFileName();
                int lineNumber = callerFrame.GetFileLineNumber();

                callerInfo = $"{scriptName}.{methodName}()";

                if (!string.IsNullOrEmpty(fileName))
                {
                    callerInfo += $" | {Path.GetFileName(fileName)}:{lineNumber}";
                }
            }

            Debug.Log(
                $"<color=orange>[SCREEN SHAKE]</color>\n" +
                $"Called from: {callerInfo}\n" +
                $"Intensity: {intensity}\n" +
                $"Duration: {duration}",
                this
            );



            if (showFullStackTrace)
            {
                UnityEngine.Debug.Log(stackTrace.ToString(), this);
            }
        }

        // -------------------------------------------------
        // PROTECT AGAINST INVALID VALUES
        // -------------------------------------------------

        // Scaled by the Screen Shake slider in the options menu.
        startingIntensity =
            Mathf.Max(0f, intensity) * GameSettings.ScreenShake;
        shakeTimerTotal = Mathf.Max(0.01f, duration);
        shakeTimer = shakeTimerTotal;

        perlin.AmplitudeGain = startingIntensity;
        perlin.FrequencyGain = 1f;
    }

    // =====================================================
    // STATIC SHAKE
    // =====================================================

    public static void ShakeScreen(float intensity, float duration = 0.15f)
    {
        if (Instance == null)
        {
            Debug.LogWarning("[ScreenShaker] Instance not found!");
            return;
        }

        Instance.Shake(intensity, duration);
    }

    // =====================================================
    // HELPER METHODS
    // =====================================================

    private void ResetPerlin()
    {
        if (perlin != null)
        {
            perlin.AmplitudeGain = 0f;
            perlin.FrequencyGain = 0f;
        }
    }
}
