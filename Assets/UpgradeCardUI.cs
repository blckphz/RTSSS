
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
            : Vector2.right;

        float tilt = -direction.x * flightTiltAngle;

        return targetRotation *
               Quaternion.Euler(0f, 0f, tilt);
    }

    // The card art sits left of the root's pivot, so tilting the root swings
    // the art up or down. Returns the Y shift that keeps the art level.
    public float GetTiltHeightCorrection(
        Quaternion uprightRotation,
        Quaternion currentRotation,
        Vector3 currentScale)
    {
        Vector3 artCenter = Vector3.Scale(
            backgroundImage.rectTransform.localPosition,
            currentScale
        );

        return (uprightRotation * artCenter).y -
               (currentRotation * artCenter).y;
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

        duration = Mathf.Max(0.05f, duration);

        rectTransform.localPosition = startPosition;
        rectTransform.localRotation = tiltedRotation;
        rectTransform.localScale = targetScale;

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            // Smooth movement.
            float easedT = 1f - Mathf.Pow(1f - t, 3f);

            // Flight scale animation.
            float scaleProgress = Mathf.Sin(t * Mathf.PI);

            float currentScale = Mathf.Lerp(
                1f,
                peakFlightScale,
                scaleProgress
            );

            rectTransform.localScale =
                targetScale * currentScale;

            // Keep card tilted during flight.
            rectTransform.localRotation = tiltedRotation;

            // Straight-line movement, with the art kept level while tilted.
            Vector3 position = Vector3.Lerp(
                startPosition,
                targetPosition,
                easedT
            );

            position.y += GetTiltHeightCorrection(
                targetRotation,
                tiltedRotation,
                rectTransform.localScale
            );

            rectTransform.localPosition = position;

            yield return null;
        }

        // Exact final position.
        rectTransform.localPosition = targetPosition;
        rectTransform.localRotation = targetRotation;
        rectTransform.localScale = targetScale;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardPlacement();
    }
}
