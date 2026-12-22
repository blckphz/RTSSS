using TMPro;
using UnityEngine;

// Makes a title gently pulse: it breathes bigger and smaller, with an
// optional heartbeat-like bump at the top of each pulse and a slow
// tilt.
//
// On a TextMeshPro text it moves only the letters (around the middle
// of the text) and never touches the object's position, size or
// rotation. So the layout, anchors and screen size always decide where
// the title is, and it can't drift (moving the transform pinned it to
// where it was when the menu opened). On anything else it scales the
// transform. Unscaled time: also runs while paused.
[DisallowMultipleComponent]
public class TitlePulse : MonoBehaviour
{
    [Tooltip("How much bigger it gets at the top of a pulse (0.05 = 5%).")]
    [SerializeField, Min(0f)] private float pulseAmount = 0.05f;
    [Tooltip("Pulses per second.")]
    [SerializeField, Min(0f)] private float pulsesPerSecond = 0.6f;
    [Tooltip("Extra quick bump at the top of each pulse (0 = smooth breathing).")]
    [SerializeField, Min(0f)] private float beatAmount = 0.02f;
    [Tooltip("Slow side-to-side tilt, in degrees.")]
    [SerializeField, Min(0f)] private float tiltDegrees = 1.5f;
    [SerializeField, Min(0f)] private float tiltSpeed = 0.35f;

    private TMP_Text text;
    private Vector3 restScale;
    private Quaternion restRotation;
    private float startTime;

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
        restScale = transform.localScale;
        restRotation = transform.localRotation;
    }

    private void OnEnable()
    {
        startTime = Time.unscaledTime;
    }

    private void OnDisable()
    {
        if (text != null)
        {
            text.ForceMeshUpdate();
        }
        else
        {
            transform.localScale = restScale;
            transform.localRotation = restRotation;
        }
    }

    private void LateUpdate()
    {
        float time = Time.unscaledTime - startTime;
        float phase = time * pulsesPerSecond * Mathf.PI * 2f;

        // 0..1 breathing.
        float breath = (1f - Mathf.Cos(phase)) * 0.5f;

        // A short bump when the breath peaks.
        float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(phase - Mathf.PI * 0.5f)), 8f);

        float scale = 1f + breath * pulseAmount + beat * beatAmount;
        float tilt = Mathf.Sin(time * tiltSpeed * Mathf.PI * 2f) * tiltDegrees;

        if (text == null)
        {
            transform.localScale = restScale * scale;
            transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, tilt);
            return;
        }

        PulseLetters(scale, tilt);
    }

    private void PulseLetters(float scale, float tilt)
    {
        // Fresh letters every frame, then scale them around the middle
        // of the text.
        text.ForceMeshUpdate();

        TMP_TextInfo info = text.textInfo;

        if (info.characterCount == 0)
            return;

        Vector3 center = text.textBounds.center;
        Quaternion rotation = Quaternion.Euler(0f, 0f, tilt);

        for (int m = 0; m < info.meshInfo.Length; m++)
        {
            Vector3[] vertices = info.meshInfo[m].vertices;

            if (vertices == null)
                continue;

            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = center + rotation * ((vertices[i] - center) * scale);
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }
}