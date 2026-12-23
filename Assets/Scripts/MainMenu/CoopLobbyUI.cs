using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The New Game screen's co-op panel. Every piece is a GameObject in the
// scene (built once with Tools > Co-op > Build Co-op Panel); nothing is
// created at runtime.
//
//   Solo / Local / Online   - how to play
//   Host, Join + code box   - online only
//   Leave                   - leave the online game
//   Status                  - what is happening
public class CoopLobbyUI : MonoBehaviour
{
    [Header("Mode")]
    [SerializeField] private Button soloButton;
    [SerializeField] private Button localButton;
    [SerializeField] private Button onlineButton;

    [Tooltip("The Co-op toggle the class picker listens to (player 2's hero). " +
             "Set on for Local and Online, off for Solo.")]
    [SerializeField] private Toggle coopToggle;

    [Header("Online")]
    [Tooltip("Shown only in Online mode: Host, Join, the code box and Leave.")]
    [SerializeField] private GameObject onlineRoot;
    [SerializeField] private Button hostButton;
    [SerializeField] private Button joinButton;
    [SerializeField] private Button leaveButton;
    [SerializeField] private TMP_InputField joinCodeInput;

    [Header("Status")]
    [SerializeField] private TMP_Text statusText;

    [Header("Look")]
    [Tooltip("The picked mode's button is tinted with this.")]
    [SerializeField] private Color selectedColor = new Color(1f, 0.85f, 0.45f, 1f);
    [SerializeField] private Color normalColor = Color.white;

    private bool onlineMode;

    private void OnEnable()
    {
        Hook(soloButton, PickSolo);
        Hook(localButton, PickLocal);
        Hook(onlineButton, PickOnline);
        Hook(hostButton, CoopSession.Host);
        Hook(joinButton, JoinPressed);
        Hook(leaveButton, CoopSession.LeaveOnline);

        CoopSession.OnStatusChanged += ShowStatus;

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

        CoopSession.OnStatusChanged -= ShowStatus;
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
    // hides the co-op panel and toggle; multi player shows them, on Local
    // (Online is one click away in the panel).
    public void ChooseSinglePlayer()
    {
        PickSolo();
        ShowCoopControls(false);
    }

    // Each mode has its own save; Continue shows that mode's run.
    private static void UseSaveSlot(bool multiplayer)
    {
        GameSaverScript.UseSlot(multiplayer);

        MainMenuClassSelector selector = FindFirstObjectByType<MainMenuClassSelector>(FindObjectsInactive.Include);

        if (selector != null)
            selector.RefreshContinueButton();
    }

    public void ChooseMultiPlayer()
    {
        ShowCoopControls(true);

        if (!CoopSession.IsOnline)
            PickLocal();
    }

    private void ShowCoopControls(bool show)
    {
        if (coopToggle != null)
            coopToggle.gameObject.SetActive(show);

        gameObject.SetActive(show);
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
        UseSaveSlot(true);
        onlineMode = false;
        CoopSession.PlayLocal();
        SetCoop(true);
        ShowStatus("Two players on this PC. Click a hero to pick its class.");
        Refresh();
    }

    public void PickOnline()
    {
        UseSaveSlot(true);
        onlineMode = true;
        SetCoop(true);
        ShowStatus(CoopSession.HasTransport
            ? "Host a game or join one with a code."
            : "Online needs a network package (not installed yet).");
        Refresh();
    }

    private void JoinPressed()
    {
        CoopSession.Join(joinCodeInput != null ? joinCodeInput.text : "");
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

            squadsetter picker = FindPicker();

            if (picker != null)
                picker.EditPlayer(CoopSession.Current == CoopSession.Mode.OnlineClient ? 1 : 0);
        }

        Refresh();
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
        bool online = onlineMode || CoopSession.IsOnline;

        if (onlineRoot != null)
            onlineRoot.SetActive(online);

        if (leaveButton != null)
            leaveButton.interactable = CoopSession.IsOnline;

        if (hostButton != null)
            hostButton.interactable = !CoopSession.IsOnline;

        if (joinButton != null)
            joinButton.interactable = !CoopSession.IsOnline;

        bool local = !online && coopToggle != null && coopToggle.isOn;

        Tint(soloButton, !online && !local);
        Tint(localButton, local);
        Tint(onlineButton, online);
    }

    private void Tint(Button button, bool selected)
    {
        if (button != null && button.targetGraphic != null)
            button.targetGraphic.color = selected ? selectedColor : normalColor;
    }
}