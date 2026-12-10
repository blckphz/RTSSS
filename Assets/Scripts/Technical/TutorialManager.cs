using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A simple tutorial for the first map of a new run.
//
// 1. Entering the game: the game pauses and a welcome tip explains the
//    starting upgrade. The upgrade cards wait until it is closed.
// 2. The map: the game pauses and a tip explains the map.
// 3. The first fight: a tip asks the player to drag a unit onto the
//    board. This one does NOT pause, the player has to do it.
// 4. As soon as the first unit is dropped, the game freezes and the
//    remaining tips are shown one by one. "Finish" unfreezes it.
//
// While the game is paused a dark overlay blocks clicks on the game.
//
// It only runs when "Tutorial" is ticked in the main menu and a NEW
// run is started (not on Continue). Finishing or skipping it unticks
// the setting, so it does not come back every run; the player can
// tick it again in the main menu or the options.
//
// To change the texts, edit the constants below.
public class TutorialManager : MonoBehaviour
{
    // ============================================================
    // TEXTS
    // ============================================================

    private const string WelcomeTip =
        "Welcome! Every run starts with an upgrade. Hover the cards " +
        "to look at them, then click the one you want.";

    private const string MapTip =
        "This is the map. Pick one of the highlighted encounters " +
        "to start your first fight.";

    private const string PlaceUnitTip =
        "Your squad is in your hand at the bottom. Drag a card onto " +
        "a free tile to put that unit on the board.";

    private static readonly string[] AfterPlacementTips =
    {
        "Nice! The game is paused while you read. Click your hero " +
        "to select them. The highlighted tiles show where they can " +
        "walk. Click one to move there.",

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
    private static TutorialManager instance;

    // True while the tutorial wants the screen to itself: from the
    // moment it starts until the welcome tip is closed, and while a
    // pausing tip is open. The upgrade cards wait for this.
    public static bool IsBlocking =>
        instance != null &&
        (!instance.welcomeDone || instance.paused);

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
        instance = null;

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

        instance = tutorial;
    }

    // ============================================================
    // STATE
    // ============================================================

    private enum Step
    {
        WaitingForScene,
        Welcome,
        WaitingForMap,
        Map,
        WaitingForFight,
        PlaceUnit,
        AfterPlacement
    }

    // Safety net: never wait longer than this for the scene
    // transition before showing the welcome tip.
    private const float MaxTransitionWait = 3f;

    private GameStateManager gameStateManager;

    private GameObject blocker;
    private GameObject box;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI counterText;
    private TextMeshProUGUI nextLabel;

    private Step step = Step.WaitingForScene;
    private int afterPlacementIndex;
    private bool fightStarted;

    private bool welcomeDone;
    private bool paused;
    private float timeScaleBeforePause = 1f;
    private float sceneWaitTime;

    // ============================================================
    // BUILD
    // ============================================================

    private void Build()
    {
        // Above the game UI, below the options menu.
        RuntimeUI.CreateCanvas(gameObject, 4500);

        // Dark overlay that blocks clicks while the game is paused.
        Image blockerImage = RuntimeUI.CreatePanel(
            "Blocker",
            transform,
            Vector2.zero,
            Vector2.zero,
            new Color(0f, 0f, 0f, 0.55f));

        RuntimeUI.Stretch(blockerImage.rectTransform);
        blocker = blockerImage.gameObject;
        blocker.SetActive(false);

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

        CardUI.OnUnitPlaced += HandleUnitPlaced;
    }

    private void OnDestroy()
    {
        CardUI.OnUnitPlaced -= HandleUnitPlaced;

        // Never leave the game frozen.
        SetPaused(false);

        if (instance == this)
            instance = null;
    }

    // ============================================================
    // FLOW
    // ============================================================

    private void Update()
    {
        if (gameStateManager == null || box == null)
            return;

        // The pause menu sets the time scale back when it closes;
        // keep the game frozen while a pausing tip is open.
        if (paused && Time.timeScale != 0f)
            Time.timeScale = 0f;

        GameStateManager.GameState state = gameStateManager.CurrentState;

        switch (step)
        {
            case Step.WaitingForScene:

                // Wait until the scene transition has revealed the game.
                sceneWaitTime += Time.unscaledDeltaTime;

                if (TransitionManager.IsAnyTransitionPlaying() &&
                    sceneWaitTime < MaxTransitionWait)
                {
                    return;
                }

                // A run without a starting upgrade goes straight on.
                if (!IsStartingUpgradeOpen())
                {
                    welcomeDone = true;
                    step = Step.WaitingForMap;
                    return;
                }

                step = Step.Welcome;
                Show("Tutorial", WelcomeTip, "Got it", true);
                return;

            case Step.WaitingForMap:

                if (state == GameStateManager.GameState.Map &&
                    !IsStartingUpgradeOpen())
                {
                    step = Step.Map;
                    Show("Tutorial", MapTip, "Got it", true);
                }

                return;

            case Step.WaitingForFight:

                if (state == GameStateManager.GameState.PreparingEncounter ||
                    state == GameStateManager.GameState.Combat)
                {
                    fightStarted = true;
                    step = Step.PlaceUnit;
                    Show("Tutorial", PlaceUnitTip, "OK", false);
                }

                return;
        }

        // The first fight is over: so is the tutorial.
        if (fightStarted &&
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

    // CardUI: a unit was dragged onto the board.
    private void HandleUnitPlaced(GameObject unit)
    {
        if (step == Step.AfterPlacement)
            return;

        // Also covers a unit dropped before the drag tip appeared.
        if (step != Step.PlaceUnit && step != Step.WaitingForFight)
            return;

        fightStarted = true;
        step = Step.AfterPlacement;

        ShowAfterPlacementTip(0);
    }

    private void HandleNextPressed()
    {
        switch (step)
        {
            case Step.Welcome:
                welcomeDone = true;
                step = Step.WaitingForMap;
                Hide();
                return;

            case Step.Map:
                step = Step.WaitingForFight;
                Hide();
                return;

            case Step.PlaceUnit:
                // The tip goes away; dropping a unit still continues.
                Hide();
                return;

            case Step.AfterPlacement:

                if (afterPlacementIndex + 1 >= AfterPlacementTips.Length)
                {
                    Finish();
                    return;
                }

                ShowAfterPlacementTip(afterPlacementIndex + 1);
                return;
        }

        Hide();
    }

    private void ShowAfterPlacementTip(int index)
    {
        afterPlacementIndex = index;

        bool last = index == AfterPlacementTips.Length - 1;

        Show(
            "Tutorial  " + (index + 1) + " / " + AfterPlacementTips.Length,
            AfterPlacementTips[index],
            last ? "Finish" : "Next",
            true);
    }

    // ============================================================
    // SHOW / HIDE / PAUSE
    // ============================================================

    private void Show(
        string header,
        string body,
        string buttonLabel,
        bool pauseGame)
    {
        counterText.text = header;
        bodyText.text = body;

        if (nextLabel != null)
            nextLabel.text = buttonLabel;

        box.SetActive(true);
        blocker.SetActive(pauseGame);

        SetPaused(pauseGame);
    }

    private void Hide()
    {
        box.SetActive(false);
        blocker.SetActive(false);

        SetPaused(false);
    }

    private void SetPaused(bool pause)
    {
        if (pause == paused)
            return;

        paused = pause;

        if (pause)
        {
            // Keep the fast-speed setting for when the game resumes.
            timeScaleBeforePause =
                Time.timeScale > 0f ? Time.timeScale : 1f;

            Time.timeScale = 0f;
        }
        else
        {
            Time.timeScale = timeScaleBeforePause;
        }
    }

    // Ends the tutorial and unticks the setting, so the next run
    // starts without it.
    private void Finish()
    {
        Hide();

        welcomeDone = true;

        GameSettings.TutorialEnabled = false;
        GameSettings.Save();

        Destroy(gameObject);
    }
}
