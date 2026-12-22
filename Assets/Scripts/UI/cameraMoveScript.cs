using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

public class cameraMoveScript : MonoBehaviour
{
    [Header("Camera Target")]
    [Tooltip("The Transform that your Cinemachine Camera follows.")]
    [SerializeField] private Transform cameraTarget;

    [Header("Cinemachine 3")]
    [Tooltip("Your Cinemachine Camera.")]
    [SerializeField] private CinemachineCamera cinemachineCamera;

    [Header("Camera Zoom")]
    [SerializeField] private float zoomSpeed = 0.5f;
    [SerializeField] private float minZoom = 3f;
    [SerializeField] private float maxZoom = 15f;

    [Header("Free Camera Movement")]
    [SerializeField] private float moveSpeed = 15f;

    [Tooltip("Pan faster when zoomed out (speed scales with the zoom).")]
    [SerializeField] private bool scaleSpeedWithZoom = true;

    [Tooltip("Zoom the speed above is meant for.")]
    [SerializeField, Min(0.1f)] private float referenceZoom = 10f;

    [SerializeField, Range(0.01f, 0.5f)]
    private float edgeSize = 0.1f;

    [Header("Movement Bounds")]
    [SerializeField] private bool useBounds = false;
    [SerializeField] private Vector2 minBounds;
    [SerializeField] private Vector2 maxBounds;

    [Header("Map Zoom")]
    [Tooltip("Seconds to zoom back out to the map view after a level.")]
    [SerializeField, Min(0f)] private float mapZoomReturnDuration = 0.8f;

    private bool freeMode = true;

    // Zoom when the scene first showed the map.
    private float mapZoom;
    private bool hasMapZoom;
    private Coroutine mapZoomRoutine;

    private void Start()
    {
        SaveMapZoom();
    }

    // Remembers the current zoom as the map view. Called once when the
    // scene starts, while the whole map is in view.
    public void SaveMapZoom()
    {
        if (cinemachineCamera == null)
            return;

        mapZoom = cinemachineCamera.Lens.OrthographicSize;
        hasMapZoom = true;
    }

    // Smoothly zooms back to the zoom saved for the map view.
    public void ReturnToMapZoom()
    {
        if (!hasMapZoom || cinemachineCamera == null)
            return;

        if (mapZoomRoutine != null)
            StopCoroutine(mapZoomRoutine);

        if (mapZoomReturnDuration <= 0f || !isActiveAndEnabled)
        {
            cinemachineCamera.Lens.OrthographicSize = mapZoom;
            mapZoomRoutine = null;
            return;
        }

        mapZoomRoutine = StartCoroutine(ZoomToMapRoutine());
    }

    private IEnumerator ZoomToMapRoutine()
    {
        float startZoom = cinemachineCamera.Lens.OrthographicSize;
        float elapsed = 0f;

        while (elapsed < mapZoomReturnDuration)
        {
            if (cinemachineCamera == null)
                yield break;

            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / mapZoomReturnDuration);
            t = t * t * (3f - 2f * t);

            cinemachineCamera.Lens.OrthographicSize =
                Mathf.Lerp(startZoom, mapZoom, t);

            yield return null;
        }

        if (cinemachineCamera != null)
            cinemachineCamera.Lens.OrthographicSize = mapZoom;

        mapZoomRoutine = null;
    }

    private void Update()
    {
        if (cameraTarget == null)
            return;

        // Zoom works in both camera modes (it doesn't move the camera).
        HandleZoom();

        if (!freeMode)
            return;

        HandleEdgeScrolling();
    }

    public void SetCameraTarget(Transform newTarget)
    {
        if (newTarget == null)
        {
            return;
        }

        string previousTarget = cameraTarget != null
            ? cameraTarget.name
            : "NULL";

        Vector3 previousPosition = cameraTarget != null
            ? cameraTarget.position
            : Vector3.zero;

        cameraTarget = newTarget;
    }

    public Transform GetCameraTarget()
    {
        return cameraTarget;
    }

    private void HandleEdgeScrolling()
    {
        if (Mouse.current == null)
            return;

        // Alt-tabbed away or the mouse left the window: before, the
        // camera kept drifting toward wherever the mouse left.
        if (!Application.isFocused)
            return;

        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        float screenWidth = Screen.width;
        float screenHeight = Screen.height;

        if (mousePosition.x < 0f || mousePosition.y < 0f ||
            mousePosition.x > screenWidth || mousePosition.y > screenHeight)
        {
            return;
        }

        Vector3 movement = Vector3.zero;

        if (mousePosition.x <= screenWidth * edgeSize)
            movement.x -= 1f;

        if (mousePosition.x >= screenWidth * (1f - edgeSize))
            movement.x += 1f;

        if (mousePosition.y <= screenHeight * edgeSize)
            movement.y -= 1f;

        if (mousePosition.y >= screenHeight * (1f - edgeSize))
            movement.y += 1f;

        if (movement == Vector3.zero)
            return;

        Vector3 oldPosition = cameraTarget.position;

        movement.Normalize();

        float speed = moveSpeed;

        if (scaleSpeedWithZoom && cinemachineCamera != null)
            speed *= cinemachineCamera.Lens.OrthographicSize / referenceZoom;

        Vector3 newPosition =
            cameraTarget.position +
            movement * speed * Time.deltaTime;

        if (useBounds)
        {
            newPosition.x = Mathf.Clamp(
                newPosition.x,
                minBounds.x,
                maxBounds.x
            );

            newPosition.y = Mathf.Clamp(
                newPosition.y,
                minBounds.y,
                maxBounds.y
            );
        }

        newPosition.z = cameraTarget.position.z;
        cameraTarget.position = newPosition;
    }

    private void HandleZoom()
    {
        if (Mouse.current == null || cinemachineCamera == null)
            return;

        Vector2 scroll = Mouse.current.scroll.ReadValue();

        if (Mathf.Abs(scroll.y) < 0.01f)
            return;

        // Scrolling a list or panel shouldn't zoom the map.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        // The player scrolling takes over from the map zoom-out.
        if (mapZoomRoutine != null)
        {
            StopCoroutine(mapZoomRoutine);
            mapZoomRoutine = null;
        }

        float oldSize =
            cinemachineCamera.Lens.OrthographicSize;

        float newSize =
            oldSize - scroll.y * zoomSpeed * 0.01f;

        newSize = Mathf.Clamp(newSize, minZoom, maxZoom);

        cinemachineCamera.Lens.OrthographicSize = newSize;
    }

    public void EnableFreeMode()
    {
        bool wasFreeMode = freeMode;
        freeMode = true;
    }

    public void DisableFreeMode()
    {
        bool wasFreeMode = freeMode;
        freeMode = false;
    }

    public bool IsFreeMode()
    {
        return freeMode;
    }

    public void ResetZoom()
    {
        if (cinemachineCamera == null)
            return;

        float oldSize =
            cinemachineCamera.Lens.OrthographicSize;

        cinemachineCamera.Lens.OrthographicSize =
            Mathf.Clamp(maxZoom, minZoom, maxZoom);
    }
}
