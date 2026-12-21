using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class EncounterPanel
{
    private readonly TMP_Text area, title, caption, note;
    private readonly Image emblem;

    public static RectTransform Page(GameObject canvasObject, int order, Vector2 size)
    {
        var canvas = canvasObject.GetComponent<Canvas>();
        RuntimeUI.FitGameOverlay(canvas, order);
        foreach (Transform child in canvas.transform)
            child.gameObject.SetActive(false);

        var shade = RuntimeUI.CreatePanel("Shade", canvas.transform, Vector2.zero,
            Vector2.zero, new Color32(26, 13, 22, 185));
        RuntimeUI.Stretch(shade.rectTransform);
        return RuntimeUI.Frame("Page", canvas.transform, Vector2.zero, size, RuntimeUI.Theme.paper).rectTransform;
    }

    public EncounterPanel(GameObject canvas, Button button, string action, TMP_Text counter = null)
    {
        var page = Page(canvas, 120, new Vector2(854, 588));
        emblem = RuntimeUI.CreatePanel("Seal", page, new Vector2(0, 210),
            new Vector2(88, 65), Color.white);
        emblem.preserveAspect = true;
        emblem.raycastTarget = false;
        area = Line(page, 132, 28, RuntimeUI.Rust);
        title = Line(page, 56, 71, RuntimeUI.Ink);
        var rule = RuntimeUI.CreatePanel("Rule", page, new Vector2(0, 1),
            new Vector2(656, 2), new Color32(166, 86, 38, 156));
        rule.raycastTarget = false;
        if (counter != null)
        {
            counter.gameObject.SetActive(true);
            RuntimeUI.Place(counter.rectTransform, page, new Vector2(0, -49), new Vector2(755, 62));
            counter.font = RuntimeUI.Theme.font;
            counter.color = RuntimeUI.Ink;
            counter.fontSize = 34;
            counter.enableAutoSizing = false;
            counter.raycastTarget = false;
            counter.margin = Vector4.zero;
            counter.alignment = TextAlignmentOptions.Center;
        }
        caption = counter != null ? counter : Line(page, -49, 35, RuntimeUI.Ink);
        note = Line(page, -108, 30, RuntimeUI.Rust);
        RuntimeUI.StyleButton(button, page, action, new Vector2(0, -199), new Vector2(348, 92), true);
    }

    private static TMP_Text Line(Transform parent, float y, float size, Color ink)
    {
        var text = RuntimeUI.Label("", parent, new Vector2(0, y), new Vector2(736, size * 1.48f),
            size, ink, TextAlignmentOptions.Center);
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.73f;
        text.fontSizeMax = size;
        return text;
    }

    public void ShowBattle(LevelMapManager map, bool victory, bool beaconLost = false)
    {
        var node = map != null ? map.GetCurrentNode() : null;
        var world = map != null ? map.CurrentWorld : null;
        bool boss = world != null && node != null && world.boss == node.Encounter;
        area.text = world == null ? "" : $"WORLD {map.WorldIndex + 1}   /   {world.worldName}";
        title.text = node?.Encounter != null ? node.Encounter.encounterName : "Trial of Tiles";
        if (!victory)
        {
            emblem.sprite = node?.Encounter != null ? node.Encounter.mapNodeIcon : RuntimeUI.Theme.waymark;
            caption.text = beaconLost ? "The altar fell." : "Your party fell.";
            note.text = "Your journey ends here.";
            return;
        }

        emblem.sprite = boss ? RuntimeUI.Theme.crown : RuntimeUI.Theme.cleared;
        int kills = TalleyManager.Instance != null ? TalleyManager.Instance.GetEnemiesKilledThisMatch() : 0;
        caption.text = kills == 1 ? "Victory    /    1 foe defeated" : $"Victory    /    {kills} foes defeated";
        note.text = !boss ? "Choose a ring on the road ahead." :
            map.WorldIndex == LevelMapManager.WorldCount - 1
                ? "You cleared the third world."
                : "Rest, then claim an artifact in the next world.";
    }

    public void ShowFinal(string heading, string reward)
    {
        emblem.sprite = RuntimeUI.Theme.crown;
        area.text = "SALT COAST    /    BRIARFEN    /    BONE MARCH";
        title.text = heading;
        caption.text = "All three bosses defeated";
        note.text = reward;
    }
}