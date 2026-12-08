using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A very simple tutorial for the first map of a new run.
//
// It is a text box at the top of the screen: one tip on the map, then
// a few tips in the first fight. The box does not block the game, so
// the player can try each thing and press Next when ready.
//
// It only runs when "Tutorial" is ticked in the main menu and a NEW
// run is started (not on Continue). Finishing or skipping it unticks
// the setting, so it does not come back every run; the player can
// tick it again in the main menu or the options.
//
// To change the texts, edit MapTip and CombatTips below.
public class TutorialManager : MonoBehaviour
{
    // ============================================================
    // TEXTS
    // ============================================================

    private const string MapTip =
        "This is the map. Pick one of the highlighted encounters " +
        "to start your first fight.";

    private static readonly string[] CombatTips =
    {
        "Your squad is in your hand at the bottom. Drag a card onto " +
        "a free tile to put that unit on the board.",

        "Click your hero to select them. The highlighted tiles show " +
        "where they can walk. Click one to move there.",

        "With your hero selected, pick an ability from the panel " +
        "(or press its number key), then click a target in range.",

        "Done with your turn? Press Next Round. Your companions act " +
        "on their own, then the enemies move and attack.",

        "Last tip: standing in a bush hides you from enemies. " +
        "Press Esc to pause and open the options. Good luck!"
    };

    // ============================================================
    // STARTING IT
    // ============================================================

    private static bool pendingForNewRun;

    // Call when a new run starts. The tutorial then begins in the
    // game scene, if the setting is on.
    public static void RequestForNewRun()
    {
        pendingForNewRun = GameSettings.TutorialEnabled;
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        pendingForNewRun = false;

        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!pendingForNewRun)
            return;

        // Only the game scene has a GameStateManager.
        GameStateManager stateManager =
            FindFirstObjectByType<GameStateManager>();

        if (stateManager == null)
            return;

        pendingForNewRun = false;

        GameObject root = new GameObject("TutorialManager");

        TutorialManager tutorial = root.AddComponent<TutorialManager>();
        tutorial.gameStateManager = stateManager;
        tutorial.Build();
    }

    // ============================================================
    // STATE
    // ============================================================

    private GameStateManager gameStateManager;

    private GameObject box;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI counterText;
    private TextMeshProUGUI nextLabel;

    private bool mapTipShown;
    private bool combatStarted;
    private bool showingMapTip;
    private int combatStep = -1;

    // ============================================================
    // BUILD
    // ============================================================

    private void Build()
    {
        // Above the game UI, below the options menu.
        RuntimeUI.CreateCanvas(gameObject, 4500);

        Image background = RuntimeUI.CreatePanel(
            "TutorialBox",
            transform,
            new Vector2(0f, -30f),
            new Vector2(1040f, 210f),
            RuntimeUI.PanelColor);

        RuntimeUI.Anchor(background.rectTransform, new Vector2(0.5f, 1f));

        box = background.gameObject;

        counterText = RuntimeUI.CreateText(
            "Counter",
            box.transform,
            "Tutorial",
            24f,
            new Vector2(0f, 78f),
            new Vector2(980f, 34f),
            TextAlignmentOptions.Left);

        counterText.color = RuntimeUI.AccentColor;

        bodyText = RuntimeUI.CreateText(
            "Body",
            box.transform,
            "",
            30f,
            new Vector2(0f, 14f),
            new Vector2(980f, 96f),
            TextAlignmentOptions.Left);

        Button skipButton = RuntimeUI.CreateButton(
            "SkipButton",
            box.transform,
            "Skip tutorial",
            new Vector2(-380f, -68f),
            new Vector2(220f, 50f),
            RuntimeUI.ControlColor,
            Color.white);

        skipButton.onClick.AddListener(Finish);

        Button nextButton = RuntimeUI.CreateButton(
            "NextButton",
            box.transform,
            "Next",
            new Vector2(400f, -68f),
            new Vector2(180f, 50f),
            RuntimeUI.AccentColor,
            Color.black);

        nextButton.onClick.AddListener(HandleNextPressed);

        nextLabel = nextButton.GetComponentInChildren<TextMeshProUGUI>();

        box.SetActive(false);
    }

    // ============================================================
    // FLOW
    // ============================================================

    private void Update()
    {
        if (gameStateManager == null || box == null)
            return;

        GameStateManager.GameState state = gameStateManager.CurrentState;

        // Map tip: once, after the starting artifact has been picked.
        if (!mapTipShown &&
            !combatStarted &&
            state == GameStateManager.GameState.Map &&
            !IsStartingUpgradeOpen())
        {
            mapTipShown = true;
            showingMapTip = true;

            Show("Tutorial", MapTip, "Got it");
            return;
        }

        // First fight: the combat tips, one after the other.
        if (!combatStarted &&
            state == GameStateManager.GameState.Combat)
        {
            combatStarted = true;
            showingMapTip = false;

            ShowCombatStep(0);
            return;
        }

        // The first fight is over: so is the tutorial.
        if (combatStarted &&
            state != GameStateManager.GameState.Combat &&
            state != GameStateManager.GameState.PreparingEncounter)
        {
            Finish();
        }
    }

    private static bool IsStartingUpgradeOpen()
    {
        return GameSession.Instance != null &&
               GameSession.Instance.StartingUpgradePending;
    }

    private void HandleNextPressed()
    {
        if (showingMapTip)
        {
            // The combat tips follow when the fight starts.
            showingMapTip = false;
            box.SetActive(false);
            return;
        }

        if (combatStep + 1 >= CombatTips.Length)
        {
            Finish();
            return;
        }

        ShowCombatStep(combatStep + 1);
    }

    private void ShowCombatStep(int step)
    {
        combatStep = step;

        bool last = step == CombatTips.Length - 1;

        Show(
            "Tutorial  " + (step + 1) + " / " + CombatTips.Length,
            CombatTips[step],
            last ? "Finish" : "Next");
    }

    private void Show(string header, string body, string buttonLabel)
    {
        counterText.text = header;
        bodyText.text = body;

        if (nextLabel != null)
            nextLabel.text = buttonLabel;

        box.SetActive(true);
    }

    // Ends the tutorial and unticks the setting, so the next run
    // starts without it.
    private void Finish()
    {
        GameSettings.TutorialEnabled = false;
        GameSettings.Save();

        Destroy(gameObject);
    }
}
