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
    [Tooltip("Off: the camera holds still at the class select.")]
    [SerializeField] private bool enableTargetDrift = false;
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

    [Header("UI Entrance (pieces pop in one by one)")]
    [Tooltip("Delay between one piece and the next.")]
    [SerializeField, Min(0f)] private float entranceStagger = 0.04f;
    [SerializeField, Min(0.01f)] private float entranceDuration = 0.3f;
    [Tooltip("How far each piece drops in from, as a share of its own height.")]
    [SerializeField] private float entranceDrop = 0.6f;
    [Tooltip("Start tilt of each piece (alternates left / right), degrees.")]
    [SerializeField] private float entranceTilt = 9f;
    [Tooltip("Seconds for the whole canvas to fade in under the pop.")]
    [SerializeField, Min(0.01f)] private float entranceFade = 0.15f;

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

    // Each pop-in piece's resting place, read once at Start so an
    // interrupted animation can never become the new "rest".
    private struct RestPose
    {
        public RectTransform rect;
        public Vector2 position;
        public Vector3 scale;
        public Quaternion rotation;
    }

    private readonly System.Collections.Generic.List<RestPose> _menuPieces =
        new System.Collections.Generic.List<RestPose>();

    private readonly System.Collections.Generic.List<RestPose> _zoomPieces =
        new System.Collections.Generic.List<RestPose>();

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
        {
            _menuOriginalScale = menuObject.transform.localScale;
            CapturePieces(menuObject, _menuPieces);
        }

        if (zoomActiveObject != null)
        {
            _zoomOriginalScale = zoomActiveObject.transform.localScale;

            _zoomObjectOriginalPosition =
                zoomActiveObject.transform.localPosition;

            CapturePieces(zoomActiveObject, _zoomPieces);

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

    // Zoomed in on the class select (or on the way there).
    public bool IsAtTarget => _isAtTarget;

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

        // A pop-in cut short must not leave pieces small or tilted.
        RestorePieces(_menuPieces);
        RestorePieces(_zoomPieces);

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
            yield return new WaitForSecondsRealtime(transitionPause);

        if (zoomActiveObject != null)
        {
            yield return PopIn(
                zoomActiveObject,
                zoomCanvasGroup,
                _zoomOriginalScale,
                zoomUIStartScale,
                _zoomPieces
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
            yield return new WaitForSecondsRealtime(transitionPause);

        if (menuObject != null)
        {
            yield return PopIn(
                menuObject,
                menuCanvasGroup,
                _menuOriginalScale,
                scaleAmount,
                _menuPieces
            );

            // Whatever happened on the way, the menu ends fully back.
            menuObject.SetActive(true);
            menuObject.transform.localScale = _menuOriginalScale;
            ConfigureCanvasGroup(menuCanvasGroup, 1f, true, true);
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

        // Showing: starts at the scaled size and settles at its own size.
        // Hiding: goes from where it is to the scaled size. (Both used to
        // end on the scaled size, so the menu came back 5% smaller.)
        bool showing = targetAlpha > 0.01f;

        Vector3 startScale = showing && (group == null || group.alpha <= 0.01f)
            ? originalScale * scaleFactor
            : obj.transform.localScale;

        Vector3 endScale = showing ? originalScale : originalScale * scaleFactor;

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
            elapsed += Time.unscaledDeltaTime;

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

    // The direct children of a UI root. The Field notes page is left out:
    // it has its own open / close juice.
    private static void CapturePieces(GameObject root, System.Collections.Generic.List<RestPose> pieces)
    {
        pieces.Clear();

        foreach (Transform child in root.transform)
        {
            if (child is RectTransform rect && child.GetComponent<FieldNotesPanel>() == null)
            {
                pieces.Add(new RestPose
                {
                    rect = rect,
                    position = rect.anchoredPosition,
                    scale = rect.localScale,
                    rotation = rect.localRotation
                });
            }
        }
    }

    private static void RestorePieces(System.Collections.Generic.List<RestPose> pieces)
    {
        foreach (RestPose pose in pieces)
        {
            if (pose.rect == null)
                continue;

            pose.rect.anchoredPosition = pose.position;
            pose.rect.localScale = pose.scale;
            pose.rect.localRotation = pose.rotation;
        }
    }

    // Juicy entrance: the canvas fades in fast while its pieces drop in
    // one after another, each popping past full size with a little tilt
    // (left, right, left...) and springing back, and the whole canvas
    // settles from a slightly bigger size.
    private IEnumerator PopIn(
        GameObject root,
        CanvasGroup group,
        Vector3 originalScale,
        float startScaleFactor,
        System.Collections.Generic.List<RestPose> pieces)
    {
        if (root == null)
            yield break;

        root.SetActive(true);
        ConfigureCanvasGroup(group, 0f, false, false);

        Transform rootTransform = root.transform;
        Vector3 rootStart = originalScale * Mathf.Max(startScaleFactor, 1f / Mathf.Max(0.01f, startScaleFactor));

        // Only pieces that are switched on take part, and they keep
        // their order on screen in the cascade.
        var active = new System.Collections.Generic.List<RestPose>();

        foreach (RestPose pose in pieces)
        {
            if (pose.rect != null && pose.rect.gameObject.activeSelf)
            {
                active.Add(pose);
                pose.rect.localScale = Vector3.zero;
            }
        }

        float total = entranceDuration + entranceStagger * Mathf.Max(0, active.Count - 1);
        float elapsed = 0f;

        while (elapsed < total)
        {
            elapsed += Time.unscaledDeltaTime;

            if (group != null)
                group.alpha = Mathf.Clamp01(elapsed / entranceFade);

            float rootT = EaseOutCubic(Mathf.Clamp01(elapsed / total));
            rootTransform.localScale = Vector3.LerpUnclamped(rootStart, originalScale, rootT);

            for (int i = 0; i < active.Count; i++)
            {
                RestPose pose = active[i];
                float t = Mathf.Clamp01((elapsed - i * entranceStagger) / entranceDuration);

                float pop = EaseOutBack(t);
                float settle = 1f - EaseOutCubic(t);
                float side = i % 2 == 0 ? 1f : -1f;
                float height = pose.rect.rect.height * Mathf.Abs(pose.scale.y) * entranceDrop;

                pose.rect.localScale = pose.scale * Mathf.Max(0f, pop);
                pose.rect.anchoredPosition = pose.position + new Vector2(0f, height * settle);
                pose.rect.localRotation = pose.rotation * Quaternion.Euler(0f, 0f, entranceTilt * side * settle);
            }

            yield return null;
        }

        RestorePieces(active);
        rootTransform.localScale = originalScale;
        ConfigureCanvasGroup(group, 1f, true, true);
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float u = t - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    private static float EaseOutCubic(float t)
    {
        float u = 1f - t;
        return 1f - u * u * u;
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

    // Starts from rest (sine at 0, eased in over the first second), so the
    // canvas never jumps when the bob takes over from the pop-in.
    private IEnumerator FloatAnimationRoutine()
    {
        float start = Time.unscaledTime;

        while (zoomActiveObject != null &&
               zoomActiveObject.activeSelf)
        {
            float time = Time.unscaledTime - start;
            float weight = Mathf.SmoothStep(0f, 1f, time);

            float offset = Mathf.Sin(
                time * floatSpeed
            ) * floatHeight * weight;

            zoomActiveObject.transform.localPosition =
                _zoomObjectOriginalPosition +
                Vector3.up * offset;

            yield return null;
        }

        _floatCoroutine = null;
    }
}
