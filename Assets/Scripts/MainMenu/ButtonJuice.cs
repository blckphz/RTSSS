using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Juice for one important button (the Battle button):
// - Enter: it pops bigger with a little tilt kick.
// - Stay: while hovered it keeps a pulse and its letters ride a wave.
// - Click: squash on press, a big punch and a white flash on release.
// Springs on scale and tilt, so everything overshoots and settles.
// Unscaled time, so it also plays while a transition pauses the game.
[DisallowMultipleComponent]
public class ButtonJuice : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    [Header("Enter")]
    [SerializeField, Min(1f)] private float hoverScale = 1.1f;
    [Tooltip("Tilt kick when the mouse comes in (degrees).")]
    [SerializeField] private float enterTiltKick = 7f;

    [Header("Stay")]
    [SerializeField, Min(0f)] private float hoverPulse = 0.03f;
    [SerializeField, Min(0f)] private float hoverPulseSpeed = 2.2f;
    [SerializeField, Min(0f)] private float letterWaveHeight = 4f;
    [SerializeField, Min(0f)] private float letterWaveSpeed = 7f;

    [Header("Click")]
    [SerializeField, Range(0.5f, 1f)] private float pressScale = 0.88f;
    [SerializeField, Min(0f)] private float releasePunch = 0.25f;
    [SerializeField] private float releaseTiltKick = -10f;
    [SerializeField] private Color flashColor = Color.white;
    [SerializeField, Min(0f)] private float flashDuration = 0.18f;

    [Header("Spring")]
    [SerializeField, Min(1f)] private float stiffness = 400f;
    [SerializeField, Range(0f, 1f)] private float damping = 0.5f;

    [Header("Optional")]
    [Tooltip("Graphic that flashes on click. Empty = this button's own Image.")]
    [SerializeField] private Graphic flashGraphic;
    [Tooltip("Text whose letters wave. Empty = the first text under the button.")]
    [SerializeField] private TMP_Text label;

    [Header("Background (plate behind the button)")]
    [Tooltip("Empty = a sibling object named \"background\".")]
    [SerializeField] private RectTransform background;
    [Tooltip("How much more the plate grows than the button, so the text stays on it (1 = same).")]
    [SerializeField, Min(0f)] private float backgroundGrow = 1.35f;
    [Tooltip("The plate's spring is this much softer, so it trails the button a little.")]
    [SerializeField, Range(0.1f, 1f)] private float backgroundSoftness = 0.55f;
    [Tooltip("Plate tilt compared to the button's (negative = leans the other way).")]
    [SerializeField] private float backgroundTilt = -0.5f;
    [Tooltip("Plate opacity while hovered (its own opacity when not).")]
    [SerializeField, Range(0f, 1f)] private float backgroundHoverAlpha = 0.75f;
    [Tooltip("Plate colour flash on click.")]
    [SerializeField] private Color backgroundFlashColor = new Color(1f, 0.85f, 0.45f, 1f);

    private Vector3 restScale;
    private Quaternion restRotation;

    private float scale = 1f, scaleVelocity;
    private float tilt, tiltVelocity;

    private Graphic backgroundGraphic;
    private Vector3 backgroundRestScale;
    private Quaternion backgroundRestRotation;
    private Color backgroundColor;
    private float backgroundScale = 1f, backgroundScaleVelocity;
    private float backgroundTiltAngle, backgroundTiltVelocity;
    private float backgroundAlpha;

    private bool hovered, pressed;
    private float hoverStart;
    private float flashTime = -10f;
    private Color graphicColor;
    private bool waving;

    private void Awake()
    {
        restScale = transform.localScale;
        restRotation = transform.localRotation;

        if (flashGraphic == null)
            flashGraphic = GetComponent<Graphic>();

        if (flashGraphic != null)
            graphicColor = flashGraphic.color;

        if (label == null)
            label = GetComponentInChildren<TMP_Text>(true);

        if (background == null && transform.parent != null)
        {
            foreach (Transform sibling in transform.parent)
            {
                if (sibling != transform &&
                    sibling.name.Equals("background", System.StringComparison.OrdinalIgnoreCase))
                {
                    background = sibling as RectTransform;
                    break;
                }
            }
        }

        if (background != null)
        {
            backgroundRestScale = background.localScale;
            backgroundRestRotation = background.localRotation;
            backgroundGraphic = background.GetComponent<Graphic>();

            if (backgroundGraphic != null)
            {
                backgroundColor = backgroundGraphic.color;
                backgroundAlpha = backgroundColor.a;
            }
        }
    }

    private void OnDisable()
    {
        hovered = pressed = false;
        scale = 1f; scaleVelocity = 0f;
        tilt = 0f; tiltVelocity = 0f;

        transform.localScale = restScale;
        transform.localRotation = restRotation;

        if (flashGraphic != null)
            flashGraphic.color = graphicColor;

        if (label != null && waving)
            label.ForceMeshUpdate();

        waving = false;

        backgroundScale = 1f; backgroundScaleVelocity = 0f;
        backgroundTiltAngle = 0f; backgroundTiltVelocity = 0f;

        if (background != null)
        {
            background.localScale = backgroundRestScale;
            background.localRotation = backgroundRestRotation;
        }

        if (backgroundGraphic != null)
        {
            backgroundAlpha = backgroundColor.a;
            backgroundGraphic.color = backgroundColor;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!Interactable())
            return;

        hovered = true;
        hoverStart = Time.unscaledTime;
        tiltVelocity += enterTiltKick * 25f;
        scaleVelocity += (hoverScale - 1f) * 12f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!Interactable() || eventData.button != PointerEventData.InputButton.Left)
            return;

        pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!pressed)
            return;

        pressed = false;

        if (!hovered)
            return;

        scaleVelocity += releasePunch * 40f;
        tiltVelocity += releaseTiltKick * 25f;
        flashTime = Time.unscaledTime;
    }

    private bool Interactable()
    {
        Selectable selectable = GetComponent<Selectable>();
        return selectable == null || selectable.IsInteractable();
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float now = Time.unscaledTime;

        float target = 1f;

        if (pressed)
            target = pressScale;
        else if (hovered)
            target = hoverScale + Mathf.Sin((now - hoverStart) * hoverPulseSpeed * Mathf.PI * 2f) * hoverPulse;

        // Damped springs (critical damping = 2 * sqrt(k)).
        float d = damping * 2f * Mathf.Sqrt(stiffness);

        scaleVelocity += ((target - scale) * stiffness - scaleVelocity * d) * dt;
        scale += scaleVelocity * dt;

        tiltVelocity += ((0f - tilt) * stiffness - tiltVelocity * d) * dt;
        tilt += tiltVelocity * dt;

        transform.localScale = restScale * scale;
        transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, tilt);

        UpdateBackground(dt, now);
        UpdateFlash(now);
    }

    // The plate follows the button on a softer spring: it grows a bit
    // more than the button (so the text never pokes out), trails it, leans
    // the other way, brightens on hover and flashes on click.
    private void UpdateBackground(float dt, float now)
    {
        if (background == null)
            return;

        float k = stiffness * backgroundSoftness;
        float d = damping * 2f * Mathf.Sqrt(k);

        float target = 1f + (scale - 1f) * backgroundGrow;
        backgroundScaleVelocity += ((target - backgroundScale) * k - backgroundScaleVelocity * d) * dt;
        backgroundScale += backgroundScaleVelocity * dt;

        float tiltTarget = tilt * backgroundTilt;
        backgroundTiltVelocity += ((tiltTarget - backgroundTiltAngle) * k - backgroundTiltVelocity * d) * dt;
        backgroundTiltAngle += backgroundTiltVelocity * dt;

        background.localScale = backgroundRestScale * Mathf.Max(0f, backgroundScale);
        background.localRotation = backgroundRestRotation * Quaternion.Euler(0f, 0f, backgroundTiltAngle);

        if (backgroundGraphic == null)
            return;

        float alphaTarget = hovered ? Mathf.Max(backgroundColor.a, backgroundHoverAlpha) : backgroundColor.a;
        backgroundAlpha = Mathf.MoveTowards(backgroundAlpha, alphaTarget, dt * 4f);

        Color color = backgroundColor;
        color.a = backgroundAlpha;

        float flash = flashDuration > 0f ? (now - flashTime) / (flashDuration * 1.5f) : 2f;

        if (flash >= 0f && flash < 1f)
        {
            Color flashed = backgroundFlashColor;
            flashed.a = Mathf.Max(backgroundAlpha, backgroundFlashColor.a);
            color = Color.Lerp(flashed, color, flash);
        }

        backgroundGraphic.color = color;
    }

    private void UpdateFlash(float now)
    {
        if (flashGraphic == null || flashDuration <= 0f)
            return;

        float t = (now - flashTime) / flashDuration;

        if (t < 0f || t > 1.2f)
            return;

        flashGraphic.color = Color.Lerp(flashColor, graphicColor, Mathf.Clamp01(t));
    }

    private void LateUpdate()
    {
        if (label == null || !label.isActiveAndEnabled)
            return;

        bool wave = hovered && letterWaveHeight > 0f;

        if (!wave)
        {
            if (waving)
            {
                waving = false;
                label.ForceMeshUpdate();
            }

            return;
        }

        waving = true;
        label.ForceMeshUpdate();

        TMP_TextInfo info = label.textInfo;
        float time = Time.unscaledTime - hoverStart;

        // The wave grows in over the first moment of the hover.
        float grow = Mathf.Clamp01(time * 4f);

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];

            if (!c.isVisible)
                continue;

            Vector3[] vertices = info.meshInfo[c.materialReferenceIndex].vertices;
            float y = Mathf.Sin(time * letterWaveSpeed - i * 0.6f) * letterWaveHeight * grow;

            for (int j = 0; j < 4; j++)
                vertices[c.vertexIndex + j].y += y;
        }

        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
}