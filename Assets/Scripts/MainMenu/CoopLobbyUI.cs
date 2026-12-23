using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Multiplayer. Every piece is a GameObject in the scene; nothing is
// created at runtime.
//
//   CoopPanel     - Local / Online tabs in the class select
//   OnlineMenu    - Online is a flat screen of its own (this component is
//                   on its canvas): no camera zoom and no class select.
//                   The hero with its info and class arrows, and the lobby:
//     Choose      - step 1: host a game, or join one with a code
//     Lobby       - step 2: the code, both players, Leave
//     Status      - what is happening, or why Battle is locked
public class CoopLobbyUI : MonoBehaviour
{
    [Header("Mode")]
    [SerializeField] private Button soloButton;
    [SerializeField] private Button localButton;
    [SerializeField] private Button onlineButton;

    [Tooltip("The Co-op toggle the class picker listens to (player 2's hero). " +
             "Set on for Local and Online, off for Solo.")]
    [SerializeField] private Toggle coopToggle;

    [Tooltip("The tabs in the class select. Hidden in single player.")]
    [SerializeField] private GameObject coopPanel;

    [Tooltip("The menu camera: Local zooms to the class select, Online doesn't.")]
    [SerializeField] private CamMainMenu menuCamera;

    [Tooltip("The line under the tabs, shown while Local is picked.")]
    [SerializeField] private GameObject localHint;

    [Header("Online")]
    [Tooltip("The whole online screen. Shown only in Online mode.")]
    [SerializeField] private GameObject onlineRoot;

    [Tooltip("The online screen's own buttons: over to Local, and back to the main menu.")]
    [SerializeField] private Button toLocalButton;
    [SerializeField] private Button backButton;

    [Tooltip("The picked hero, large.")]
    [SerializeField] private Image heroImage;

    [Header("Online, step 1: host or join")]
    [SerializeField] private GameObject chooseRoot;
    [SerializeField] private Button hostButton;
    [SerializeField] private Button joinButton;
    [SerializeField] private TMP_InputField joinCodeInput;

    [Header("Online, step 2: the lobby")]
    [SerializeField] private GameObject lobbyRoot;
    [SerializeField] private TMP_Text codeText;
    [SerializeField] private Button copyButton;
    [SerializeField] private TMP_Text copyLabel;
    [SerializeField] private Button leaveButton;

    [Tooltip("The two player cards (player 1 = host, player 2).")]
    [SerializeField] private PlayerCard[] playerCards;

    [Header("Status")]
    [SerializeField] private TMP_Text statusText;

    [Header("Look")]
    [Tooltip("The picked mode's button is tinted with this.")]
    [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.45f, 1f);
    [SerializeField] private Color normalColor = Color.white;

    [System.Serializable]
    private class PlayerCard
    {
        public TMP_Text title;
        public TMP_Text className;
        public Image portrait;
    }

    private bool onlineMode;
    private squadsetter picker;
    private MainMenuClassSelector selector;

    private void OnEnable()
    {
        Hook(soloButton, PickSolo);
        Hook(localButton, PickLocal);
        Hook(onlineButton, PickOnline);
        Hook(hostButton, CoopSession.Host);
        Hook(joinButton, JoinPressed);
        Hook(leaveButton, CoopSession.LeaveOnline);
        Hook(copyButton, CopyCode);
        Hook(toLocalButton, PickLocal);
        Hook(backButton, BackPressed);

        CoopSession.OnStatusChanged += ShowStatus;

        picker = FindPicker();

        if (picker != null)
            picker.OnSlotsChanged += RefreshPlayers;

        onlineMode = CoopSession.IsOnline;
        Refresh();
    }

    private void OnDisable()
    {
        Unhook(soloButton, PickSolo);
        Unhook(localButton, PickLocal);
        Unhook(onlineButton, PickOnline);
        Unhook(hostButton, CoopSession.Host);
        Unhook(joinButton, JoinPressed);
        Unhook(leaveButton, CoopSession.LeaveOnline);
        Unhook(copyButton, CopyCode);
        Unhook(toLocalButton, PickLocal);
        Unhook(backButton, BackPressed);

        CoopSession.OnStatusChanged -= ShowStatus;

        if (picker != null)
            picker.OnSlotsChanged -= RefreshPlayers;
    }

    private static void Hook(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
            button.onClick.AddListener(action);
    }

    private static void Unhook(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
            button.onClick.RemoveListener(action);
    }

    // The main menu's Single Player / Multi Player buttons. Single player
    // zooms to the class select without the co-op tabs. Multi player opens
    // the flat online screen; Local is one click away there.
    public void ChooseSinglePlayer()
    {
        PickSolo();
        ShowCoopControls(false);
    }

    // Each mode has its own save; Continue shows that mode's run.
    private void UseSaveSlot(bool multiplayer)
    {
        GameSaverScript.UseSlot(multiplayer);

        if (Selector() != null)
            Selector().RefreshContinueButton();
    }

    public void ChooseMultiPlayer()
    {
        ShowCoopControls(true);

        // The camera isn't started for this one, so neither is its sound.
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayNewGame();

        PickOnline();
    }

    // Back to the main menu: this also leaves the online game.
    private void BackPressed()
    {
        PickSolo();
    }

    private void ShowCoopControls(bool show)
    {
        if (coopToggle != null)
            coopToggle.gameObject.SetActive(show);

        if (coopPanel != null)
            coopPanel.SetActive(show);
    }

    public void PickSolo()
    {
        UseSaveSlot(false);
        onlineMode = false;
        CoopSession.PlaySolo();
        SetCoop(false);
        ShowStatus("");
        Refresh();
    }

    public void PickLocal()
    {
        ShowCoopControls(true);

        UseSaveSlot(true);
        onlineMode = false;
        CoopSession.PlayLocal();
        SetCoop(true);
        ShowStatus("");
        Refresh();

        // From the online screen: zoom to the class select.
        if (menuCamera != null && !menuCamera.IsAtTarget)
            menuCamera.GoToTarget();
    }

    public void PickOnline()
    {
        // Already in an online game: keep its status.
        if (CoopSession.IsOnline || CoopSession.Connecting)
            return;

        UseSaveSlot(true);
        onlineMode = true;
        SetCoop(true);
        ShowStatus(CoopSession.HasTransport
            ? "Battle unlocks when both players are in."
            : "Online needs a network package (not installed yet).");
        Refresh();

        // From the class select: Back then leads to the main menu.
        if (menuCamera != null && menuCamera.IsAtTarget)
            menuCamera.GoBack();
    }

    private void JoinPressed()
    {
        CoopSession.Join(joinCodeInput != null ? joinCodeInput.text : "");
    }

    private void CopyCode()
    {
        GUIUtility.systemCopyBuffer = CoopSession.JoinCode;

        if (copyLabel != null)
            copyLabel.text = "Copied";
    }

    private void SetCoop(bool on)
    {
        if (coopToggle != null)
            coopToggle.isOn = on;
    }

    private void ShowStatus(string text)
    {
        if (statusText != null)
            statusText.text = text;

        // Online: the class bar edits this PC's own player.
        if (CoopSession.IsOnline)
        {
            SetCoop(true);

            if (picker != null)
                picker.EditPlayer(CoopSession.Current == CoopSession.Mode.OnlineClient ? 1 : 0);
        }

        Refresh();
    }

    private MainMenuClassSelector Selector()
    {
        if (selector == null)
            selector = FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);

        return selector;
    }

    private squadsetter FindPicker()
    {
        foreach (squadsetter setter in FindObjectsByType<squadsetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (setter.PlayerIndex == 0)
                return setter;
        }

        return null;
    }

    private void Refresh()
    {
        bool connected = CoopSession.IsOnline;
        bool online = onlineMode || connected;
        bool idle = !connected && !CoopSession.Connecting;

        Show(onlineRoot, online);
        Show(chooseRoot, !connected);
        Show(lobbyRoot, connected);

        if (leaveButton != null)
            leaveButton.interactable = connected;

        if (hostButton != null)
            hostButton.interactable = idle;

        if (joinButton != null)
            joinButton.interactable = idle;

        if (joinCodeInput != null)
            joinCodeInput.interactable = idle;

        if (codeText != null && codeText.text != CoopSession.JoinCode)
        {
            codeText.text = CoopSession.JoinCode;

            if (copyLabel != null)
                copyLabel.text = "Copy";
        }

        bool local = !online && coopToggle != null && coopToggle.isOn;

        Tint(soloButton, !online && !local);
        Tint(localButton, local);
        Show(localHint, local);
        Tint(onlineButton, online);

        // One hero on this PC, and Battle waits for player 2.
        if (Selector() != null)
            Selector().SetOnlineView(online);

        RefreshPlayers();
    }

    // The lobby's player cards: who is in, and the class they picked.
    private void RefreshPlayers()
    {
        if (picker == null)
            return;

        SquadSO picked = picker.GetSquad(picker.EditingPlayer);

        if (picked != null && picked.squadMembers != null && picked.squadMembers.Length > 0)
            SetPicture(heroImage, picked.squadMembers[0]);

        if (playerCards == null || !CoopSession.IsOnline)
            return;

        int mine = CoopSession.Current == CoopSession.Mode.OnlineClient ? 1 : 0;

        for (int i = 0; i < playerCards.Length && i < 2; i++)
        {
            PlayerCard card = playerCards[i];
            bool here = i == mine || CoopSession.PeerConnected;

            if (card.title != null)
                card.title.text = i == mine ? "You" : i == 0 ? "Host" : "Player 2";

            SquadSO squad = picker.GetSquad(i);
            CharacterSO hero = here && squad != null && squad.squadMembers != null && squad.squadMembers.Length > 0
                ? squad.squadMembers[0]
                : null;

            if (card.className != null)
                card.className.text = hero != null ? hero.characterName : here ? "" : "Waiting...";

            SetPicture(card.portrait, hero);
        }
    }

    private static void SetPicture(Image image, CharacterSO character)
    {
        if (image == null)
            return;

        image.enabled = character != null && character.icon != null;

        if (character != null)
            image.sprite = character.icon;
    }

    private static void Show(GameObject target, bool show)
    {
        if (target != null && target.activeSelf != show)
            target.SetActive(show);
    }

    private void Tint(Button button, bool selected)
    {
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.color = selected ? selectedColor : normalColor;
    }
}
