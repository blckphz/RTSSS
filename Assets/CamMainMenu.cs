
using UnityEngine;
using Unity.Cinemachine;
using UnityEngine.InputSystem;
using System.Collections;

public class CamMainMenu : MonoBehaviour
{
    [Header("Camera")]
    public CinemachineCamera mainCamera;
    public Transform target;

    [Header("Movement Settings")]
    public float moveDuration = 1.2f;

    [Header("Zoom Settings")]
    public float baseZoom = 5f;
    public float zoomAmount = 1.5f;
    public float zoomDuration = 1.5f;

    public AnimationCurve zoomCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0.5f),
        new Keyframe(0.5f, 0.35f, 1.2f, 1.2f),
        new Keyframe(1f, 1f, 0f, 0f)
    );

    [Header("Main Menu")]
    public GameObject menuObject;
    public CanvasGroup menuCanvasGroup;

    [Header("Zoom Active Object")]
    public GameObject zoomActiveObject;
    public CanvasGroup zoomCanvasGroup;

    [Header("UI Transitions")]
    public float fadeDuration = 0.4f;
    public float transitionPause = 0.2f;

    [Range(0.5f, 1f)]
    public float scaleAmount = 0.95f;

    [Range(1f, 1.3f)]
    public float zoomUIStartScale = 1.05f;

    [Header("Floating Animation")]
    public bool enableFloating = true;
    public float floatHeight = 8f;
    public float floatSpeed = 1.5f;

    private Vector3 originalPosition;
    private Vector3 destination;

    private Vector3 menuOriginalScale;
    private Vector3 zoomOriginalScale;
    private Vector3 zoomObjectOriginalPosition;

    private float originalZoom;
    private float targetZoom;

    private bool isAtTarget;
    private bool transitioning;

    private Coroutine transitionCoroutine;
    private Coroutine uiCoroutine;
    private Coroutine floatCoroutine;

    void Start()
    {
        if (mainCamera == null) return;

        originalPosition = mainCamera.transform.position;
        destination = originalPosition;

        var lens = mainCamera.Lens;

        if (lens.Orthographic)
            lens.OrthographicSize = baseZoom;
        else
            lens.FieldOfView = baseZoom;

        mainCamera.Lens = lens;

        originalZoom = baseZoom;
        targetZoom = originalZoom;

        if (menuObject != null)
            menuOriginalScale = menuObject.transform.localScale;

        if (zoomActiveObject != null)
        {
            zoomOriginalScale = zoomActiveObject.transform.localScale;
            zoomObjectOriginalPosition =
                zoomActiveObject.transform.localPosition;

            zoomActiveObject.SetActive(false);
        }

        if (menuCanvasGroup != null)
        {
            menuCanvasGroup.alpha = 1f;
            menuCanvasGroup.interactable = true;
            menuCanvasGroup.blocksRaycasts = true;
        }

        if (zoomCanvasGroup != null)
        {
            zoomCanvasGroup.alpha = 0f;
            zoomCanvasGroup.interactable = false;
            zoomCanvasGroup.blocksRaycasts = false;
        }
    }

    void Update()
    {
        if (Mouse.current != null &&
            Mouse.current.rightButton.wasPressedThisFrame &&
            isAtTarget && !transitioning)
        {
            GoBack();
        }
    }

    // ==========================================
    // GO TO TARGET
    // ==========================================

    public void GoToTarget()
    {
        if (mainCamera == null || target == null || transitioning)
            return;

        isAtTarget = true;

        destination = new Vector3(
            target.position.x,
            target.position.y,
            originalPosition.z
        );

        targetZoom = originalZoom - zoomAmount;

        StartCameraTransition();

        if (uiCoroutine != null)
            StopCoroutine(uiCoroutine);

        uiCoroutine = StartCoroutine(ShowZoomUISequence());
    }

    IEnumerator ShowZoomUISequence()
    {
        // Fade out main menu completely
        yield return StartCoroutine(
            AnimateUI(
                menuObject,
                menuCanvasGroup,
                menuOriginalScale,
                scaleAmount,
                0f
            )
        );

        // Small pause between UI transitions
        yield return new WaitForSeconds(transitionPause);

        // Show zoom object only after menu disappears
        if (zoomActiveObject != null)
        {
            zoomActiveObject.SetActive(true);

            yield return StartCoroutine(
                AnimateUI(
                    zoomActiveObject,
                    zoomCanvasGroup,
                    zoomOriginalScale,
                    zoomUIStartScale,
                    1f
                )
            );

            if (enableFloating)
                StartFloating();
        }

        uiCoroutine = null;
    }

    // ==========================================
    // GO BACK
    // ==========================================

    public void GoBack()
    {
        if (mainCamera == null || transitioning)
            return;

        isAtTarget = false;

        destination = originalPosition;
        targetZoom = originalZoom;

        StartCameraTransition();

        if (uiCoroutine != null)
            StopCoroutine(uiCoroutine);

        uiCoroutine = StartCoroutine(HideZoomUISequence());
    }

    IEnumerator HideZoomUISequence()
    {
        // Stop floating before fading out
        StopFloating();

        // Fade out zoom object completely
        yield return StartCoroutine(
            AnimateUI(
                zoomActiveObject,
                zoomCanvasGroup,
                zoomOriginalScale,
                zoomUIStartScale,
                0f
            )
        );

        // Small pause between UI transitions
        yield return new WaitForSeconds(transitionPause);

        // Show main menu after zoom UI disappears
        if (menuObject != null)
            menuObject.SetActive(true);

        yield return StartCoroutine(
            AnimateUI(
                menuObject,
                menuCanvasGroup,
                menuOriginalScale,
                scaleAmount,
                1f
            )
        );

        uiCoroutine = null;
    }

    // ==========================================
    // CAMERA TRANSITION
    // ==========================================

    void StartCameraTransition()
    {
        if (transitionCoroutine != null)
            StopCoroutine(transitionCoroutine);

        transitionCoroutine = StartCoroutine(CameraTransition());
    }

    IEnumerator CameraTransition()
    {
        transitioning = true;

        Vector3 startPosition = mainCamera.transform.position;

        var startLens = mainCamera.Lens;

        float startZoom = startLens.Orthographic
            ? startLens.OrthographicSize
            : startLens.FieldOfView;

        float elapsed = 0f;

        float duration = Mathf.Max(
            0.01f,
            moveDuration,
            zoomDuration
        );

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float moveT = Mathf.Clamp01(
                elapsed / Mathf.Max(0.01f, moveDuration)
            );

            moveT = Mathf.SmoothStep(0f, 1f, moveT);

            mainCamera.transform.position = Vector3.Lerp(
                startPosition,
                destination,
                moveT
            );

            float zoomT = Mathf.Clamp01(
                elapsed / Mathf.Max(0.01f, zoomDuration)
            );

            float curveValue = zoomCurve.Evaluate(zoomT);

            var lens = mainCamera.Lens;

            if (lens.Orthographic)
            {
                lens.OrthographicSize = Mathf.Lerp(
                    startZoom,
                    targetZoom,
                    curveValue
                );
            }
            else
            {
                lens.FieldOfView = Mathf.Lerp(
                    startZoom,
                    targetZoom,
                    curveValue
                );
            }

            mainCamera.Lens = lens;

            yield return null;
        }

        mainCamera.transform.position = destination;

        var finalLens = mainCamera.Lens;

        if (finalLens.Orthographic)
            finalLens.OrthographicSize = targetZoom;
        else
            finalLens.FieldOfView = targetZoom;

        mainCamera.Lens = finalLens;

        transitioning = false;
        transitionCoroutine = null;
    }

    // ==========================================
    // UI FADE AND SCALE
    // ==========================================

    IEnumerator AnimateUI(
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

        float startAlpha = group != null ? group.alpha : 1f;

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

        if (group != null)
        {
            group.alpha = targetAlpha;
            group.interactable = targetAlpha > 0.99f;
            group.blocksRaycasts = targetAlpha > 0.01f;
        }

        if (targetAlpha <= 0.01f)
            obj.SetActive(false);
    }

    // ==========================================
    // FLOATING ANIMATION
    // ==========================================

    void StartFloating()
    {
        if (floatCoroutine != null)
            StopCoroutine(floatCoroutine);

        floatCoroutine = StartCoroutine(FloatAnimation());
    }

    void StopFloating()
    {
        if (floatCoroutine != null)
        {
            StopCoroutine(floatCoroutine);
            floatCoroutine = null;
        }

        if (zoomActiveObject != null)
        {
            zoomActiveObject.transform.localPosition =
                zoomObjectOriginalPosition;
        }
    }

    IEnumerator FloatAnimation()
    {
        while (zoomActiveObject != null &&
               zoomActiveObject.activeSelf)
        {
            float offset = Mathf.Sin(
                Time.time * floatSpeed
            ) * floatHeight;

            zoomActiveObject.transform.localPosition =
                zoomObjectOriginalPosition +
                Vector3.up * offset;

            yield return null;
        }

        floatCoroutine = null;
    }
}
