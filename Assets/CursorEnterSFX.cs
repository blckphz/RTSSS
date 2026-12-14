
using UnityEngine;
using UnityEngine.EventSystems;
using System.Collections;

public class CursorEnterSFX : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("Hover Animation")]
    [SerializeField] private Transform target;
    [SerializeField] private float hoverScale = 1.08f;
    [SerializeField] private float animationDuration = 0.12f;
    [SerializeField] private float rotationAmount = 2f;

    private Vector3 originalScale;
    private Quaternion originalRotation;

    private Coroutine animationCoroutine;

    private void Awake()
    {
        if (target == null)
            target = transform;

        originalScale = target.localScale;
        originalRotation = target.localRotation;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCursorEnter();

        PlayHoverAnimation(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        PlayHoverAnimation(false);
    }

    private void PlayHoverAnimation(bool hovering)
    {
        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);

        animationCoroutine = StartCoroutine(
            AnimateHover(hovering)
        );
    }

    private IEnumerator AnimateHover(bool hovering)
    {
        Vector3 startScale = target.localScale;
        Quaternion startRotation = target.localRotation;

        Vector3 endScale = hovering
            ? originalScale * hoverScale
            : originalScale;

        Quaternion endRotation = hovering
            ? originalRotation * Quaternion.Euler(0, 0, rotationAmount)
            : originalRotation;

        float elapsed = 0f;

        while (elapsed < animationDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(
                elapsed / animationDuration
            );

            // Smooth, slightly bouncy easing
            float smoothT = 1f - Mathf.Pow(1f - t, 3f);

            target.localScale = Vector3.Lerp(
                startScale,
                endScale,
                smoothT
            );

            target.localRotation = Quaternion.Slerp(
                startRotation,
                endRotation,
                smoothT
            );

            yield return null;
        }

        target.localScale = endScale;
        target.localRotation = endRotation;

        animationCoroutine = null;
    }
}
