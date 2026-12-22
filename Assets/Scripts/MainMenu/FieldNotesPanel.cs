using System.Collections;
using UnityEngine;

// The Field notes page: opens and closes with juice instead of just
// popping on and off.
// - Open: it's slapped down like a note on a table. It drops in from a
//   bit above, starts tilted and too big, overshoots and settles, and
//   fades in.
// - Close: it lifts off, shrinking and fading, then turns off.
// - Punch(): a quick shake, e.g. when the class or loadout changes.
// Unscaled time.
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class FieldNotesPanel : MonoBehaviour
{
    [Header("Open")]
    [SerializeField, Min(0.01f)] private float openDuration = 0.35f;
    [SerializeField] private float openDrop = 60f;
    [SerializeField] private float openTilt = -8f;
    [SerializeField, Min(1f)] private float openStartScale = 1.15f;

    [Header("Close")]
    [SerializeField, Min(0.01f)] private float closeDuration = 0.18f;
    [SerializeField, Range(0.5f, 1f)] private float closeEndScale = 0.85f;

    [Header("Punch (class or loadout changed)")]
    [SerializeField, Min(0f)] private float punchScale = 0.05f;
    [SerializeField] private float punchTilt = 3f;
    [SerializeField, Min(0.01f)] private float punchDuration = 0.3f;

    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 restPosition;
    private Vector3 restScale;
    private Quaternion restRotation;
    private bool cached;
    private Coroutine routine;

    public bool IsOpen => gameObject.activeSelf && !closing;

    private bool opening;
    private bool closing;

    private void Cache()
    {
        if (cached)
            return;

        cached = true;
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        restPosition = rect.anchoredPosition;
        restScale = rect.localScale;
        restRotation = rect.localRotation;
    }

    public void Open()
    {
        Cache();

        if (gameObject.activeInHierarchy && !closing)
            return;

        gameObject.SetActive(true);
        Run(OpenRoutine());
    }

    public void Close()
    {
        Cache();

        if (!gameObject.activeInHierarchy)
        {
            CloseNow();
            return;
        }

        if (closing)
            return;

        Run(CloseRoutine());
    }

    // Off at once, no animation.
    public void CloseNow()
    {
        Cache();
        Stop();
        ApplyRest();
        gameObject.SetActive(false);
    }

    public void Punch()
    {
        Cache();

        if (!gameObject.activeInHierarchy || routine != null)
            return;

        Run(PunchRoutine());
    }

    private void OnDisable()
    {
        Stop();

        if (cached)
            ApplyRest();
    }

    private void Run(IEnumerator next)
    {
        Stop();
        routine = StartCoroutine(next);
    }

    private void Stop()
    {
        if (routine != null)
            StopCoroutine(routine);

        routine = null;
        opening = false;
        closing = false;
    }

    private void ApplyRest()
    {
        rect.anchoredPosition = restPosition;
        rect.localScale = restScale;
        rect.localRotation = restRotation;
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
    }

    private IEnumerator OpenRoutine()
    {
        opening = true;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / openDuration)
        {
            float back = EaseOutBack(t);
            float u = 1f - t;
            float ease = 1f - u * u * u;

            rect.anchoredPosition = restPosition + new Vector2(0f, openDrop * (1f - back));
            rect.localScale = restScale * Mathf.LerpUnclamped(openStartScale, 1f, back);
            rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, openTilt * (1f - back));
            group.alpha = Mathf.Clamp01(ease * 1.6f);

            yield return null;
        }

        ApplyRest();
        opening = false;
        routine = null;
    }

    private IEnumerator CloseRoutine()
    {
        closing = true;
        group.interactable = false;
        group.blocksRaycasts = false;

        float startAlpha = group.alpha;
        Vector3 startScale = rect.localScale;

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / closeDuration)
        {
            float ease = t * t;

            rect.localScale = Vector3.LerpUnclamped(startScale, restScale * closeEndScale, ease);
            group.alpha = Mathf.Lerp(startAlpha, 0f, ease);

            yield return null;
        }

        routine = null;
        closing = false;
        ApplyRest();
        gameObject.SetActive(false);
    }

    private IEnumerator PunchRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / punchDuration)
        {
            float wobble = Mathf.Sin(t * Mathf.PI * 3f) * (1f - t);

            rect.localScale = restScale * (1f + punchScale * Mathf.Abs(wobble));
            rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, punchTilt * wobble);

            yield return null;
        }

        rect.localScale = restScale;
        rect.localRotation = restRotation;
        routine = null;
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }
}