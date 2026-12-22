using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Juice for a group of menu buttons. Put it on the parent of the
// buttons (main menu: "Buttons"); every Button under it gets:
//  - Entrance: the buttons pop in one after another, swinging in from
//    the left, every time the menu is shown.
//  - Idle: a slow, gentle breathing, out of step with each other.
//  - Hover / select (mouse, keyboard or pad): springs bigger with a
//    little tilt wobble, the label slides right and its letters do a
//    quick wave.
//  - Press: squashes down; release: punches back out.
//
// Only scale, rotation and the label's position are animated, so the
// layout group keeps placing the buttons. Uses unscaled time, so it
// also works while the game is paused.
[DisallowMultipleComponent]
public class MenuButtonJuice : MonoBehaviour
{
    [Header("Entrance")]
    [SerializeField] private bool playEntrance = true;
    [SerializeField, Min(0f)] private float entranceDelay = 0.15f;
    [SerializeField, Min(0f)] private float entranceStagger = 0.08f;
    [SerializeField, Min(0.01f)] private float entranceDuration = 0.45f;
    [Tooltip("Slides the label in from the side (kept inside the button).")]
    [SerializeField] private float entranceSlide = 0f;
    [SerializeField] private float entranceRotation = -12f;

    [Header("Idle")]
    [SerializeField, Min(0f)] private float idleBreath = 0.015f;
    [SerializeField, Min(0f)] private float idleSpeed = 1.6f;

    [Header("Hover")]
    [SerializeField, Min(1f)] private float hoverScale = 1.12f;
    [Tooltip("Label slide on hover (kept inside the button).")]
    [SerializeField] private float hoverSlide = 8f;
    [SerializeField] private float hoverWobble = 4f;

    [Header("Letter Wave (on hover)")]
    [SerializeField] private bool letterWave = true;
    [SerializeField, Min(0f)] private float waveHeight = 4f;
    [SerializeField, Min(0.01f)] private float waveDuration = 0.35f;

    [Header("Press")]
    [SerializeField, Range(0.5f, 1f)] private float pressScale = 0.9f;
    [SerializeField, Min(0f)] private float releasePunch = 0.12f;

    [Header("Spring")]
    [SerializeField, Min(1f)] private float stiffness = 380f;
    [SerializeField, Range(0f, 1f)] private float damping = 0.55f;

    private readonly List<MenuButtonJuiceTarget> targets = new List<MenuButtonJuiceTarget>();
    private float shownTime;
    private LayoutGroup layout;

    private void Awake()
    {
        layout = GetComponent<LayoutGroup>();

        Button[] buttons = GetComponentsInChildren<Button>(true);

        for (int i = 0; i < buttons.Length; i++)
        {
            MenuButtonJuiceTarget target = buttons[i].GetComponent<MenuButtonJuiceTarget>();

            if (target == null)
                target = buttons[i].gameObject.AddComponent<MenuButtonJuiceTarget>();

            target.Setup(this, i);
            targets.Add(target);
        }
    }

    private void OnEnable()
    {
        shownTime = Time.unscaledTime;

        // The layout group uses the buttons' scale. Place the buttons at
        // their normal size first, then hold the layout still while they
        // animate. Otherwise it laid them out while the entrance had them
        // at size 0, and they came back piled on top of each other, off
        // to the side (after right-clicking back from class selection).
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].ApplyRest();
        }

        if (layout != null)
        {
            layout.enabled = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            layout.enabled = false;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].ResetState(playEntrance);
        }
    }

    private void OnDisable()
    {
        // Leave the buttons looking normal if the menu is switched off
        // in the middle of an animation.
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].ApplyRest();
        }

        if (layout != null)
            layout.enabled = true;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
        float now = Time.unscaledTime;

        for (int i = 0; i < targets.Count; i++)
        {
            MenuButtonJuiceTarget target = targets[i];

            if (target == null || !target.isActiveAndEnabled)
                continue;

            float entrance = 1f;

            if (playEntrance)
            {
                float start = shownTime + entranceDelay + entranceStagger * i;
                entrance = Mathf.Clamp01((now - start) / entranceDuration);
            }

            target.Tick(dt, now, entrance);
        }
    }

    // Settings read by the buttons.
    public float EntranceSlide => entranceSlide;
    public float EntranceRotation => entranceRotation;
    public float IdleBreath => idleBreath;
    public float IdleSpeed => idleSpeed;
    public float HoverScale => hoverScale;
    public float HoverSlide => hoverSlide;
    public float HoverWobble => hoverWobble;
    public bool LetterWave => letterWave;
    public float WaveHeight => waveHeight;
    public float WaveDuration => waveDuration;
    public float PressScale => pressScale;
    public float ReleasePunch => releasePunch;
    public float Stiffness => stiffness;
    public float Damping => damping;
}

// Added at runtime to each button by MenuButtonJuice.
[DisallowMultipleComponent]
public class MenuButtonJuiceTarget : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler,
    ISelectHandler,
    IDeselectHandler
{
    private MenuButtonJuice owner;
    private int index;

    private Button button;
    private RectTransform label;
    private TMP_Text labelText;
    private Vector2 labelRestPosition;
    private Vector3 restScale;
    private Quaternion restRotation;

    private bool pointerOver;
    private bool selected;
    private bool pressed;

    // Springs: scale, label slide, tilt.
    private float scale = 1f, scaleVelocity;
    private float slide, slideVelocity;
    private float tilt, tiltVelocity;

    private float waveStart = -10f;

    public void Setup(MenuButtonJuice juice, int buttonIndex)
    {
        owner = juice;
        index = buttonIndex;

        button = GetComponent<Button>();
        restScale = transform.localScale;
        restRotation = transform.localRotation;

        labelText = GetComponentInChildren<TMP_Text>(true);

        if (labelText != null && labelText.transform != transform)
        {
            label = labelText.rectTransform;
            labelRestPosition = label.anchoredPosition;
        }
    }

    public void ResetState(bool fromEntrance)
    {
        pointerOver = false;
        selected = false;
        pressed = false;

        scale = 1f;
        scaleVelocity = 0f;
        slide = 0f;
        slideVelocity = 0f;
        tilt = 0f;
        tiltVelocity = 0f;

        if (fromEntrance)
        {
            transform.localScale = Vector3.zero;
            transform.localRotation = restRotation;
        }
        else
        {
            ApplyRest();
        }
    }

    public void ApplyRest()
    {
        transform.localScale = restScale;
        transform.localRotation = restRotation;

        if (label != null && owner != null &&
            (owner.HoverSlide != 0f || owner.EntranceSlide != 0f))
        {
            label.anchoredPosition = labelRestPosition;
        }

        if (labelText != null)
            labelText.ForceMeshUpdate();
    }

    private bool IsInteractable() => button == null || button.IsInteractable();

    private bool IsHot() => (pointerOver || selected) && IsInteractable();

    public void Tick(float dt, float now, float entrance)
    {
        if (owner == null)
            return;

        float targetScale = pressed && IsInteractable()
            ? owner.PressScale
            : IsHot() ? owner.HoverScale : 1f;

        float targetSlide = IsHot() ? owner.HoverSlide : 0f;

        Spring(ref scale, ref scaleVelocity, targetScale, dt);
        Spring(ref slide, ref slideVelocity, targetSlide, dt);
        Spring(ref tilt, ref tiltVelocity, 0f, dt);

        // Idle breathing, each button out of step with the others.
        float breath = 1f + Mathf.Sin(now * owner.IdleSpeed + index * 1.3f) * owner.IdleBreath;

        // Entrance: back-out pop with a swing in from the side.
        float pop = EaseOutBack(entrance);
        float swing = 1f - EaseOutCubic(entrance);

        transform.localScale = restScale * Mathf.Max(0f, scale * breath * pop);
        transform.localRotation = restRotation *
            Quaternion.Euler(0f, 0f, tilt + owner.EntranceRotation * swing);

        // The label is only touched while it actually slides. Writing its
        // position every frame pinned it to where it was at Awake, before
        // the layout had placed it, so the text drifted off the button.
        bool slides = owner.HoverSlide != 0f || owner.EntranceSlide != 0f;

        if (label != null && slides)
        {
            // Never push the text past the button's edge.
            float room = LabelRoom();
            float offset = Mathf.Clamp(slide + owner.EntranceSlide * swing, -room, room);

            label.anchoredPosition = labelRestPosition + new Vector2(offset, 0f);
        }

        UpdateLetterWave(now);
    }

    // How far the label can move sideways and still be fully inside the
    // button.
    private float LabelRoom()
    {
        RectTransform buttonRect = transform as RectTransform;

        if (buttonRect == null || labelText == null)
            return 0f;

        float textWidth = labelText.textBounds.size.x;

        if (textWidth <= 0f)
            return 0f;

        return Mathf.Max(0f, (buttonRect.rect.width - textWidth) * 0.5f - 6f);
    }

    private void Spring(ref float value, ref float velocity, float target, float dt)
    {
        float k = owner.Stiffness;
        float c = 2f * Mathf.Sqrt(k) * owner.Damping;

        velocity += (k * (target - value) - c * velocity) * dt;
        value += velocity * dt;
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

    private void UpdateLetterWave(float now)
    {
        if (labelText == null || !owner.LetterWave)
            return;

        float elapsed = now - waveStart;

        // Long enough for the last letter to finish its jump, plus a frame
        // or two to put every letter back.
        float waveEnd = owner.WaveDuration + 0.025f * labelText.text.Length + 0.1f;

        if (elapsed < 0f || elapsed > waveEnd)
            return;

        labelText.ForceMeshUpdate();
        TMP_TextInfo info = labelText.textInfo;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];

            if (!character.isVisible)
                continue;

            // Each letter jumps a little after the one before it.
            float t = (elapsed - i * 0.025f) / owner.WaveDuration;

            if (t <= 0f || t >= 1f)
                continue;

            float height = Mathf.Sin(t * Mathf.PI) * owner.WaveHeight;

            Vector3[] vertices = info.meshInfo[character.materialReferenceIndex].vertices;
            int v = character.vertexIndex;

            for (int j = 0; j < 4; j++)
                vertices[v + j].y += height;
        }

        labelText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    private void StartHover()
    {
        if (!IsInteractable())
            return;

        // A little wobble kick, alternating direction per button.
        tiltVelocity += (index % 2 == 0 ? 1f : -1f) * owner.HoverWobble * 25f;
        waveStart = Time.unscaledTime;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!pointerOver && !selected)
            StartHover();

        pointerOver = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerOver = false;
        pressed = false;
    }

    public void OnSelect(BaseEventData eventData)
    {
        // Mouse clicks select the button too; only kick for a new hover.
        if (!pointerOver && !selected)
            StartHover();

        selected = true;
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsInteractable())
            pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!pressed)
            return;

        pressed = false;

        // Punch back out past the hover size.
        scaleVelocity += owner.ReleasePunch * 60f;
    }
}