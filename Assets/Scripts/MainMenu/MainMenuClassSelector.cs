using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuClassSelector : MonoBehaviour
{
    [Header("Selected Squad")]
    public SquadSO selectedSquad;
    public TransitionManager transitionmanager;

    [Header("UI")]
    public GameObject squadSelectionCanvas;

    [Header("Continue")]
    [Tooltip(
        "Optional. Drag the Continue button here: it is shown only " +
        "while a saved run exists, and its click is hooked up " +
        "automatically.")]
    [SerializeField] private Button continueButton;

    [Tooltip("Optional. The online menu's own Continue button (same rules).")]
    [SerializeField] private Button onlineContinueButton;

    [Header("Load Game")]
    [Tooltip(
        "Optional. The main menu's Load Game button: loads the run " +
        "played last (single player or multiplayer). Greyed out while " +
        "there is no save. Its click is hooked up automatically.")]
    [SerializeField] private Button loadGameButton;

    [Tooltip("Optional. Plays the scene transition for Load Game, like Battle. Empty = loads right away.")]
    [SerializeField] private Animator loadGameTransition;

    [SerializeField] private string gameSceneName = "GameScene";

    [Tooltip("Optional. Gives the companion's name and the picked loadout to the new run.")]
    [SerializeField] private squadsetter squadPicker;

    [Header("Local Co-op")]
    [Tooltip("Optional. The New Game screen's Co-op toggle.")]
    [SerializeField] private Toggle coopToggle;

    [Tooltip("Shown while the Co-op toggle is on: the two player slots.")]
    [SerializeField] private GameObject coopPickerRoot;

    [Tooltip("Shown while the Co-op toggle is on: player 2's hero and pet in the world.")]
    [SerializeField] private GameObject coopWorldRoot;

    [Header("Online")]
    [Tooltip("The Battle buttons: locked online until player 2 has joined, and for the joining player.")]
    [SerializeField] private Button[] battleButtons;

    // The Online layout is up (picked, hosting or joined).
    private bool onlineView;

    public bool CoopSelected => coopToggle != null && coopToggle.isOn;

    private bool continuing;

    // Online: the seed the host picked (0 = pick one now).
    private int pendingSeed;

    private void Start()
    {
        if (continueButton != null)
            continueButton.onClick.AddListener(OnContinueClicked);

        if (onlineContinueButton != null)
            onlineContinueButton.onClick.AddListener(OnContinueClicked);

        if (loadGameButton != null)
            loadGameButton.onClick.AddListener(OnLoadGameClicked);

        if (coopToggle != null)
        {
            coopToggle.onValueChanged.AddListener(OnCoopToggled);
            OnCoopToggled(coopToggle.isOn);
        }

        CoopNet.MenuMessage += OnMenuMessage;
        CoopSession.OnPeerChanged += OnPeerChanged;

        if (squadPicker == null)
            squadPicker = FindPlayerOnePicker();

        if (squadPicker != null)
            squadPicker.OnPickChanged += OnPickChanged;

        RefreshContinueButton();
    }

    private void OnDestroy()
    {
        if (continueButton != null)
            continueButton.onClick.RemoveListener(OnContinueClicked);

        if (onlineContinueButton != null)
            onlineContinueButton.onClick.RemoveListener(OnContinueClicked);

        if (loadGameButton != null)
            loadGameButton.onClick.RemoveListener(OnLoadGameClicked);

        if (coopToggle != null)
            coopToggle.onValueChanged.RemoveListener(OnCoopToggled);

        CoopNet.MenuMessage -= OnMenuMessage;
        CoopSession.OnPeerChanged -= OnPeerChanged;

        if (squadPicker != null)
            squadPicker.OnPickChanged -= OnPickChanged;
    }

    // ------------------------------------------------------------
    // Online: class picks and the start travel between the two PCs.

    // This PC's own player changed their pick: tell the other PC.
    private void OnPickChanged(int player)
    {
        if (!CoopSession.IsOnline || !LocalPlayers.CanControl(player) || squadPicker == null)
            return;

        SquadSO squad = squadPicker.GetSquad(player);

        if (squad == null)
            return;

        CoopNet.SendMenu("pick", player.ToString(), squad.squadId,
            squadPicker.GetPetName(player), squadPicker.GetAlternate(player) ? "1" : "0");
    }

    // The other PC just came in: it hasn't seen this PC's pick yet.
    private void OnPeerChanged(bool connected)
    {
        if (!connected)
            return;

        for (int player = 0; player < 2; player++)
            OnPickChanged(player);
    }

    private void OnMenuMessage(string[] parts)
    {
        if (parts.Length == 0 || squadPicker == null)
            return;

        switch (parts[0])
        {
            // pick|player|squadId|pet|alternate
            case "pick" when parts.Length >= 5:
            {
                SquadSO squad = GameSession.FindSquad(parts[2]);
                int.TryParse(parts[1], out int player);

                if (squad != null && !LocalPlayers.CanControl(player))
                    squadPicker.SetPick(player, squad, parts[3], parts[4] == "1");

                break;
            }

            // start|seed|p1 squad|p1 pet|p1 alt|p2 squad|p2 pet|p2 alt
            case "start" when parts.Length >= 8 && !CoopNet.IsHost:
            {
                SquadSO p1 = GameSession.FindSquad(parts[2]);
                SquadSO p2 = GameSession.FindSquad(parts[5]);

                if (p1 != null)
                    squadPicker.SetPick(0, p1, parts[3], parts[4] == "1");

                if (p2 != null)
                    squadPicker.SetPick(1, p2, parts[6], parts[7] == "1");

                int.TryParse(parts[1], out pendingSeed);

                if (p1 != null && selectedSquad == null)
                    selectedSquad = p1;

                if (coopToggle != null)
                    coopToggle.isOn = true;

                startFromHost = true;
                StartGamePressed();
                startFromHost = false;
                break;
            }
        }
    }

    private bool startFromHost;

    // Online: one hero on this PC (the other player is on theirs), and
    // Battle and Continue wait for player 2. Called by CoopLobbyUI
    // whenever the mode or the connection changes.
    public void SetOnlineView(bool online)
    {
        onlineView = online;

        if (squadPicker == null)
            squadPicker = FindPlayerOnePicker();

        if (squadPicker != null)
            squadPicker.SetOnlineView(online);

        ShowPlayerTwo(CoopSelected);

        bool canStart = !online || CoopSession.CanStartOnline;

        if (battleButtons != null)
        {
            foreach (Button button in battleButtons)
            {
                if (button != null)
                    button.interactable = canStart;
            }
        }

        if (continueButton != null)
            continueButton.interactable = canStart;

        if (onlineContinueButton != null)
            onlineContinueButton.interactable = canStart;
    }

    private void OnCoopToggled(bool on)
    {
        if (squadPicker == null)
            squadPicker = FindPlayerOnePicker();

        if (squadPicker != null)
            squadPicker.SetCoop(on);

        ShowPlayerTwo(on);
    }

    // Player 2's hero is only here when both play on this PC.
    private void ShowPlayerTwo(bool on)
    {
        on &= !onlineView;

        if (coopPickerRoot != null)
            coopPickerRoot.SetActive(on);

        if (coopWorldRoot != null)
            coopWorldRoot.SetActive(on);
    }

    // Player 1's picker (the one that is not player 2's).
    private squadsetter FindPlayerOnePicker()
    {
        foreach (squadsetter picker in FindObjectsByType<squadsetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (picker.PlayerIndex == 0)
                return picker;
        }

        return null;
    }

    public void OnPlayClicked()
    {
        if (squadSelectionCanvas != null)
        {
            squadSelectionCanvas.SetActive(true);
        }
    }

    public bool HasContinuableSave()
    {
        return GameSaverScript.Instance != null &&
               GameSaverScript.Instance.HasContinuableSave();
    }

    public void RefreshContinueButton()
    {
        if (continueButton != null)
            continueButton.gameObject.SetActive(HasContinuableSave());

        if (onlineContinueButton != null)
            onlineContinueButton.gameObject.SetActive(HasContinuableSave());

        if (loadGameButton != null)
            loadGameButton.interactable = GameSaverScript.Instance != null &&
                                          GameSaverScript.Instance.FindLatestSave(out _);
    }

    // Main menu: straight into the run played last, whichever save it is in.
    public void OnLoadGameClicked()
    {
        if (continuing || GameSession.Instance == null || GameSaverScript.Instance == null)
            return;

        // Still in an online game: the shared run, with Continue's checks
        // (host only, player 2 connected).
        if (CoopSession.IsOnline)
        {
            GameSaverScript.UseSlot(true);
            OnContinueClicked();
            return;
        }

        if (!GameSaverScript.Instance.FindLatestSave(out bool multiplayer))
        {
            RefreshContinueButton();
            return;
        }

        GameSaverScript.UseSlot(multiplayer);

        if (multiplayer)
            CoopSession.PlayLocal();
        else
            CoopSession.PlaySolo();

        if (loadGameTransition == null)
        {
            OnContinueClicked();
            return;
        }

        // The transition loads the game scene itself (TransitionManager.MoveScene).
        continuing = true;
        GameSession.Instance.BeginLoadingSavedRun();
        loadGameTransition.Play("Transition");
    }

    public void OnContinueClicked()
    {
        // The click can arrive twice if the button is also wired in
        // the Inspector.
        if (continuing)
            return;

        if (GameSession.Instance == null)
        {
            return;
        }

        if (!HasContinuableSave())
        {
            RefreshContinueButton();
            return;
        }

        // Online: each PC has its own save, so a saved run can't be shared
        // yet. Start a new run together instead.
        // Online: the host continues its saved co-op run and sends it to
        // the other PC, which loads it too.
        if (CoopSession.IsOnline)
        {
            if (!CoopNet.IsHost)
            {
                CoopSession.Notify("The host continues the run.");
                return;
            }

            if (!CoopSession.PeerConnected)
            {
                CoopSession.Notify("Wait for player 2 to join before continuing.");
                return;
            }

            if (!CoopNet.SendSavedRun(GameSaverScript.Instance.LoadGame()))
            {
                CoopSession.Notify("This save is a solo run. Start a new run together instead.");
                return;
            }
        }

        continuing = true;

        // The game scene loads the map, squad, upgrades and health
        // from the save instead of generating a new run.
        GameSession.Instance.BeginLoadingSavedRun();

        LoadGameScene();
    }

    public void OnClassIconClicked(SquadSO clickedSquad)
    {
        if (clickedSquad == null)
        {
            return;
        }

        selectedSquad = clickedSquad;
    }

    // The Battle button's transition loads the game scene itself; it
    // asks for the run setup (classes, co-op, seed) first.
    public bool RunPrepared { get; private set; }

    public void StartGamePressed()
    {
        if (PrepareRun())
            LoadGameScene();
    }

    public bool PrepareRun()
    {
        if (RunPrepared)
            return true;

        if (selectedSquad == null)
        {
            return false;
        }

        if (GameSession.Instance == null)
        {
            return false;
        }

        if (squadPicker == null)
            squadPicker = FindPlayerOnePicker();

        // Online: the host starts the run for both PCs.
        if (CoopSession.IsOnline && !CoopNet.IsHost && !startFromHost)
        {
            Debug.Log("Online co-op: the host starts the run.");
            return false;
        }

        if (CoopSession.IsOnline && CoopNet.IsHost && squadPicker != null)
        {
            pendingSeed = GameRandom.NewSeed();

            if (pendingSeed == 0)
                pendingSeed = 1;

            SquadSO hostSquad = squadPicker.GetSquad(0);
            SquadSO guestSquad = squadPicker.GetSquad(1);

            CoopNet.SendMenu("start", pendingSeed.ToString(),
                hostSquad != null ? hostSquad.squadId : "", squadPicker.GetPetName(0), squadPicker.GetAlternate(0) ? "1" : "0",
                guestSquad != null ? guestSquad.squadId : "", squadPicker.GetPetName(1), squadPicker.GetAlternate(1) ? "1" : "0");
        }

        SquadSO playerOne = squadPicker != null && squadPicker.GetSquad(0) != null
            ? squadPicker.GetSquad(0)
            : selectedSquad;

        GameSession.Instance.SetSelectedSquad(
            playerOne,
            squadPicker != null ? squadPicker.GetPetName(0) : null,
            squadPicker != null && squadPicker.GetAlternate(0));

        // Local co-op: player 2's pick from the same picker (their slot).
        if (CoopSelected && squadPicker != null && squadPicker.GetSquad(1) != null)
            GameSession.Instance.SetCoopSquad(squadPicker.GetSquad(1), squadPicker.GetPetName(1), squadPicker.GetAlternate(1));
        else
            GameSession.Instance.ClearCoop();

        // Gameplay dice for this run. Online the host's seed is used on
        // both PCs (CoopNet passes it in).
        GameRandom.InitState(pendingSeed != 0 ? pendingSeed : GameRandom.NewSeed());
        pendingSeed = 0;

        // Single player and multiplayer keep separate saves.
        GameSaverScript.UseSlot(CoopSelected || CoopSession.IsOnline);

        // The new run writes its own save once the starting upgrade
        // is picked. Until then an old save must not be continuable.
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        // Health and ability charges survive scene loads, so they
        // have to be cleared by hand.
        if (PlayerDataManager.Instance != null)
            PlayerDataManager.Instance.ResetForNewRun();

        if (UpdateManager.Instance != null)
            UpdateManager.Instance.BeginNewRun();

        RunPrepared = true;
        return true;
    }

    private void LoadGameScene()
    {
        if (transitionmanager != null)
        {
            transitionmanager.MoveScene();
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(gameSceneName);
    }
}
