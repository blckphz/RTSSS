using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Juice for the class switcher (the < Class > bar and the arrows on the
// field notes). squadsetter sets it up by itself: every button that
// calls its next / previous gets a ClassSwitchArrow, and the arrows'
// parent gets this component. Nothing to wire in the scene.
//
// On a switch:
//  - the clicked arrow shoots out the way it points, squashes and
//    springs back; the other arrow gives a small sympathetic hop;
//  - the plate between them is slapped sideways: it slides the switch's
//    way, stretches wide and flat, tilts, and springs back;
//  - its letters hop one after another in the switch's direction,
//    with a gold flash.
// Arrows also throb while hovered and squash while pressed.
// The bar's background is never still: it floats and breathes, lifts
// and brightens while the mouse is over the switcher, and flashes warm
// on every switch.
// Unscaled time.
[DisallowMultipleComponent]
public class ClassSwitchJuice : MonoBehaviour
{
    private static readonly List<ClassSwitchJuice> all = new List<ClassSwitchJuice>();

    private readonly List<ClassSwitchArrow> arrows = new List<ClassSwitchArrow>();
    private readonly List<RectTransform> plates = new List<RectTransform>();
    private readonly List<Vector2> plateRestPositions = new List<Vector2>();
    private readonly List<Vector3> plateRestScales = new List<Vector3>();
    private readonly List<Quaternion> plateRestRotations = new List<Quaternion>();
    private readonly List<ClassSwitchLetters> letters = new List<ClassSwitchLetters>();
    private readonly List<Graphic> plateGraphics = new List<Graphic>();
    private readonly List<Color> plateColors = new List<Color>();

    // Background juice.
    private float hover, hoverVelocity;
    private float flashTime = -10f;
    private Canvas canvas;

    private static readonly Color FlashColor = new Color(1f, 0.82f, 0.45f, 1f);

    private bool platesFound;

    // The class picker these arrows belong to (co-op has one per player).
    private squadsetter owner;

    // Springs for the plate.
    private float slide, slideVelocity;
    private float squash, squashVelocity;
    private float tilt, tiltVelocity;

    // Stiffer and better damped than before: snappier, settles quicker.
    private const float Stiffness = 520f;
    private const float Damping = 0.55f;

    // Sets up every button that calls this squadsetter's next / previous.
    public static void SetupFor(squadsetter setter)
    {
        if (setter == null)
            return;

        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (Button button in buttons)
        {
            int direction = 0;

            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
            {
                if (button.onClick.GetPersistentTarget(i) != setter)
                    continue;

                string method = button.onClick.GetPersistentMethodName(i);

                if (method == nameof(squadsetter.onNextButtonPressed))
                    direction = 1;
                else if (method == nameof(squadsetter.onPrevButtonPressed))
                    direction = -1;
            }

            if (direction == 0 || button.transform.parent == null)
                continue;

            Transform parent = button.transform.parent;

            if (!parent.TryGetComponent(out ClassSwitchJuice juice))
                juice = parent.gameObject.AddComponent<ClassSwitchJuice>();

            juice.owner = setter;

            juice.AddArrow(button, direction);
        }
    }

    // A class switch happened: every switcher plays; the arrow that was
    // used gets the big kick.
    public static void PlayAll(int direction)
    {
        GameObject used = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (all[i] == null)
                all.RemoveAt(i);
            else if (all[i].isActiveAndEnabled)
                all[i].Play(direction, used);
        }
    }

    // Only the switchers of one picker play (co-op: the other player's
    // bar stays still).
    public static void PlayFor(squadsetter setter, int direction)
    {
        GameObject used = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        for (int i = all.Count - 1; i >= 0; i--)
        {
            if (all[i] == null)
                all.RemoveAt(i);
            else if (all[i].isActiveAndEnabled && (all[i].owner == null || all[i].owner == setter))
                all[i].Play(direction, used);
        }
    }

    private void OnEnable()
    {
        if (!all.Contains(this))
            all.Add(this);
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    private void OnDisable()
    {
        slide = slideVelocity = 0f;
        squash = squashVelocity = 0f;
        tilt = tiltVelocity = 0f;
        hover = hoverVelocity = 0f;
        flashTime = -10f;

        for (int i = 0; i < plates.Count; i++)
        {
            if (plates[i] == null)
                continue;

            plates[i].anchoredPosition = plateRestPositions[i];
            plates[i].localScale = plateRestScales[i];
            plates[i].localRotation = plateRestRotations[i];

            if (plateGraphics[i] != null)
                plateGraphics[i].color = plateColors[i];
        }
    }

    private void AddArrow(Button button, int direction)
    {
        if (!button.TryGetComponent(out ClassSwitchArrow arrow))
            arrow = button.gameObject.AddComponent<ClassSwitchArrow>();

        arrow.Setup(direction);

        if (!arrows.Contains(arrow))
            arrows.Add(arrow);

        // Registered here as well, because a component added to an
        // inactive object only gets OnEnable once it is shown.
        if (!all.Contains(this))
            all.Add(this);

        platesFound = false;
    }

    // The plate: the other direct children (the name bar). Left out
    // under the Field notes page, which has its own punch.
    private void FindPlates()
    {
        if (platesFound)
            return;

        platesFound = true;
        plates.Clear();
        plateRestPositions.Clear();
        plateRestScales.Clear();
        plateRestRotations.Clear();
        letters.Clear();
        plateGraphics.Clear();
        plateColors.Clear();

        if (GetComponent<FieldNotesPanel>() != null)
            return;

        foreach (Transform child in transform)
        {
            if (!(child is RectTransform rect) || child.GetComponent<Button>() != null)
                continue;

            plates.Add(rect);
            plateRestPositions.Add(rect.anchoredPosition);
            plateRestScales.Add(rect.localScale);
            plateRestRotations.Add(rect.localRotation);

            Graphic graphic = rect.GetComponent<Graphic>();
            plateGraphics.Add(graphic);
            plateColors.Add(graphic != null ? graphic.color : Color.white);

            foreach (TMP_Text text in child.GetComponentsInChildren<TMP_Text>(true))
                letters.Add(ClassSwitchLetters.For(text));
        }
    }

    private void Play(int direction, GameObject used)
    {
        FindPlates();

        foreach (ClassSwitchArrow arrow in arrows)
        {
            if (arrow == null)
                continue;

            bool wasUsed = used != null && arrow.gameObject == used;
            arrow.Kick(wasUsed || (used == null && arrow.Direction == direction) ? 1f : 0.3f);
        }

        flashTime = Time.unscaledTime;
        slideVelocity += direction * 9f;
        squashVelocity += 5.5f;
        tiltVelocity -= direction * 140f;

        foreach (ClassSwitchLetters text in letters)
        {
            if (text != null)
                text.Play(direction);
        }
    }

    private void Update()
    {
        FindPlates();

        if (plates.Count == 0)
            return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        Spring(ref slide, ref slideVelocity, dt);
        Spring(ref squash, ref squashVelocity, dt);
        Spring(ref tilt, ref tiltVelocity, dt);

        // Hover eases in and out on a soft spring.
        float hoverTarget = PointerOverSwitcher() ? 1f : 0f;
        float k = 120f;
        hoverVelocity += ((hoverTarget - hover) * k - hoverVelocity * 2f * Mathf.Sqrt(k) * 0.7f) * dt;
        hover += hoverVelocity * dt;

        ApplyPlates();
    }

    private void ApplyPlates()
    {
        float now = Time.unscaledTime;

        // Idle: a slow float and breath, out of step with each other.
        float bob = Mathf.Sin(now * 1.6f);
        float breath = Mathf.Sin(now * 2.1f + 0.7f) * 0.015f;

        // Switch flash: warm, then back to its own colour.
        float flash = Mathf.Clamp01(1f - (now - flashTime) / 0.4f);
        flash *= flash;

        for (int i = 0; i < plates.Count; i++)
        {
            RectTransform plate = plates[i];

            if (plate == null)
                continue;

            float width = plate.rect.width * Mathf.Abs(plateRestScales[i].x);
            float height = plate.rect.height * Mathf.Abs(plateRestScales[i].y);

            float lift = bob * 0.04f + hover * 0.08f;
            float grow = 1f + breath + hover * 0.06f;

            plate.anchoredPosition = plateRestPositions[i] + new Vector2(slide * width * 0.06f, lift * height);
            plate.localScale = Vector3.Scale(
                plateRestScales[i],
                new Vector3(grow * (1f + squash * 0.18f), grow * (1f - squash * 0.14f), 1f));
            plate.localRotation = plateRestRotations[i] *
                Quaternion.Euler(0f, 0f, tilt * 0.05f + Mathf.Sin(now * 1.1f) * 0.6f);

            Graphic graphic = plateGraphics[i];

            if (graphic != null)
            {
                Color rest = plateColors[i];
                Color lit = Color.Lerp(rest, Color.white, 0.18f * hover);
                lit.a = rest.a;

                Color flashed = Color.Lerp(lit, FlashColor, flash * 0.8f);
                flashed.a = Mathf.Max(rest.a, flash * 0.9f);

                graphic.color = flashed;
            }
        }
    }

    // The mouse is over the bar or one of its arrows.
    private bool PointerOverSwitcher()
    {
        if (UnityEngine.InputSystem.Mouse.current == null)
            return false;

        if (canvas == null)
            canvas = GetComponentInParent<Canvas>();

        Camera cam = null;

        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main;

        Vector2 mouse = UnityEngine.InputSystem.Mouse.current.position.ReadValue();

        foreach (RectTransform plate in plates)
        {
            if (plate != null && RectTransformUtility.RectangleContainsScreenPoint(plate, mouse, cam))
                return true;
        }

        foreach (ClassSwitchArrow arrow in arrows)
        {
            if (arrow != null && arrow.IsHovered)
                return true;
        }

        return false;
    }

    private static void Spring(ref float value, ref float velocity, float dt)
    {
        float d = Damping * 2f * Mathf.Sqrt(Stiffness);
        velocity += (-value * Stiffness - velocity * d) * dt;
        value += velocity * dt;
    }
}

// One arrow of the class switcher. Added by ClassSwitchJuice.
[DisallowMultipleComponent]
public class ClassSwitchArrow : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler
{
    public int Direction { get; private set; }
    public bool IsHovered => hovered;

    private RectTransform rect;
    private Vector2 restPosition;
    private Vector3 restScale;
    private Quaternion restRotation;
    private Graphic graphic;
    private Color graphicColor;
    private bool ready;

    private bool hovered, pressed;
    private float hoverStart;

    private float scale = 1f, scaleVelocity;
    private float push, pushVelocity;
    private float flashTime = -10f;

    private const float Stiffness = 560f;
    private const float Damping = 0.55f;

    public void Setup(int direction)
    {
        Direction = direction;

        if (ready)
            return;

        ready = true;
        rect = (RectTransform)transform;
        restPosition = rect.anchoredPosition;
        restScale = rect.localScale;
        restRotation = rect.localRotation;

        graphic = GetComponent<Graphic>();

        if (graphic != null)
            graphicColor = graphic.color;
    }

    // strength 1 = the arrow that was used, less = the other one.
    public void Kick(float strength)
    {
        pushVelocity += 30f * strength;
        scaleVelocity += 9f * strength;

        if (strength >= 1f)
            flashTime = Time.unscaledTime;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        hoverStart = Time.unscaledTime;
        scaleVelocity += 3f;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
    }

    private void OnDisable()
    {
        hovered = pressed = false;
        scale = 1f; scaleVelocity = 0f;
        push = 0f; pushVelocity = 0f;

        if (!ready)
            return;

        rect.anchoredPosition = restPosition;
        rect.localScale = restScale;
        rect.localRotation = restRotation;

        if (graphic != null)
            graphic.color = graphicColor;
    }

    private void Update()
    {
        if (!ready)
            return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float now = Time.unscaledTime;
        float d = Damping * 2f * Mathf.Sqrt(Stiffness);

        float scaleTarget = pressed ? 0.82f : hovered ? 1.2f : 1f;
        scaleVelocity += ((scaleTarget - scale) * Stiffness - scaleVelocity * d) * dt;
        scale += scaleVelocity * dt;

        pushVelocity += (-push * Stiffness - pushVelocity * d) * dt;
        push += pushVelocity * dt;

        // Throbs while hovered, breathes gently when not. Only the size
        // changes: moving the arrow would slide its click area out from
        // under the mouse.
        float throb = hovered
            ? 1f + Mathf.Abs(Mathf.Sin((now - hoverStart) * 7f)) * 0.12f
            : 1f + Mathf.Sin(now * 2.2f + Direction) * 0.04f;

        Vector2 size = rect.rect.size;
        float unit = Mathf.Min(Mathf.Abs(size.x * restScale.x), Mathf.Abs(size.y * restScale.y));

        // The kick after a click still shoots it out the way it points.
        rect.anchoredPosition = restPosition + new Vector2(Direction * unit * push * 0.08f, 0f);
        rect.localScale = restScale * Mathf.Max(0f, scale * throb);
        rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, -Direction * push * 0.6f);

        if (graphic != null)
        {
            float t = (now - flashTime) / 0.2f;

            if (t >= 0f && t <= 1.1f)
                graphic.color = Color.Lerp(Color.white, graphicColor, Mathf.Clamp01(t));
        }
    }
}

// Letters hop one after another in the switch's direction and flash
// gold. Added to a text by ClassSwitchJuice (or squadsetter).
[DisallowMultipleComponent]
public class ClassSwitchLetters : MonoBehaviour
{
    private const float LetterDelay = 0.022f;
    private const float HopTime = 0.2f;

    private static readonly Color32 Flash = new Color32(255, 214, 110, 255);

    private TMP_Text text;
    private float start = -10f;
    private int direction = 1;
    private bool animating;

    public static ClassSwitchLetters For(TMP_Text text)
    {
        if (text == null)
            return null;

        if (!text.TryGetComponent(out ClassSwitchLetters letters))
            letters = text.gameObject.AddComponent<ClassSwitchLetters>();

        letters.text = text;
        return letters;
    }

    public void Play(int switchDirection)
    {
        if (text == null)
            text = GetComponent<TMP_Text>();

        direction = switchDirection >= 0 ? 1 : -1;
        start = Time.unscaledTime;
        animating = true;
    }

    private void OnDisable()
    {
        if (animating && text != null)
            text.ForceMeshUpdate();

        animating = false;
    }

    private void LateUpdate()
    {
        if (!animating || text == null)
            return;

        // The text may have just changed (new class name): fresh mesh.
        text.ForceMeshUpdate();
        TMP_TextInfo info = text.textInfo;

        float elapsed = Time.unscaledTime - start;
        int count = info.characterCount;

        if (elapsed > HopTime + LetterDelay * count + 0.05f)
        {
            animating = false;
            text.ForceMeshUpdate();
            return;
        }

        float hopHeight = text.fontSize * 0.45f;

        for (int i = 0; i < count; i++)
        {
            TMP_CharacterInfo c = info.characterInfo[i];

            if (!c.isVisible)
                continue;

            int order = direction > 0 ? i : count - 1 - i;
            float t = (elapsed - order * LetterDelay) / HopTime;

            if (t <= 0f || t >= 1f)
                continue;

            float arc = Mathf.Sin(t * Mathf.PI);
            float grow = 1f + arc * 0.35f;

            int m = c.materialReferenceIndex;
            int v = c.vertexIndex;

            Vector3[] vertices = info.meshInfo[m].vertices;
            Color32[] colors = info.meshInfo[m].colors32;

            Vector3 center = (vertices[v] + vertices[v + 2]) * 0.5f;
            Vector3 lift = new Vector3(direction * arc * hopHeight * 0.15f, arc * hopHeight, 0f);

            for (int j = 0; j < 4; j++)
            {
                vertices[v + j] = center + (vertices[v + j] - center) * grow + lift;
                colors[v + j] = Color32.Lerp(colors[v + j], Flash, arc);
            }
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }
}
