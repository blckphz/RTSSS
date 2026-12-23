using UnityEngine;
using TMPro;
using System.Collections;
using UnityEngine.TextCore.Text;

public class squadsetter : MonoBehaviour
{
    [Header("World Objects")]
    public GameObject PlayerWorld;
    public GameObject PetWorld;

    [Header("References")]
    public MainMenuClassSelector mmcs;

    [Tooltip("Leave at 0. (1 was for a separate player 2 picker; co-op now uses " +
             "this one picker with player slots, see Co-op below.)")]
    [SerializeField, Range(0, 1)] private int playerIndex = 0;

    public int PlayerIndex => playerIndex;

    [Header("Co-op (player slots)")]
    [Tooltip("Player 2's hero and pet in the world: show player 2's pick.")]
    [SerializeField] private GameObject player2World;
    [SerializeField] private GameObject player2PetWorld;

    [Tooltip("Optional. The two slot buttons' labels (player 1, player 2): " +
             "show each player's class, the one being edited is marked.")]
    [SerializeField] private TMP_Text[] playerSlotLabels;

    // Local co-op: which player the class bar and pet name box edit.
    // Each player keeps their own class, pet names and loadout.
    private int editingPlayer;
    private bool coop;
    private readonly int[] playerSquadIndex = new int[2];
    private readonly string[][,] petNamesByPlayer = new string[2][,];
    private readonly bool[][] alternativeByPlayer = new bool[2][];

    // Online: the other player is on the other PC, so there is one hero here
    // (player 1's spot) and it shows this PC's own pick, host or guest.
    private bool onlineView;

    // Something the player slots show changed (classes, who is edited).
    public event System.Action OnSlotsChanged;

    public int EditingPlayer => editingPlayer;
    public GameObject Player2World => player2World;

    [Header("Squads")]
    public SquadSO selectedSquad;
    public SquadSO[] availablesquads;

    [Header("Character UI")]
    public TMP_Text characterNameText;

    [Header("Pet Name Input")]
    [SerializeField] private TMP_InputField petNameInputField;

    [Header("Juice / Animation")]
    [SerializeField] private Transform popTargetTransform;
    [SerializeField] private float popScaleMultiplier = 1.15f;
    [SerializeField] private float popDuration = 0.15f;

    [Header("Field Notes")]
    [SerializeField] private CharEquipmentManager equipment;

    [Tooltip("Shakes a little when the class or loadout changes. Empty = found in the scene.")]
    [SerializeField] private FieldNotesPanel fieldNotesPanel;

    [Header("Online menu")]
    [Tooltip("The online menu's own class page, name box and page juice.")]
    [SerializeField] private CharEquipmentManager onlineEquipment;
    [SerializeField] private TMP_InputField onlinePetNameInput;
    [SerializeField] private FieldNotesPanel onlineNotesPanel;

    private int currentSquadIndex
    {
        get => playerSquadIndex[editingPlayer];
        set => playerSquadIndex[editingPlayer] = value;
    }

    // Per squad: the names typed for its companion (normal, alternate)
    // and whether the alternate loadout is picked. Kept in this menu
    // only: the CharacterSO assets are shared by every run. One set per
    // player (co-op).
    private string[,] petNames => petNamesByPlayer[editingPlayer];
    private bool[] alternative => alternativeByPlayer[editingPlayer];

    public bool AlternateLoadout => alternative != null && alternative[currentSquadIndex];
    private int PetSlot => AlternateLoadout && selectedSquad != null && selectedSquad.alternateCompanion != null ? 1 : 0;

    // The pet name box in use: the online menu has its own page.
    private TMP_InputField PetInput => onlineView && onlinePetNameInput != null
        ? onlinePetNameInput
        : petNameInputField;

    public string PetName => PetInput != null
        ? PetInput.text
        : null;

    // The field notes' switch button: normal or unlocked loadout.
    public void ToggleLoadout()
    {
        if (selectedSquad == null || !selectedSquad.IsUnlocked)
            return;

        RememberPetName();
        alternative[currentSquadIndex] = !AlternateLoadout;
        RefreshGrid();
        TriggerPopEffect();
    }

    private void RememberPetName()
    {
        if (PetInput != null && petNames != null)
            petNames[currentSquadIndex, PetSlot] = PetInput.text;
    }

    private SpriteRenderer playerSpriteRenderer;
    private SpriteRenderer petspriterenderer;
    private SpriteRenderer player2SpriteRenderer;
    private SpriteRenderer player2PetRenderer;

    // ---------------------------------------------------------------
    // Local co-op: player slots

    // The slot buttons call these (or EditPlayer with 0 / 1).
    public void EditPlayerOne() => EditPlayer(0);
    public void EditPlayerTwo() => EditPlayer(1);

    // The class bar and pet name box now edit this player's pick.
    public void EditPlayer(int player)
    {
        player = coop ? Mathf.Clamp(player, 0, 1) : 0;

        // Online: only this PC's own player.
        if (!LocalPlayers.CanControl(player))
            return;

        if (player == editingPlayer || petNamesByPlayer[0] == null)
        {
            RefreshSlotLabels();
            return;
        }

        RememberPetName();

        // Hosted or joined: the hero picked so far stays the pick.
        if (onlineView)
            CopyPick(editingPlayer, player);

        editingPlayer = player;

        RefreshGrid();
        RefreshSlotLabels();
        PlaySwitchJuice(player == 0 ? -1 : 1);
        TriggerPopEffect();

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCharacterNext();
    }

    private void CopyPick(int from, int to)
    {
        playerSquadIndex[to] = playerSquadIndex[from];
        petNamesByPlayer[to] = (string[,])petNamesByPlayer[from].Clone();
        alternativeByPlayer[to] = (bool[])alternativeByPlayer[from].Clone();
    }

    // Online layout on or off (CoopLobbyUI).
    public void SetOnlineView(bool on)
    {
        if (onlineView == on)
            return;

        // The name typed so far, from the page that is closing.
        if (petNamesByPlayer[0] != null)
            RememberPetName();

        onlineView = on;

        if (petNamesByPlayer[0] == null)
            return;

        // Left an online game as player 2: back to editing player 1.
        if (!on && editingPlayer != 0)
        {
            CopyPick(editingPlayer, 0);
            editingPlayer = 0;
        }

        RefreshGrid();
        RefreshPlayerTwoWorld();
    }

    // Co-op toggle: off goes back to editing player 1.
    public void SetCoop(bool on)
    {
        coop = on;

        if (!on && editingPlayer != 0 && petNamesByPlayer[0] != null)
        {
            RememberPetName();
            editingPlayer = 0;
            RefreshGrid();
        }

        RefreshPlayerTwoWorld();
        RefreshSlotLabels();
    }

    public SquadSO GetSquad(int player)
    {
        if (availablesquads == null || availablesquads.Length == 0)
            return selectedSquad;

        return availablesquads[Mathf.Clamp(playerSquadIndex[Mathf.Clamp(player, 0, 1)], 0, availablesquads.Length - 1)];
    }

    public string GetPetName(int player)
    {
        player = Mathf.Clamp(player, 0, 1);

        if (player == editingPlayer)
            return PetName;

        string[,] names = petNamesByPlayer[player];
        SquadSO squad = GetSquad(player);

        if (names == null || squad == null)
            return null;

        int slot = GetAlternate(player) && squad.alternateCompanion != null ? 1 : 0;
        string typed = names[playerSquadIndex[player], slot];
        CharacterSO pet = squad.Companion(GetAlternate(player));

        return typed ?? (pet != null ? pet.characterName : null);
    }

    public bool GetAlternate(int player)
    {
        bool[] alt = alternativeByPlayer[Mathf.Clamp(player, 0, 1)];
        return alt != null && alt[playerSquadIndex[Mathf.Clamp(player, 0, 1)]];
    }

    // Player 2's hero and pet in the world show player 2's pick.
    private void RefreshPlayerTwoWorld()
    {
        if (player2World != null && player2SpriteRenderer == null)
            player2SpriteRenderer = player2World.GetComponent<SpriteRenderer>();

        if (player2PetWorld != null && player2PetRenderer == null)
            player2PetRenderer = player2PetWorld.GetComponent<SpriteRenderer>();

        SquadSO squad = GetSquad(1);

        if (squad == null || squad.squadMembers == null || squad.squadMembers.Length < 2)
            return;

        if (player2SpriteRenderer != null && squad.squadMembers[0] != null)
            player2SpriteRenderer.sprite = squad.squadMembers[0].icon;

        CharacterSO pet = squad.Companion(GetAlternate(1));

        if (player2PetRenderer != null && pet != null)
            player2PetRenderer.sprite = pet.icon;
    }

    private void RefreshSlotLabels()
    {
        OnSlotsChanged?.Invoke();

        if (playerSlotLabels == null)
            return;

        for (int i = 0; i < playerSlotLabels.Length && i < 2; i++)
        {
            if (playerSlotLabels[i] == null)
                continue;

            SquadSO squad = GetSquad(i);
            string className = squad != null && squad.squadMembers != null && squad.squadMembers.Length > 0 && squad.squadMembers[0] != null
                ? squad.squadMembers[0].characterName
                : "?";

            string text = $"P{i + 1}: {className}";
            playerSlotLabels[i].text = i == editingPlayer ? $"> {text} <" : text;
        }
    }

    private Vector3 originalContainerScale = Vector3.one;

    private Coroutine popCoroutine;

    private void Start()
    {
        if (PlayerWorld != null)
        {
            playerSpriteRenderer =
                PlayerWorld.GetComponent<SpriteRenderer>();
        }

        if (PetWorld != null)
        {
            petspriterenderer =
                PetWorld.GetComponent<SpriteRenderer>();
        }

        if (popTargetTransform != null)
        {
            originalContainerScale =
                popTargetTransform.localScale;
        }

        SetUpPetInput(petNameInputField);
        SetUpPetInput(onlinePetNameInput);

        // Player 2's picker only uses field notes it is given: the scene's
        // one belongs to player 1.
        if (equipment == null && playerIndex == 0)
            equipment = FindFirstObjectByType<CharEquipmentManager>();

        if (fieldNotesPanel == null && playerIndex == 0)
            fieldNotesPanel = FindFirstObjectByType<FieldNotesPanel>(FindObjectsInactive.Include);

        GameSession.RegisterSquads(availablesquads);

        // Juice for the arrows, the class bar and the name on a switch.
        ClassSwitchJuice.SetupFor(this);
        ClassSwitchLetters.For(characterNameText);

        if (availablesquads != null &&
            availablesquads.Length > 0)
        {
            for (int p = 0; p < 2; p++)
            {
                petNamesByPlayer[p] = new string[availablesquads.Length, 2];
                alternativeByPlayer[p] = new bool[availablesquads.Length];
                playerSquadIndex[p] = 0;
            }

            // Back from an online run as player 2: still player 2.
            editingPlayer = LocalPlayers.CanControl(0) ? 0 : 1;
            RefreshGrid();
            RefreshPlayerTwoWorld();
            RefreshSlotLabels();
        }
    }

    private void SetUpPetInput(TMP_InputField input)
    {
        if (input == null)
            return;

        input.characterLimit = GameSession.PetNameLimit;
        input.richText = false;
        input.onEndEdit.AddListener(_ => OnPickChanged?.Invoke(editingPlayer));
    }

    public void SetChar()
    {
        if (selectedSquad == null)
        {
            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length < 2)
        {
            return;
        }

        // Player 1's pick, whichever player the bar is editing now.
        SquadSO playerOneSquad = GetSquad(0);

        if (playerOneSquad == null || playerOneSquad.squadMembers == null || playerOneSquad.squadMembers.Length < 2)
            return;

        CharacterSO selectedCharacter =
            playerOneSquad.squadMembers[0];

        if (selectedCharacter == null)
        {
            return;
        }

        // Change player sprite to CharacterSO BackSprite.
        if (playerSpriteRenderer != null)
        {
            if (selectedCharacter.BackSprite != null)
            {
                playerSpriteRenderer.sprite =
                    selectedCharacter.BackSprite;
            }
        }

        // Player 2's pick is read by the New Game button instead.
        if (playerIndex != 0)
            return;

        // Update main menu selector.
        if (mmcs != null)
        {
            mmcs.selectedSquad = playerOneSquad;
        }

        // Save selected squad into persistent GameSession.
        if (GameSession.Instance == null)
        {
            return;
        }

        GameSession.Instance.SetSelectedSquad(playerOneSquad);
    }


    public void onNextButtonPressed()
    {
        if (availablesquads == null ||
            availablesquads.Length == 0)
        {
            return;
        }

        RememberPetName();
        currentSquadIndex =
            (currentSquadIndex + 1) %
            availablesquads.Length;

        RefreshGrid();

        ScreenShaker.ShakeScreen(0.5f, 0.1f);
        PlaySwitchJuice(1);

        if (!PlaySelectSting() && AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCharacterNext();

        TriggerPopEffect();
    }

    public void onPrevButtonPressed()
    {
        if (availablesquads == null ||
            availablesquads.Length == 0)
        {
            return;
        }

        RememberPetName();
        currentSquadIndex =
            (currentSquadIndex - 1 +
            availablesquads.Length) %
            availablesquads.Length;

        RefreshGrid();

        ScreenShaker.ShakeScreen(0.3f, 0.1f);
        PlaySwitchJuice(-1);

        if (!PlaySelectSting() && AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCharacterPrevious();

        TriggerPopEffect();
    }

    // The squad's own "switched to me" sound (cogs and a hit for the
    // engineer, bow and pan flute for the huntress). False when the
    // squad has none, so the normal switch sound plays instead.
    private bool PlaySelectSting()
    {
        if (selectedSquad == null ||
            selectedSquad.selectSting == null ||
            AudioFXManager.Instance == null)
        {
            return false;
        }

        AudioFXManager.Instance.PlayCharacterSting(
            selectedSquad.selectSting,
            selectedSquad.selectStingVolume);

        return true;
    }

    // A player's class, pet name or loadout changed (online: sent to the
    // other PC).
    public event System.Action<int> OnPickChanged;

    // Online: the other PC's player picked this.
    public void SetPick(int player, SquadSO squad, string petName, bool alternate)
    {
        player = Mathf.Clamp(player, 0, 1);
        int index = availablesquads != null ? System.Array.IndexOf(availablesquads, squad) : -1;

        if (index < 0 || petNamesByPlayer[player] == null)
            return;

        playerSquadIndex[player] = index;
        alternativeByPlayer[player][index] = alternate && squad.HasAlternative && squad.IsUnlocked;
        int slot = alternativeByPlayer[player][index] && squad.alternateCompanion != null ? 1 : 0;
        petNamesByPlayer[player][index, slot] = petName;

        if (player == editingPlayer)
            RefreshGridView();
        else if (player == 1)
            RefreshPlayerTwoWorld();

        RefreshSlotLabels();
    }

    private void RefreshGrid()
    {
        RefreshGridView();
        OnPickChanged?.Invoke(editingPlayer);
    }

    private void RefreshGridView()
    {
        if (availablesquads == null ||
            availablesquads.Length == 0)
        {
            return;
        }

        selectedSquad =
            availablesquads[currentSquadIndex];

        if (selectedSquad == null)
        {
            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length < 2)
        {
            return;
        }

        CharacterSO firstCharacter =
            selectedSquad.squadMembers[0];

        CharacterSO firstCharacterPet =
            selectedSquad.Companion(AlternateLoadout);

        if (firstCharacter == null)
        {
            return;
        }

        if (firstCharacterPet == null)
        {
            return;
        }

        // The edited player's hero and pet in the world.
        if (editingPlayer == 1 && !onlineView)
        {
            RefreshPlayerTwoWorld();
        }
        else
        {
            // Player preview sprite.
            if (playerSpriteRenderer != null)
            {
                playerSpriteRenderer.sprite =
                    firstCharacter.icon;
            }

            // Pet sprite.
            if (petspriterenderer != null)
            {
                petspriterenderer.sprite =
                    firstCharacterPet.icon;
            }
        }

        RefreshSlotLabels();

        // Player name.
        if (characterNameText != null)
        {
            characterNameText.text =
                firstCharacter.characterName;
        }

        // Pet name input.
        if (PetInput != null)
        {
            string typed = petNames != null
                ? petNames[currentSquadIndex, PetSlot]
                : null;

            PetInput.SetTextWithoutNotify(
                typed ?? firstCharacterPet.characterName
            );
        }

        if (equipment != null)
            equipment.Show(selectedSquad, AlternateLoadout);

        if (onlineEquipment != null)
            onlineEquipment.Show(selectedSquad, AlternateLoadout);
    }

    private void PlaySwitchJuice(int direction)
    {
        ClassSwitchJuice.PlayFor(this, direction);

        if (characterNameText != null &&
            characterNameText.TryGetComponent(out ClassSwitchLetters letters))
        {
            letters.Play(direction);
        }
    }

    private void TriggerPopEffect()
    {
        if (fieldNotesPanel != null)
            fieldNotesPanel.Punch();

        if (onlineNotesPanel != null)
            onlineNotesPanel.Punch();

        if (popTargetTransform == null)
            return;

        if (popCoroutine != null)
        {
            StopCoroutine(popCoroutine);
        }

        popCoroutine = StartCoroutine(PopRoutine());
    }

    private IEnumerator PopRoutine()
    {
        float elapsed = 0f;

        float halfDuration = popDuration * 0.5f;

        Vector3 peakScale =
            originalContainerScale * popScaleMultiplier;

        // Scale up.
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = elapsed / halfDuration;

            popTargetTransform.localScale =
                Vector3.Lerp(
                    originalContainerScale,
                    peakScale,
                    t
                );

            yield return null;
        }

        elapsed = 0f;

        // Scale down.
        while (elapsed < halfDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = elapsed / halfDuration;

            popTargetTransform.localScale =
                Vector3.Lerp(
                    peakScale,
                    originalContainerScale,
                    t
                );

            yield return null;
        }

        popTargetTransform.localScale =
            originalContainerScale;

        popCoroutine = null;
    }


}
