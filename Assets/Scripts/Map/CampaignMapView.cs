using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The map's world header ("WORLD 1 / 3" + world name) and the route notes
// at the bottom. Both are normal GameObjects in GameScene (the "Region"
// object and its "Route notes" child), so they can be moved and styled in
// the Scene view. This script only fills in the text and colours.
public sealed class CampaignMapView : MonoBehaviour
{
    [Header("Header")]
    [SerializeField] private TMP_Text worldNumberText;
    [SerializeField] private TMP_Text worldNameText;

    [Header("Route notes")]
    [SerializeField] private GameObject routeNotes;
    [SerializeField] private TMP_Text headingText;
    [SerializeField] private TMP_Text detailText;

    [Header("Accent")]
    [Tooltip("Lines and diamonds tinted with the world's colour. " +
             "Left empty, every child named Rule or Tip is used.")]
    [SerializeField] private Graphic[] accentParts;

    [SerializeField] private Color[] worldAccents =
    {
        new Color32(124, 54, 29, 255),
        new Color32(38, 84, 55, 255),
        new Color32(80, 46, 99, 255)
    };

    private CampaignWorld world;
    private Color accent = Color.white;
    private string hint;
    private string stage;
    private IconBehav hovered;

    private void Awake()
    {
        if (accentParts == null || accentParts.Length == 0)
        {
            var parts = new List<Graphic>();
            foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            {
                if (graphic.name == "Rule" || graphic.name == "Tip")
                    parts.Add(graphic);
            }
            accentParts = parts.ToArray();
        }
    }

    // Called by LevelMapManager when a world's map is shown.
    public void Setup(CampaignWorld current, int index, int worldCount)
    {
        Awake();

        world = current;
        accent = worldAccents != null && worldAccents.Length > 0
            ? worldAccents[Mathf.Clamp(index, 0, worldAccents.Length - 1)]
            : Color.white;

        gameObject.SetActive(true);

        if (worldNumberText != null)
        {
            worldNumberText.text = $"WORLD  {index + 1}  /  {worldCount}";
            worldNumberText.color = accent;
        }

        if (worldNameText != null)
            worldNameText.text = world != null ? world.worldName : "";

        if (detailText != null)
            detailText.color = accent;

        foreach (var part in accentParts)
        {
            if (part != null)
                part.color = accent;
        }
    }

    public void Refresh(List<List<LevelNode>> route)
    {
        int count = 0;
        LevelNode first = null;
        foreach (var row in route)
        foreach (var node in row)
        {
            if (node == null || !node.IsUnlocked || node.IsCompleted)
                continue;
            if (first == null)
                first = node;
            count++;
        }

        hovered = null;
        if (first == null)
        {
            stage = null;
            SetVisible(false);
            return;
        }

        stage = count == 1 ? first.Encounter.encounterName : "Choose your path";
        hint = first.Row == 0 && world != null ? world.arrivalText :
            count == 1 ? first.Encounter.description :
            "Inspect a gold marker to see what lies ahead.";
        SetNotes(stage, hint);
    }

    public void HideForEndScreen()
    {
        SetVisible(false);
        gameObject.SetActive(false);
    }

    public void SetVisible(bool visible)
    {
        if (routeNotes != null)
            routeNotes.SetActive(visible && !string.IsNullOrEmpty(stage));
    }

    public void Inspect(IconBehav marker, bool focused)
    {
        if (marker == null)
            return;

        if (!focused)
        {
            if (marker != hovered)
                return;
            hovered = null;
            SetNotes(stage, hint);
            return;
        }

        var encounter = marker.GetEncounter();
        if (encounter == null)
            return;

        hovered = marker;
        string state = marker.IsCompleted() ? "Cleared" : marker.IsUnlocked() ? "Travel" : "Ahead";
        string objective = encounter.victoryCondition switch
        {
            VictoryCondition.SurviveRounds => $"Survive {encounter.roundsToSurvive} rounds",
            VictoryCondition.ProtectObject => $"Defend for {encounter.roundsToSurvive} rounds",
            VictoryCondition.DefeatSpecificEnemy => "Hunt the boss",
            _ => "Defeat all enemies"
        };
        // Survival and defence notes already include the round count.
        SetNotes(
            $"<color=#{ColorUtility.ToHtmlStringRGB(accent)}>{state}   /   </color>{encounter.encounterName}",
            string.IsNullOrEmpty(encounter.description) ? objective : encounter.description);
    }

    private void SetNotes(string heading, string detail)
    {
        if (headingText != null)
            headingText.text = heading;
        if (detailText != null)
            detailText.text = detail;
    }

    // Styles one map node (the MapICON prefab): the waymark disc behind
    // it, see-through when locked, green when cleared, and the crown on
    // the boss. The prefab holds every part; nothing is created here.
    public static void StyleNode(LevelNode node, bool boss)
    {
        var background = node.Transform.Find("MapBG");
        var picture = node.Transform.Find("MapIconImage");
        if (background == null || picture == null ||
            !background.TryGetComponent(out Image disk) || !picture.TryGetComponent(out Image icon))
            return;
        bool active = node.IsUnlocked && !node.IsCompleted;
        if (RuntimeUI.Theme != null && RuntimeUI.Theme.waymark != null)
            disk.sprite = RuntimeUI.Theme.waymark;
        disk.rectTransform.localScale = Vector3.one * (active ? 1.14f : 0.91f);
        disk.rectTransform.anchoredPosition = new Vector2(0, 14f / node.Transform.localScale.x);
        disk.color = active ? Color.white : node.IsCompleted ? new Color32(145, 151, 114, 255) :
            new Color32(157, 145, 142, 128);
        disk.raycastTarget = true;
        icon.rectTransform.anchoredPosition = disk.rectTransform.anchoredPosition;
        icon.rectTransform.localScale = Vector3.one * (active ? 0.66f : 0.54f);
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.color = active || node.IsCompleted ? Color.white : new Color(0.86f, 0.77f, 0.72f, 0.82f);

        if (node.IsCompleted && RuntimeUI.Theme != null && RuntimeUI.Theme.cleared != null)
            icon.sprite = RuntimeUI.Theme.cleared;

        var crown = node.Transform.Find("Crown");
        if (crown != null)
            crown.gameObject.SetActive(boss);
    }
}
