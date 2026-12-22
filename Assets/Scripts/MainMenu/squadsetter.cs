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

    private int currentSquadIndex = 0;

    // Per squad: the names typed for its companion (normal, alternate)
    // and whether the alternate loadout is picked. Kept in this menu
    // only: the CharacterSO assets are shared by every run.
    private string[,] petNames;
    private bool[] alternative;

    public bool AlternateLoadout => alternative != null && alternative[currentSquadIndex];
    private int PetSlot => AlternateLoadout && selectedSquad != null && selectedSquad.alternateCompanion != null ? 1 : 0;

    public string PetName => petNameInputField != null
        ? petNameInputField.text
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
        if (petNameInputField != null && petNames != null)
            petNames[currentSquadIndex, PetSlot] = petNameInputField.text;
    }

    private SpriteRenderer playerSpriteRenderer;
    private SpriteRenderer petspriterenderer;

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

        if (petNameInputField != null)
        {
            petNameInputField.characterLimit = GameSession.PetNameLimit;
            petNameInputField.richText = false;
        }

        if (equipment == null)
            equipment = FindFirstObjectByType<CharEquipmentManager>();

        if (fieldNotesPanel == null)
            fieldNotesPanel = FindFirstObjectByType<FieldNotesPanel>(FindObjectsInactive.Include);

        GameSession.RegisterSquads(availablesquads);

        // Juice for the arrows, the class bar and the name on a switch.
        ClassSwitchJuice.SetupFor(this);
        ClassSwitchLetters.For(characterNameText);

        if (availablesquads != null &&
            availablesquads.Length > 0)
        {
            petNames = new string[availablesquads.Length, 2];
            alternative = new bool[availablesquads.Length];
            currentSquadIndex = 0;
            RefreshGrid();
        }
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

        CharacterSO selectedCharacter =
            selectedSquad.squadMembers[0];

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

        // Update main menu selector.
        if (mmcs != null)
        {
            mmcs.selectedSquad = selectedSquad;
        }

        // Save selected squad into persistent GameSession.
        if (GameSession.Instance == null)
        {
            return;
        }

        GameSession.Instance.SetSelectedSquad(selectedSquad);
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

    private void RefreshGrid()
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

        // Player name.
        if (characterNameText != null)
        {
            characterNameText.text =
                firstCharacter.characterName;
        }

        // Pet name input.
        if (petNameInputField != null)
        {
            string typed = petNames != null
                ? petNames[currentSquadIndex, PetSlot]
                : null;

            petNameInputField.SetTextWithoutNotify(
                typed ?? firstCharacterPet.characterName
            );
        }

        if (equipment != null)
            equipment.Show(selectedSquad, AlternateLoadout);
    }

    private void PlaySwitchJuice(int direction)
    {
        ClassSwitchJuice.PlayAll(direction);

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
