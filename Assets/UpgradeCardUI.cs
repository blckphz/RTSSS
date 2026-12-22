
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

    [Header("Flight Scale")]
    [SerializeField] private float peakFlightScale = 1.4f;

    [Header("Flight Tilt")]
    [SerializeField] private float flightTiltAngle = 15f;

    public Button CardButton => cardButton;
    public TMP_Text NameText => nameText;
    public Image IconImage => iconImage;
    public TMP_Text DescriptionText => descriptionText;
    public TMP_Text RarityText => rarityText;
    public Image BackgroundImage => backgroundImage;

    public float FlightTiltAngle => flightTiltAngle;

    private RectTransform rectTransform;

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

    public Quaternion GetTiltedRotation(
        Quaternion targetRotation,
        Vector2 throwDirection)
    {
        Vector2 direction = throwDirection.sqrMagnitude > 0.001f
            ? throwDirection.normalized
            : Vector2.up;

        float tilt = -direction.x * flightTiltAngle;

        return targetRotation *
               Quaternion.Euler(0f, 0f, tilt);
    }

    public IEnumerator PlayDealAnimation(
        Vector3 startPosition,
        Vector3 targetPosition,
        Quaternion targetRotation,
        Vector3 targetScale,
        Vector2 throwDirection,
        float duration,
        float arcHeight)
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();

        if (rectTransform == null)
            yield break;

        Quaternion tiltedRotation =
            GetTiltedRotation(targetRotation, throwDirection);

        Vector3 middlePoint =
            (startPosition + targetPosition) * 0.5f;

        Vector3 controlPoint =
            middlePoint + Vector3.up * arcHeight;

        duration = Mathf.Max(0.05f, duration);

        rectTransform.localPosition = startPosition;
        rectTransform.localRotation = tiltedRotation;
        rectTransform.localScale = targetScale;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            float inverseT = 1f - easedT;

            Vector3 position =
                inverseT * inverseT * startPosition +
                2f * inverseT * easedT * controlPoint +
                easedT * easedT * targetPosition;

            rectTransform.localPosition = position;

            float scaleProgress = Mathf.Sin(t * Mathf.PI);

            float currentScale = Mathf.Lerp(
                1f,
                peakFlightScale,
                scaleProgress
            );

            rectTransform.localScale =
                targetScale * currentScale;

            // Keep the card tilted throughout its flight.
            rectTransform.localRotation = tiltedRotation;

            yield return null;
        }

        // Land tilted and remain tilted until hovered.
        rectTransform.localPosition = targetPosition;
        rectTransform.localRotation = tiltedRotation;
        rectTransform.localScale = targetScale;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardPlacement();
    }
}
