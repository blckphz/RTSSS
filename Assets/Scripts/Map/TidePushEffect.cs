
using System.Collections.Generic;
using UnityEngine;

// Juice for a unit the tide pushes off a flooded tile: water splashes
// up where it stood, the unit hops over to its new tile, and it lands
// with a smaller splash.
//
// Only the unit's children (its sprite and so on) are moved during the
// hop. The unit itself is already on its new tile, so the grid,
// targeting and movement see it there straight away.
public class TidePushEffect : MonoBehaviour
{
    [System.Serializable]
    public class Settings
    {
        [Tooltip("Seconds the hop to the new tile takes. 0 = snap.")]
        [Min(0f)] public float hopDuration = 0.4f;

        [Tooltip("How high the unit hops, in world units.")]
        [Min(0f)] public float hopHeight = 0.6f;

        [Tooltip("Droplets in the splash where the unit was standing.")]
        [Range(0, 80)] public int splashDroplets = 26;

        [Tooltip("Droplets in the splash where the unit lands.")]
        [Range(0, 80)] public int landingDroplets = 10;

        [Tooltip("Overall size of the splashes.")]
        [Min(0.05f)] public float splashSize = 1f;

        public Color waterColor = new Color(0.45f, 0.8f, 1f, 1f);

        public Color foamColor = Color.white;

        [Tooltip("Optional. Material for the droplets. Empty = a plain unlit sprite material.")]
        public Material splashMaterial;

        [Tooltip("Optional. Spawned where the unit was standing, instead of the built-in splash.")]
        public GameObject splashPrefab;

        [Tooltip("Optional. Played once per pushed unit.")]
        public AudioClip splashSound;

        [Range(0f, 1f)] public float splashVolume = 0.8f;
    }

    // ============================================================
    // PLAY
    // ============================================================

    public static void Play(
        GameObject unit,
        Vector3 fromWorldPosition,
        Settings settings)
    {
        if (unit == null)
            return;

        if (settings == null)
            settings = new Settings();

        GetSorting(unit, out int sortingLayerId, out int sortingOrder);

        // Splash where the unit was standing (now water).
        if (settings.splashPrefab != null)
        {
            Instantiate(
                settings.splashPrefab,
                fromWorldPosition,
                Quaternion.identity);
        }
        else
        {
            SpawnSplash(
                fromWorldPosition,
                settings.splashDroplets,
                settings.splashSize,
                settings,
                sortingLayerId,
                sortingOrder + 5);
        }

        if (settings.splashSound != null &&
            AudioFXManager.Instance != null)
        {
            AudioFXManager.Instance.Play(
                settings.splashSound,
                settings.splashVolume);
        }

        TidePushEffect effect = unit.GetComponent<TidePushEffect>();

        if (effect == null)
            effect = unit.AddComponent<TidePushEffect>();

        effect.Begin(
            fromWorldPosition - unit.transform.position,
            settings,
            sortingLayerId,
            sortingOrder);
    }

    // ============================================================
    // HOP
    // ============================================================

    private readonly List<Transform> movedChildren = new List<Transform>();

    private Settings settings;
    private Vector3 startOffset;
    private Vector3 appliedOffset;
    private float elapsed;
    private bool hopping;
    private int sortingLayerId;
    private int sortingOrder;

    private void Begin(
        Vector3 offset,
        Settings hopSettings,
        int layerId,
        int order)
    {
        // A new push during a hop starts again from where the unit
        // is drawn right now.
        Vector3 drawnOffset = hopping ? appliedOffset : Vector3.zero;

        RemoveOffset();

        settings = hopSettings;
        sortingLayerId = layerId;
        sortingOrder = order;

        startOffset = offset + drawnOffset;
        elapsed = 0f;

        movedChildren.Clear();

        foreach (Transform child in transform)
            movedChildren.Add(child);

        if (settings.hopDuration <= 0f ||
            startOffset.sqrMagnitude < 0.0001f)
        {
            hopping = false;
            Land();
            return;
        }

        hopping = true;
        enabled = true;

        // Draw the unit where it was on this very frame, so it never
        // flashes on the new tile before the hop starts.
        SetOffset(startOffset);
    }

    private void LateUpdate()
    {
        if (!hopping)
        {
            enabled = false;
            return;
        }

        elapsed += Time.deltaTime;

        float t = Mathf.Clamp01(elapsed / settings.hopDuration);

        // Ease out sideways, simple arc upwards.
        float sideways = 1f - (1f - t) * (1f - t);
        float arc = 4f * t * (1f - t) * settings.hopHeight;

        SetOffset(
            startOffset * (1f - sideways) +
            Vector3.up * arc);

        if (t >= 1f)
        {
            hopping = false;
            RemoveOffset();
            Land();
        }
    }

    private void Land()
    {
        SpawnSplash(
            transform.position,
            settings.landingDroplets,
            settings.splashSize * 0.6f,
            settings,
            sortingLayerId,
            sortingOrder + 5);

        enabled = false;
    }

    // Moves the children by the change in offset only, so whatever
    // else animates them keeps working.
    private void SetOffset(Vector3 offset)
    {
        Vector3 delta = offset - appliedOffset;

        for (int i = 0; i < movedChildren.Count; i++)
        {
            Transform child = movedChildren[i];

            if (child != null)
                child.position += delta;
        }

        appliedOffset = offset;
    }

    private void RemoveOffset()
    {
        if (appliedOffset != Vector3.zero)
            SetOffset(Vector3.zero);
    }

    private void OnDisable()
    {
        if (hopping)
        {
            hopping = false;
            RemoveOffset();
        }
    }

    // ============================================================
    // SPLASH
    // ============================================================

    private static Material defaultSplashMaterial;

    private static void SpawnSplash(
        Vector3 position,
        int droplets,
        float size,
        Settings settings,
        int sortingLayerId,
        int sortingOrder)
    {
        if (droplets <= 0)
            return;

        GameObject splash = new GameObject("TideSplash");
        splash.transform.position = position;

        ParticleSystem particles = splash.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f * size, 4.8f * size);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f * size, 0.16f * size);
        main.startColor = new ParticleSystem.MinMaxGradient(
            settings.waterColor,
            settings.foamColor);
        main.gravityModifier = 1.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        main.maxParticles = droplets;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[]
        {
            new ParticleSystem.Burst(0f, (short)droplets)
        });

        // A cone pointing up the screen, so the water sprays upwards
        // and falls back down.
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 38f;
        shape.radius = 0.2f * size;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime =
            particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
            1f,
            new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0.2f)));

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime =
            particles.colorOverLifetime;
        colorOverLifetime.enabled = true;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(1f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });

        colorOverLifetime.color = fade;

        ParticleSystemRenderer renderer =
            splash.GetComponent<ParticleSystemRenderer>();

        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = settings.splashMaterial != null
            ? settings.splashMaterial
            : GetDefaultSplashMaterial();
        renderer.sortingLayerID = sortingLayerId;
        renderer.sortingOrder = sortingOrder;

        particles.Play();
    }

    private static Material GetDefaultSplashMaterial()
    {
        if (defaultSplashMaterial != null)
            return defaultSplashMaterial;

        Shader shader =
            Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");

        if (shader == null)
            shader = Shader.Find("Sprites/Default");

        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        if (shader == null)
            return null;

        defaultSplashMaterial = new Material(shader)
        {
            name = "TideSplash (runtime)"
        };

        return defaultSplashMaterial;
    }

    // Draw the splash just above the unit's own sprite.
    private static void GetSorting(
        GameObject unit,
        out int sortingLayerId,
        out int sortingOrder)
    {
        sortingLayerId = 0;
        sortingOrder = 0;

        SpriteRenderer sprite =
            unit.GetComponentInChildren<SpriteRenderer>();

        if (sprite == null)
            return;

        sortingLayerId = sprite.sortingLayerID;
        sortingOrder = sprite.sortingOrder;
    }
}
