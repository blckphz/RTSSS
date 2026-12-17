
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

public class CamMainMenu : MonoBehaviour
{
    // ==========================================
    // CAMERA & TARGETS
    // ==========================================

    [Header("Camera & Targets")]
    [SerializeField] private CinemachineCamera mainCamera;

    [Tooltip("First camera destination")]
    [SerializeField] private Transform target;

    [Tooltip("Second camera destination")]
    [SerializeField] private Transform secondTarget;


    // ==========================================
    // MOVEMENT SETTINGS
    // ==========================================

    [Header("Movement Settings")]
    [SerializeField, Min(0.01f)] private float moveDuration = 1.1f;

    [SerializeField]
    private AnimationCurve moveCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 1.8f),
        new Keyframe(0.75f, 1.06f, 0.2f, -0.4f),
        new Keyframe(1f, 1f, 0f, 0f)
    );


    // ==========================================
    // ZOOM SETTINGS
    // ==========================================

    [Header("Zoom Settings")]
    [SerializeField, Min(1f)] private float baseZoom = 5f;

    [Tooltip("Zoom amount for first target")]
    [SerializeField] private float zoomAmount = 1.5f;

    [Tooltip("Zoom amount for second target")]
    [SerializeField] private float secondZoomAmount = 2.5f;

    [SerializeField, Min(0.01f)] private float zoomDuration = 1.35f;

    [SerializeField]
    private AnimationCurve zoomCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0.6f),
        new Keyframe(0.55f, 0.45f, 1.3f, 1.3f),
        new Keyframe(1f, 1f, 0f, 0f)
    );


    // ==========================================
    // CAMERA DRIFT
    // ==========================================

    [Header("Juice: Subtle Camera Drift at Target")]
    [SerializeField] private bool enableTargetDrift = true;
    [SerializeField] private float driftAmplitude = 0.08f;
    [SerializeField] private float driftFrequency = 1.2f;


    // ==========================================
    // MAIN MENU UI
    // ==========================================

    [Header("Main Menu UI")]
    [SerializeField] private GameObject menuObject;
    [SerializeField] private CanvasGroup menuCanvasGroup;


    // ==========================================
    // ZOOM ACTIVE UI
    // ==========================================

    [Header("Zoom Active UI")]
    [SerializeField] private GameObject zoomActiveObject;
    [SerializeField] private CanvasGroup zoomCanvasGroup;


    // ==========================================
    // UI TRANSITIONS
    // ==========================================

    [Header("UI Transitions")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.35f;
    [SerializeField, Min(0f)] private float transitionPause = 0.15f;
    [SerializeField, Range(0.5f, 1f)] private float scaleAmount = 0.94f;
    [SerializeField, Range(1f, 1.3f)] private float zoomUIStartScale = 1.06f;


    // ==========================================
    // FLOATING ANIMATION
    // ==========================================

    [Header("UI Floating Animation")]
    [SerializeField] private bool enableFloating = true;
    [SerializeField] private float floatHeight = 8f;
    [SerializeField] private float floatSpeed = 1.5f;


    // ==========================================
    // PRIVATE VARIABLES
    // ==========================================

    private Vector3 _homePosition;
    private Vector3 _targetDestination;
    private Vector3 _activeDriftOffset;

    private Vector3 _menuOriginalScale;
    private Vector3 _zoomOriginalScale;
    private Vector3 _zoomObjectOriginalPosition;

    private float _targetZoomValue;

    private bool _isAtTarget;
    private bool _isTransitioning;

    private Coroutine _cameraCoroutine;
    private Coroutine _uiCoroutine;
    private Coroutine _floatCoroutine;


    // ==========================================
    // UNITY
    // ==========================================

    private void Awake()
    {
        if (mainCamera == null)
            mainCamera = GetComponent<CinemachineCamera>();
    }


    private void Start()
    {
        if (mainCamera == null)
        {
            Debug.LogWarning(
                $"{nameof(CamMainMenu)} on '{name}' has no CinemachineCamera assigned.",
                this
            );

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
            float t = Time.time * driftFrequency;

            _activeDriftOffset = new Vector3(
                Mathf.Sin(t) * driftAmplitude,
                Mathf.Cos(t * 0.85f) * driftAmplitude * 0.75f,
                0f
            );

            mainCamera.transform.position =
                _targetDestination + _activeDriftOffset;
        }
    }


    // ==========================================
    // PUBLIC NAVIGATION ACTIONS
    // ==========================================

    // FIRST ZOOM

    public void GoToTarget()
    {
        if (mainCamera == null || target == null)
            return;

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

        StartCameraMoveAndZoom(
            _targetDestination,
            _targetZoomValue,
            snapOnFinish: false
        );

        RestartUISequence(ShowZoomUISequence());
    }


    // SECOND ZOOM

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

        StartCameraMoveAndZoom(
            _targetDestination,
            _targetZoomValue,
            snapOnFinish: false
        );

        RestartUISequence(ShowZoomUISequence());
    }


    // RETURN TO MAIN MENU

    public void GoBack()
    {
        if (mainCamera == null)
            return;

        _isAtTarget = false;
        _activeDriftOffset = Vector3.zero;

        _targetDestination = _homePosition;

        _targetZoomValue = Mathf.Max(1f, baseZoom);

        StartCameraMoveAndZoom(
            _targetDestination,
            _targetZoomValue,
            snapOnFinish: true
        );

        RestartUISequence(HideZoomUISequence());
    }


    // ==========================================
    // CAMERA MOVEMENT & ZOOM
    // ==========================================

    private void StartCameraMoveAndZoom(
        Vector3 destination,
        float desiredZoom,
        bool snapOnFinish)
    {
        if (_cameraCoroutine != null)
            StopCoroutine(_cameraCoroutine);

        _cameraCoroutine = StartCoroutine(
            CameraMoveAndZoomRoutine(
                destination,
                desiredZoom,
                snapOnFinish
            )
        );
    }


    private IEnumerator CameraMoveAndZoomRoutine(
        Vector3 destination,
        float desiredZoom,
        bool snapOnFinish)
    {
        _isTransitioning = true;

        Transform camTransform = mainCamera.transform;

        Vector3 startPos = camTransform.position;

        float startZoom = GetCurrentZoom();

        float moveDur = Mathf.Max(0.01f, moveDuration);
        float zoomDur = Mathf.Max(0.01f, zoomDuration);

        float totalDuration = Mathf.Max(moveDur, zoomDur);

        float elapsed = 0f;

        while (elapsed < totalDuration)
        {
            elapsed += Time.deltaTime;

            float moveNormalized = Mathf.Clamp01(
                elapsed / moveDur
            );

            float moveEval = moveCurve.Evaluate(
                moveNormalized
            );

            camTransform.position = Vector3.LerpUnclamped(
                startPos,
                destination,
                moveEval
            );

            float zoomNormalized = Mathf.Clamp01(
                elapsed / zoomDur
            );

            float zoomEval = zoomCurve.Evaluate(
                zoomNormalized
            );

            float currentZoom = Mathf.LerpUnclamped(
                startZoom,
                desiredZoom,
                zoomEval
            );

            ApplyZoomImmediate(
                Mathf.Max(1f, currentZoom)
            );

            yield return null;
        }

        camTransform.position = destination;

        ApplyZoomImmediate(desiredZoom);

        if (snapOnFinish)
            ResetCameraZoom();

        _isTransitioning = false;
        _cameraCoroutine = null;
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


    private void ResetCameraZoom()
    {
        float safeBase = Mathf.Max(1f, baseZoom);

        _targetZoomValue = safeBase;

        ApplyZoomImmediate(safeBase);
    }


    // ==========================================
    // UI TRANSITIONS
    // ==========================================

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

        ResetCameraZoom();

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


    // ==========================================
    // FLOATING ANIMATION
    // ==========================================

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
