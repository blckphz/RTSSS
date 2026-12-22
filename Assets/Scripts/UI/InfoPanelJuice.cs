using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Juice for the unit info panel (the text with the abilities), on top
// of CanvasInfoManager. Only moves and fades letters; the text itself
// and the layout stay CanvasInfoManager's.
//
// - Selecting a unit: the text cascades in, letter by letter, rising
//   into place and fading in.
// - Hovering an ability name: it springs a little to the right and
//   grows, and eases back when the mouse leaves.
// - Picking an ability: its name does a quick hop, letter after letter,
//   and then keeps a gentle wave while it's selected.
public class InfoPanelJuice : MonoBehaviour
{
    [SerializeField] private CanvasInfoManager infoManager;
    [SerializeField] private TMP_Text text;

    [Header("Reveal (new unit selected)")]
    [SerializeField] private bool revealOnSelect = true;
    [SerializeField, Min(0.01f)] private float revealDuration = 0.22f;
    [Tooltip("The whole cascade never takes longer than this (seconds).")]
    [SerializeField, Min(0f)] private float revealSpread = 0.3f;
    [SerializeField] private float revealRise = 14f;

    [Header("Ability Hover")]
    [SerializeField] private float hoverSlide = 10f;
    [SerializeField, Min(1f)] private float hoverScale = 1.08f;
    [Tooltip("How fast the hover eases in and out.")]
    [SerializeField, Min(0.1f)] private float hoverSpeed = 14f;

    [Header("Selected Ability")]
    [SerializeField] private float selectHop = 12f;
    [SerializeField, Min(0.01f)] private float selectHopDuration = 0.28f;
    [SerializeField] private float selectedWaveHeight = 2.5f;
    [SerializeField] private float selectedWaveSpeed = 5f;

    private string cachedText;
    private Vector3[][] baseVertices;
    private Color32[][] baseColors;

    private readonly Dictionary<int, float> hoverAmounts = new Dictionary<int, float>();
    private readonly List<int> hoverKeys = new List<int>();

    private float revealStart = -10f;
    private float hopStart = -10f;
    private int hopIndex = -1;

    private Canvas canvas;

    private void Awake()
    {
        if (infoManager == null)
            infoManager = GetComponentInParent<CanvasInfoManager>();

        if (infoManager == null)
            infoManager = FindAnyObjectByType<CanvasInfoManager>();

        if (text == null && infoManager != null)
            text = infoManager.InfoText;

        if (text == null)
            text = GetComponent<TMP_Text>();

        if (text != null)
            canvas = text.canvas;
    }

    private void OnEnable()
    {
        HoverInfoTrigger.SelectionChanged += HandleSelectionChanged;
        CanvasInfoManager.AbilitySelected += HandleAbilitySelected;
    }

    private void OnDisable()
    {
        HoverInfoTrigger.SelectionChanged -= HandleSelectionChanged;
        CanvasInfoManager.AbilitySelected -= HandleAbilitySelected;
        hoverAmounts.Clear();

        if (text != null)
            text.ForceMeshUpdate();
    }

    private void HandleSelectionChanged(HoverInfoTrigger trigger, bool selected)
    {
        if (selected && revealOnSelect)
            revealStart = Time.unscaledTime;
    }

    private void HandleAbilitySelected(AttackUnit unit, AbilitySO ability)
    {
        hopStart = Time.unscaledTime;
        hopIndex = infoManager != null ? infoManager.SelectedAbilityIndex : -1;

        if (hopIndex < 0 && unit != null && unit.GetCharacterData() != null)
            hopIndex = unit.GetCharacterData().GetAbilities().IndexOf(ability);
    }

    // After CanvasInfoManager has written the text this frame.
    private void LateUpdate()
    {
        if (text == null || !text.isActiveAndEnabled)
            return;

        if (cachedText != text.text || baseVertices == null)
            CacheBase();

        TMP_TextInfo info = text.textInfo;

        if (!RestoreBase(info))
        {
            CacheBase();
            return;
        }

        float now = Time.unscaledTime;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        UpdateHover(info, dt);

        int selectedIndex = infoManager != null ? infoManager.SelectedAbilityIndex : -1;

        // Ability names: hover, hop, wave.
        for (int l = 0; l < info.linkCount; l++)
        {
            TMP_LinkInfo link = info.linkInfo[l];
            int abilityIndex = AbilityIndexOf(link);

            if (abilityIndex < 0)
                continue;

            hoverAmounts.TryGetValue(abilityIndex, out float hover);

            bool selected = abilityIndex == selectedIndex;
            bool hopping = abilityIndex == hopIndex && now - hopStart < selectHopDuration + link.linkTextLength * 0.03f;

            if (hover <= 0.001f && !selected && !hopping)
                continue;

            for (int c = 0; c < link.linkTextLength; c++)
            {
                int charIndex = link.linkTextfirstCharacterIndex + c;

                if (charIndex >= info.characterCount)
                    break;

                TMP_CharacterInfo character = info.characterInfo[charIndex];

                if (!character.isVisible)
                    continue;

                float y = 0f;

                if (selected)
                    y += Mathf.Sin(now * selectedWaveSpeed - c * 0.45f) * selectedWaveHeight;

                if (hopping)
                {
                    float t = (now - hopStart - c * 0.03f) / selectHopDuration;

                    if (t > 0f && t < 1f)
                        y += Mathf.Sin(t * Mathf.PI) * selectHop;
                }

                Transform(info, character,
                    new Vector3(hover * hoverSlide, y, 0f),
                    1f + hover * (hoverScale - 1f),
                    1f);
            }
        }

        // Reveal cascade over everything.
        float revealTime = now - revealStart;
        int visible = info.characterCount;
        float stagger = visible > 1 ? Mathf.Min(0.012f, revealSpread / visible) : 0f;

        if (revealOnSelect && revealTime < revealDuration + stagger * visible)
        {
            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];

                if (!character.isVisible)
                    continue;

                float t = Mathf.Clamp01((revealTime - i * stagger) / revealDuration);
                float u = 1f - t;
                float ease = 1f - u * u * u;

                Transform(info, character, new Vector3(0f, -(1f - ease) * revealRise, 0f), 1f, ease);
            }
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }

    private void UpdateHover(TMP_TextInfo info, float dt)
    {
        int hovered = -1;

        if (Mouse.current != null && info.linkCount > 0)
        {
            Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;

            int link = TMP_TextUtilities.FindIntersectingLink(text, Mouse.current.position.ReadValue(), camera);

            if (link >= 0 && link < info.linkCount)
                hovered = AbilityIndexOf(info.linkInfo[link]);
        }

        if (hovered >= 0 && !hoverAmounts.ContainsKey(hovered))
            hoverAmounts[hovered] = 0f;

        hoverKeys.Clear();
        hoverKeys.AddRange(hoverAmounts.Keys);

        for (int i = 0; i < hoverKeys.Count; i++)
        {
            int key = hoverKeys[i];
            float target = key == hovered ? 1f : 0f;
            float value = Mathf.MoveTowards(hoverAmounts[key], target, dt * hoverSpeed * 0.5f);
            value = Mathf.Lerp(value, target, 1f - Mathf.Exp(-hoverSpeed * dt));

            if (target == 0f && value < 0.001f)
                hoverAmounts.Remove(key);
            else
                hoverAmounts[key] = value;
        }
    }

    private static int AbilityIndexOf(TMP_LinkInfo link)
    {
        string id = link.GetLinkID();

        if (id == null || !id.StartsWith("ability_"))
            return -1;

        return int.TryParse(id.Substring(8), out int index) ? index : -1;
    }

    // Moves / scales / fades one letter, from its current vertices.
    private static void Transform(TMP_TextInfo info, TMP_CharacterInfo character, Vector3 offset, float scale, float alpha)
    {
        int m = character.materialReferenceIndex;
        int v = character.vertexIndex;

        Vector3[] vertices = info.meshInfo[m].vertices;
        Color32[] colors = info.meshInfo[m].colors32;

        if (vertices == null || v + 3 >= vertices.Length)
            return;

        Vector3 center = (vertices[v] + vertices[v + 2]) * 0.5f;

        for (int j = 0; j < 4; j++)
        {
            vertices[v + j] = center + (vertices[v + j] - center) * scale + offset;

            if (alpha < 1f && colors != null)
                colors[v + j].a = (byte)(colors[v + j].a * Mathf.Clamp01(alpha));
        }
    }

    private void CacheBase()
    {
        text.ForceMeshUpdate();

        TMP_TextInfo info = text.textInfo;
        cachedText = text.text;

        baseVertices = new Vector3[info.meshInfo.Length][];
        baseColors = new Color32[info.meshInfo.Length][];

        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            baseVertices[i] = (Vector3[])info.meshInfo[i].vertices.Clone();
            baseColors[i] = (Color32[])info.meshInfo[i].colors32.Clone();
        }
    }

    private bool RestoreBase(TMP_TextInfo info)
    {
        if (baseVertices == null || baseVertices.Length != info.meshInfo.Length)
            return false;

        for (int i = 0; i < info.meshInfo.Length; i++)
        {
            if (baseVertices[i] == null ||
                info.meshInfo[i].vertices == null ||
                baseVertices[i].Length != info.meshInfo[i].vertices.Length ||
                baseColors[i].Length != info.meshInfo[i].colors32.Length)
            {
                return false;
            }

            System.Array.Copy(baseVertices[i], info.meshInfo[i].vertices, baseVertices[i].Length);
            System.Array.Copy(baseColors[i], info.meshInfo[i].colors32, baseColors[i].Length);
        }

        return true;
    }
}