using UnityEngine;

// "Coming closer to the camera" for thrown things (bombs, eggs): while
// in the air the object grows with its height, and a soft round shadow
// stays on the ground under it, shrinking and fading the higher it is.
//
// Usage from a projectile:
//   Begin(transform, groundStart, settings) when it is thrown,
//   Update(height01, groundPosition) every frame of the flight,
//   End() when it lands or goes away (puts the scale back, removes
//   the shadow).
public class FlightShadow
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Size at the top of the arc (1.35 = 35% bigger). 1 = no growth.")]
        [Min(1f)] public float maxScale = 1.35f;

        [Tooltip("Draw a shadow on the ground under it.")]
        public bool showShadow = true;

        [Tooltip("Shadow width in world units when it's on the ground.")]
        [Min(0f)] public float shadowSize = 0.7f;

        [Tooltip("Shadow size at the top of the arc, compared to on the ground.")]
        [Range(0f, 1f)] public float shadowScaleAtTop = 0.55f;

        [Range(0f, 1f)] public float shadowAlpha = 0.4f;
        [Range(0f, 1f)] public float shadowAlphaAtTop = 0.18f;
    }

    private static Sprite shadowSprite;

    private Transform target;
    private Vector3 restScale;
    private Settings settings;
    private SpriteRenderer shadow;

    public void Begin(Transform target, Vector3 groundPosition, Settings settings)
    {
        End();

        this.target = target;
        this.settings = settings ?? new Settings();
        restScale = target.localScale;

        if (!this.settings.showShadow || this.settings.shadowSize <= 0f)
            return;

        GameObject shadowObject = new GameObject(target.name + " Shadow");
        shadow = shadowObject.AddComponent<SpriteRenderer>();
        shadow.sprite = GetShadowSprite();

        // Just under the thrown sprite.
        SpriteRenderer source = target.GetComponentInChildren<SpriteRenderer>();

        if (source != null)
        {
            shadow.sortingLayerID = source.sortingLayerID;
            shadow.sortingOrder = source.sortingOrder - 1;
        }

        Update(0f, groundPosition);
    }

    // height01: 0 on the ground, 1 at the top of the arc.
    public void Update(float height01, Vector3 groundPosition)
    {
        if (target == null)
            return;

        float h = Mathf.Clamp01(height01);

        target.localScale = restScale * Mathf.Lerp(1f, settings.maxScale, h);

        if (shadow == null)
            return;

        shadow.transform.position = groundPosition;

        // The shadow is flatter than wide, like on a floor.
        float size = settings.shadowSize * Mathf.Lerp(1f, settings.shadowScaleAtTop, h);
        shadow.transform.localScale = new Vector3(size, size * 0.5f, 1f);

        Color color = Color.black;
        color.a = Mathf.Lerp(settings.shadowAlpha, settings.shadowAlphaAtTop, h);
        shadow.color = color;
    }

    public void End()
    {
        if (target != null)
            target.localScale = restScale;

        if (shadow != null)
            Object.Destroy(shadow.gameObject);

        shadow = null;
        target = null;
    }

    // A soft round blob, made once. 1 world unit wide.
    private static Sprite GetShadowSprite()
    {
        if (shadowSprite != null)
            return shadowSprite;

        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                // Solid in the middle, soft edge.
                float a = 1f - Mathf.SmoothStep(0.55f, 1f, d);
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        shadowSprite = Sprite.Create(
            texture,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            size);

        shadowSprite.name = "Flight Shadow";
        return shadowSprite;
    }
}