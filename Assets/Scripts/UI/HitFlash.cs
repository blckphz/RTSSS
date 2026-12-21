using UnityEngine;
using UnityEngine.UI;

// Flashes a red glow around the screen edges when one of your units
// takes damage. Big hits flash harder; losing a unit flashes hardest.
// Lives on the "Hit Flash" canvas in GameScene; the edge image is a
// normal scene object, so its sprite, colour and size can be changed there.
public sealed class HitFlash : MonoBehaviour
{
    [SerializeField] private Image edge;
    [SerializeField] private Color color = new Color(0.85f, 0.05f, 0.05f, 1f);

    [Tooltip("Strength of a small hit (0-1).")]
    [SerializeField, Range(0f, 1f)] private float minStrength = 0.35f;
    [Tooltip("Strength of a hit that takes a unit's whole health bar, or kills it.")]
    [SerializeField, Range(0f, 1f)] private float maxStrength = 0.8f;
    [SerializeField, Min(0.01f)] private float riseTime = 0.04f;
    [SerializeField, Min(0.01f)] private float fadeTime = 0.45f;

    private float peak;
    private float time = float.MaxValue;

    private void Awake()
    {
        SetAlpha(0f);
    }

    private void OnEnable()
    {
        HealthManager.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        HealthManager.OnDamaged -= HandleDamaged;
        SetAlpha(0f);
        time = float.MaxValue;
    }

    private void HandleDamaged(HealthManager unit, int damage)
    {
        if (unit == null || unit.GetTeam() != Team.Player)
            return;

        float share = unit.GetMaxHealth() > 0
            ? Mathf.Clamp01((float)damage / unit.GetMaxHealth())
            : 0.5f;
        float strength = unit.IsDead()
            ? maxStrength
            : Mathf.Lerp(minStrength, maxStrength, share);

        // A second hit during a flash only ever makes it brighter.
        float current = CurrentAlpha();
        peak = Mathf.Max(strength, current);
        time = current > 0f ? riseTime : 0f;
    }

    private void Update()
    {
        if (time == float.MaxValue)
            return;

        // Unscaled, so the hit-stop and pause don't freeze the flash.
        time += Time.unscaledDeltaTime;
        float alpha = CurrentAlpha();
        SetAlpha(alpha);

        if (time >= riseTime + fadeTime)
        {
            SetAlpha(0f);
            time = float.MaxValue;
        }
    }

    private float CurrentAlpha()
    {
        if (time == float.MaxValue)
            return 0f;
        if (time < riseTime)
            return peak * (time / riseTime);
        float t = Mathf.Clamp01((time - riseTime) / fadeTime);
        return peak * (1f - t) * (1f - t);
    }

    private void SetAlpha(float alpha)
    {
        if (edge == null)
            return;
        Color c = color;
        c.a = color.a * alpha;
        edge.color = c;
        edge.enabled = alpha > 0.001f;
    }
}
