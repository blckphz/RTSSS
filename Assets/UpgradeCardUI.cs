
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeCardUI : MonoBehaviour
{
    [Header("Card Components")]
    [SerializeField] private Button cardButton;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private Image backgroundImage;

    public Button CardButton => cardButton;
    public TMP_Text NameText => nameText;
    public Image IconImage => iconImage;
    public TMP_Text DescriptionText => descriptionText;
    public TMP_Text RarityText => rarityText;
    public Image BackgroundImage => backgroundImage;

    private RectTransform rectTransform;
    private Coroutine dealCoroutine;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
    }

    private void Reset()
    {
        cardButton = GetComponent<Button>();
    }

    public bool Validate()
    {
        return cardButton != null &&
               nameText != null &&
               iconImage != null &&
               descriptionText != null &&
               rarityText != null &&
               backgroundImage != null;
    }

    public IEnumerator PlayDealAnimation(
        Vector3 targetPosition,
        Quaternion targetRotation,
        Vector3 targetScale,
        Vector2 throwDirection,
        float duration,
        float offscreenPadding,
        float throwOvershoot,
        float landingBounce,
        float throwRotation,
        float spinSign)
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        RectTransform parentRect = rectTransform.parent as RectTransform;

        if (parentRect == null)
            yield break;

        Canvas canvas = GetComponentInParent<Canvas>();

        Camera uiCamera = null;

        if (canvas != null &&
            canvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = canvas.worldCamera;
        }

        // Find the card's target position on screen.
        Vector3 targetWorldPosition =
            parentRect.TransformPoint(targetPosition);

        Vector2 targetScreenPosition =
            RectTransformUtility.WorldToScreenPoint(
                uiCamera,
                targetWorldPosition
            );

        // Temporarily use the normal card scale to calculate its size.
        Vector3 previousScale = rectTransform.localScale;
        rectTransform.localScale = targetScale;

        Vector3[] corners = new Vector3[4];
        rectTransform.GetWorldCorners(corners);

        Vector2 bottomLeft =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[0]);

        Vector2 topLeft =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[1]);

        Vector2 bottomRight =
            RectTransformUtility.WorldToScreenPoint(uiCamera, corners[3]);

        float halfWidth =
            Vector2.Distance(bottomLeft, bottomRight) * 0.5f;

        float halfHeight =
            Vector2.Distance(bottomLeft, topLeft) * 0.5f;

        rectTransform.localScale = previousScale;

        Vector2 direction = throwDirection.sqrMagnitude > 0.001f
            ? throwDirection.normalized
            : Vector2.down;

        // All cards start from the same general off-screen direction.
        // Their spawn positions are calculated relative to the same
        // horizontal centre.
        Vector2 handTarget = new Vector2(
            Screen.width * 0.5f,
            targetScreenPosition.y
        );

        float distanceX = direction.x > 0f
            ? (handTarget.x + halfWidth + offscreenPadding) / direction.x
            : direction.x < 0f
                ? (Screen.width + halfWidth + offscreenPadding -
                   handTarget.x) / -direction.x
                : float.PositiveInfinity;

        float distanceY = direction.y > 0f
            ? (handTarget.y + halfHeight + offscreenPadding) / direction.y
            : direction.y < 0f
                ? (Screen.height + halfHeight + offscreenPadding -
                   handTarget.y) / -direction.y
                : float.PositiveInfinity;

        float distance = Mathf.Min(distanceX, distanceY);

        Vector2 startScreenPosition =
            handTarget - direction * distance;

        bool converted =
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect,
                startScreenPosition,
                uiCamera,
                out Vector2 startLocalPosition
            );

        if (!converted)
            yield break;

        Vector3 startPosition = new Vector3(
            startLocalPosition.x,
            startLocalPosition.y,
            targetPosition.z
        );

        // A simple throw: the card flies in from off screen, quick at
        // first and slowing down as it arrives, turning a little on the
        // way, and lands with a small thud (tiny squash, then settles).

        duration = Mathf.Max(0.05f, duration);

        const float settleTime = 0.12f;
        float flightTime = Mathf.Max(0.05f, duration - settleTime);

        float startAngle = -(spinSign == 0f ? 0.3f : spinSign) * throwRotation;
        float startScale = Mathf.Max(1f, throwOvershoot);

        rectTransform.localPosition = startPosition;
        rectTransform.localRotation = targetRotation * Quaternion.Euler(0f, 0f, startAngle);
        rectTransform.localScale = targetScale * startScale;

        // Flight
        float elapsed = 0f;

        while (elapsed < flightTime)
        {
            elapsed += Time.unscaledDeltaTime;

            float u = Mathf.Clamp01(elapsed / flightTime);
            float ease = 1f - Mathf.Pow(1f - u, 3f);

            rectTransform.localPosition = Vector3.LerpUnclamped(startPosition, targetPosition, ease);
            rectTransform.localRotation = targetRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(startAngle, 0f, ease));
            rectTransform.localScale = targetScale * Mathf.Lerp(startScale, 1f, ease);

            yield return null;
        }

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardPlacement();

        // Landing: a quick squash that springs back.
        float squash = Mathf.Clamp(landingBounce * 0.5f, 0.02f, 0.08f);
        elapsed = 0f;

        while (elapsed < settleTime)
        {
            elapsed += Time.unscaledDeltaTime;

            float v = Mathf.Clamp01(elapsed / settleTime);
            float flat = Mathf.Sin(v * Mathf.PI) * squash;

            rectTransform.localPosition = targetPosition;
            rectTransform.localRotation = targetRotation;
            rectTransform.localScale = new Vector3(
                targetScale.x * (1f + flat),
                targetScale.y * (1f - flat),
                targetScale.z);

            yield return null;
        }
        // Guarantee an exact landing.
        rectTransform.localPosition = targetPosition;
        rectTransform.localRotation = targetRotation;
        rectTransform.localScale = targetScale;
    }
}
