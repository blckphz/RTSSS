using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class CamMainMenu : MonoBehaviour
{
    [Header("Camera & Targets")]
    [SerializeField] private CinemachineCamera mainCamera;

    [Tooltip("First camera destination")]
    [SerializeField] private Transform target;

    [Tooltip("Second camera destination")]
    [SerializeField] private Transform secondTarget;

    [Header("Camera Motion")]
    [Tooltip("Seconds for the camera to travel and zoom to a target and settle.")]
    [SerializeField, Min(0.05f)] private float transitionDuration = 0.6f;

    [Tooltip("0 = glides straight in. Higher = travels a little past the target and springs back.")]
    [SerializeField, Range(0f, 1f)] private float overshoot = 0.75f;

    [Header("Zoom Settings")]
    [SerializeField, Min(1f)] private float baseZoom = 5f;

    [Tooltip("Zoom amount for first target")]
    [SerializeField] private float zoomAmount = 1.5f;

    [Tooltip("Zoom amount for second target")]
    [SerializeField] private float secondZoomAmount = 2.5f;

    [Header("Juice: Subtle Camera Drift at Target")]
    [SerializeField] private bool enableTargetDrift = true;
    [SerializeField] private float driftAmplitude = 0.08f;
    [SerializeField] private float driftFrequency = 1.2f;
    [Tooltip("Seconds for the drift to fade in after the camera arrives, so it never jumps.")]
    [SerializeField, Min(0.01f)] private float driftFadeIn = 0.8f;

    [Header("Main Menu UI")]
    [SerializeField] private GameObject menuObject;
    [SerializeField] private CanvasGroup menuCanvasGroup;

    [Header("Zoom Active UI")]
    [SerializeField] private GameObject zoomActiveObject;
    [SerializeField] private CanvasGroup zoomCanvasGroup;

    [Header("UI Transitions")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.35f;
    [SerializeField, Min(0f)] private float transitionPause = 0.15f;
    [SerializeField, Range(0.5f, 1f)] private float scaleAmount = 0.94f;
    [SerializeField, Range(1f, 1.3f)] private float zoomUIStartScale = 1.06f;

    [Header("UI Floating Animation")]
    [SerializeField] private bool enableFloating = true;
    [SerializeField] private float floatHeight = 8f;
    [SerializeField] private float floatSpeed = 1.5f;

    private Vector3 _homePosition;
    private Vector3 _targetDestination;
    private Vector3 _activeDriftOffset;

    private Vector3 _menuOriginalScale;
    private Vector3 _zoomOriginalScale;
    private Vector3 _zoomObjectOriginalPosition;

    private float _targetZoomValue;

    private bool _isAtTarget;
    private bool _isTransitioning;
    private float _arrivedTime;

    private Coroutine _cameraCoroutine;
    private Coroutine _uiCoroutine;
    private Coroutine _floatCoroutine;

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = GetComponent<CinemachineCamera>();
    }

    private void Start()
    {
        if (mainCamera == null)
        {
            enabled = false;
            return;
        }

        _homePosition = mainCamera.transform.position;
        _targetDestination = _homePosition;

        _targetZoomValue = Mathf.Max(1f, baseZoom);

        ApplyZoomImmediate(_targetZoomValue);

        if (menuObject != null)
            _menuOriginalScale = menuObject.transform.localScale;

        if (zoomActiveObject != null)
        {
            _zoomOriginalScale = zoomActiveObject.transform.localScale;

            _zoomObjectOriginalPosition =
                zoomActiveObject.transform.localPosition;

            zoomActiveObject.SetActive(false);
        }

        ConfigureCanvasGroup(
            menuCanvasGroup,
            alpha: 1f,
            interactable: true,
            blocksRaycasts: true
        );

        ConfigureCanvasGroup(
            zoomCanvasGroup,
            alpha: 0f,
            interactable: false,
            blocksRaycasts: false
        );
    }

    private void Update()
    {
        if (Mouse.current != null &&
            Mouse.current.rightButton.wasPressedThisFrame &&
            _isAtTarget &&
            !_isTransitioning)
        {
            GoBack();
        }

        if (enableTargetDrift &&
            _isAtTarget &&
            !_isTransitioning &&
            mainCamera != null)
        {
            // Starts at zero and fades in, so there is no jump on arrival.
            float since = Time.time - _arrivedTime;
            float weight = Mathf.SmoothStep(0f, 1f, since / driftFadeIn);
            float t = since * driftFrequency;

            _activeDriftOffset = new Vector3(
                Mathf.Sin(t),
                Mathf.Sin(t * 0.85f + 0.6f) - Mathf.Sin(0.6f),
                0f
            ) * (driftAmplitude * weight);

            mainCamera.transform.position =
                _targetDestination + _activeDriftOffset;
        }
    }

    // First zoom

    public void GoToTarget()
    {
        if (mainCamera == null || target == null)
            return;

        // New Game: war drum and horns.
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayNewGame();

        _isAtTarget = true;
        _activeDriftOffset = Vector3.zero;

        _targetDestination = new Vector3(
            target.position.x,
            target.position.y,
            _homePosition.z
        );

        _targetZoomValue = Mathf.Max(
            1f,
            baseZoom - zoomAmount
        );

        StartCameraMoveAndZoom(_targetDestination, _targetZoomValue);

        RestartUISequence(ShowZoomUISequence());
    }

    // Second zoom

    public void GoToSecondTarget()
    {
        if (mainCamera == null || secondTarget == null)
            return;

        _isAtTarget = true;
        _activeDriftOffset = Vector3.zero;

        _targetDestination = new Vector3(
            secondTarget.position.x,
            secondTarget.position.y,
            _homePosition.z
        );

        _targetZoomValue = Mathf.Max(
            1f,
            baseZoom - secondZoomAmount
        );

        StartCameraMoveAndZoom(_targetDestination, _targetZoomValue);

        RestartUISequence(ShowZoomUISequence());
    }

    // Return to main menu

    public void GoBack()
    {
        if (mainCamera == null)
            return;

        _isAtTarget = false;
        _activeDriftOffset = Vector3.zero;

        _targetDestination = _homePosition;

        _targetZoomValue = Mathf.Max(1f, baseZoom);

        StartCameraMoveAndZoom(_targetDestination, _targetZoomValue);

        RestartUISequence(HideZoomUISequence());
    }

    private void StartCameraMoveAndZoom(Vector3 destination, float desiredZoom)
    {
        if (_cameraCoroutine != null)
            StopCoroutine(_cameraCoroutine);

        _cameraCoroutine = StartCoroutine(
            CameraMoveAndZoomRoutine(destination, desiredZoom));
    }

    // Position and zoom follow one damped spring, so they start, overshoot
    // and settle together. The spring starts at rest and its speed never
    // jumps, which keeps the move smooth from the first frame to the last.
    private IEnumerator CameraMoveAndZoomRoutine(Vector3 destination, float desiredZoom)
    {
        _isTransitioning = true;

        Transform camTransform = mainCamera.transform;
        Vector3 startPos = camTransform.position;
        float startZoom = GetCurrentZoom();

        float duration = Mathf.Max(0.05f, transitionDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            // Ease in: time starts slow and reaches full speed, then the
            // spring carries it past the target and eases it back out.
            float u = Mathf.Min(elapsed, duration) / duration;
            float easedTime = (2f * u * u - u * u * u) * duration;
            float p = SpringProgress(easedTime, duration);

            camTransform.position = Vector3.LerpUnclamped(startPos, destination, p);
            ApplyZoomImmediate(Mathf.Max(1f, Mathf.LerpUnclamped(startZoom, desiredZoom, p)));

            yield return null;
        }

        camTransform.position = destination;
        ApplyZoomImmediate(desiredZoom);

        _arrivedTime = Time.time;
        _isTransitioning = false;
        _cameraCoroutine = null;
    }

    // Step response of a damped spring, scaled so it has settled (within
    // about 0.2%) at the end of the duration. Damping 1 never overshoots;
    // lower damping overshoots more (about 2% at the default setting).
    private float SpringProgress(float time, float duration)
    {
        float damping = Mathf.Lerp(1f, 0.55f, overshoot);
        float omega = 6.2f / (damping * duration);
        float decay = Mathf.Exp(-damping * omega * time);

        if (damping >= 0.999f)
            return 1f - decay * (1f + omega * time);

        float omegaD = omega * Mathf.Sqrt(1f - damping * damping);
        return 1f - decay * (Mathf.Cos(omegaD * time) +
                             damping * omega / omegaD * Mathf.Sin(omegaD * time));
    }
    private float GetCurrentZoom()
    {
        LensSettings lens = mainCamera.Lens;

        return lens.Orthographic
            ? lens.OrthographicSize
            : lens.FieldOfView;
    }

    private void ApplyZoomImmediate(float zoomValue)
    {
        LensSettings lens = mainCamera.Lens;

        if (lens.Orthographic)
            lens.OrthographicSize = zoomValue;
        else
            lens.FieldOfView = zoomValue;

        mainCamera.Lens = lens;
    }

    private void RestartUISequence(IEnumerator routine)
    {
        if (_uiCoroutine != null)
            StopCoroutine(_uiCoroutine);

        _uiCoroutine = StartCoroutine(routine);
    }

    private IEnumerator ShowZoomUISequence()
    {
        yield return AnimateUI(
            menuObject,
            menuCanvasGroup,
            _menuOriginalScale,
            scaleAmount,
            targetAlpha: 0f
        );

        if (transitionPause > 0f)
            yield return new WaitForSeconds(transitionPause);

        if (zoomActiveObject != null)
        {
            zoomActiveObject.SetActive(true);

            yield return AnimateUI(
                zoomActiveObject,
                zoomCanvasGroup,
                _zoomOriginalScale,
                zoomUIStartScale,
                targetAlpha: 1f
            );

            if (enableFloating)
                StartFloating();
        }

        _uiCoroutine = null;
    }

    private IEnumerator HideZoomUISequence()
    {
        StopFloating();

        yield return AnimateUI(
            zoomActiveObject,
            zoomCanvasGroup,
            _zoomOriginalScale,
            zoomUIStartScale,
            targetAlpha: 0f
        );

        if (transitionPause > 0f)
            yield return new WaitForSeconds(transitionPause);

        if (menuObject != null)
        {
            menuObject.SetActive(true);

            yield return AnimateUI(
                menuObject,
                menuCanvasGroup,
                _menuOriginalScale,
                scaleAmount,
                targetAlpha: 1f
            );
        }

        _uiCoroutine = null;
    }

    private IEnumerator AnimateUI(
        GameObject obj,
        CanvasGroup group,
        Vector3 originalScale,
        float scaleFactor,
        float targetAlpha)
    {
        if (obj == null)
            yield break;

        Vector3 startScale = obj.transform.localScale;

        Vector3 endScale = originalScale * scaleFactor;

        float startAlpha = group != null
            ? group.alpha
            : 1f;

        if (group != null)
        {
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        float elapsed = 0f;

        float duration = Mathf.Max(0.01f, fadeDuration);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01(elapsed / duration)
            );

            obj.transform.localScale = Vector3.Lerp(
                startScale,
                endScale,
                t
            );

            if (group != null)
            {
                group.alpha = Mathf.Lerp(
                    startAlpha,
                    targetAlpha,
                    t
                );
            }

            yield return null;
        }

        obj.transform.localScale = endScale;

        bool isVisible = targetAlpha > 0.01f;

        bool isInteractive = targetAlpha > 0.99f;

        ConfigureCanvasGroup(
            group,
            targetAlpha,
            isInteractive,
            isVisible
        );

        if (!isVisible)
            obj.SetActive(false);
    }

    private static void ConfigureCanvasGroup(
        CanvasGroup group,
        float alpha,
        bool interactable,
        bool? blocksRaycasts = null)
    {
        if (group == null)
            return;

        group.alpha = alpha;

        group.interactable = interactable;

        group.blocksRaycasts =
            blocksRaycasts ?? interactable;
    }

    private void StartFloating()
    {
        StopFloating();

        _floatCoroutine = StartCoroutine(
            FloatAnimationRoutine()
        );
    }

    private void StopFloating()
    {
        if (_floatCoroutine != null)
        {
            StopCoroutine(_floatCoroutine);

            _floatCoroutine = null;
        }

        if (zoomActiveObject != null)
        {
            zoomActiveObject.transform.localPosition =
                _zoomObjectOriginalPosition;
        }
    }

    private IEnumerator FloatAnimationRoutine()
    {
        while (zoomActiveObject != null &&
               zoomActiveObject.activeSelf)
        {
            float offset = Mathf.Sin(
                Time.time * floatSpeed
            ) * floatHeight;

            zoomActiveObject.transform.localPosition =
                _zoomObjectOriginalPosition +
                Vector3.up * offset;

            yield return null;
        }

        _floatCoroutine = null;
    }
}
