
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

    private int currentSquadIndex = 0;

    private SpriteRenderer playerSpriteRenderer;
    private SpriteRenderer petspriterenderer;

    private Vector3 originalContainerScale = Vector3.one;

    private Coroutine popCoroutine;


    // ============================================================
    // START
    // ============================================================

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
            petNameInputField.onValueChanged.AddListener(ChangePetName);
        }

        if (availablesquads != null &&
            availablesquads.Length > 0)
        {
            currentSquadIndex = 0;
            RefreshGrid();
        }
        else
        {
            Debug.LogWarning(
                "[squadsetter] No available squads assigned!"
            );
        }
    }


    // ============================================================
    // SET CHARACTER / CONFIRM SQUAD
    // ============================================================

    public void SetChar()
    {
        if (selectedSquad == null)
        {
            Debug.LogError(
                "[squadsetter] Cannot start. No squad selected!"
            );

            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length < 2)
        {
            Debug.LogError(
                "[squadsetter] Squad needs at least 2 members!"
            );
            return;
        }

        CharacterSO selectedCharacter =
            selectedSquad.squadMembers[0];

        if (selectedCharacter == null)
        {
            Debug.LogError(
                "[squadsetter] Selected character is NULL!"
            );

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
            else
            {
                Debug.LogWarning(
                    "[squadsetter] Character BackSprite is not assigned!"
                );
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
            Debug.LogError(
                "[squadsetter] GameSession Instance does not exist!"
            );

            return;
        }

        GameSession.Instance.SetSelectedSquad(selectedSquad);

        Debug.Log(
            "[squadsetter] Squad confirmed: " + selectedSquad.name
        );
    }


    // ============================================================
    // CHANGE PET NAME
    // ============================================================

    private void ChangePetName(string newName)
    {
        if (selectedSquad == null)
            return;

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length < 2)
            return;

        CharacterSO pet = selectedSquad.squadMembers[1];

        if (pet == null)
            return;

        pet.characterName = newName;
    }


    // ============================================================
    // NEXT BUTTON
    // ============================================================

    public void onNextButtonPressed()
    {
        if (availablesquads == null ||
            availablesquads.Length == 0)
        {
            return;
        }

        currentSquadIndex =
            (currentSquadIndex + 1) %
            availablesquads.Length;

        RefreshGrid();

        ScreenShaker.ShakeScreen(0.5f, 0.1f);

        TriggerPopEffect();
    }


    // ============================================================
    // PREVIOUS BUTTON
    // ============================================================

    public void onPrevButtonPressed()
    {
        if (availablesquads == null ||
            availablesquads.Length == 0)
        {
            return;
        }

        currentSquadIndex =
            (currentSquadIndex - 1 +
            availablesquads.Length) %
            availablesquads.Length;

        RefreshGrid();

        ScreenShaker.ShakeScreen(0.3f, 0.1f);

        TriggerPopEffect();
    }


    // ============================================================
    // REFRESH GRID
    // ============================================================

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
            Debug.LogWarning(
                "[squadsetter] Selected squad is NULL."
            );

            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length < 2)
        {
            Debug.LogWarning(
                "[squadsetter] Squad needs at least 2 members."
            );
            return;
        }

        CharacterSO firstCharacter =
            selectedSquad.squadMembers[0];

        CharacterSO firstCharacterPet =
            selectedSquad.squadMembers[1];

        if (firstCharacter == null)
        {
            Debug.LogWarning(
                "[squadsetter] First character is NULL."
            );

            return;
        }

        if (firstCharacterPet == null)
        {
            Debug.LogWarning(
                "[squadsetter] Pet is NULL."
            );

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
            petNameInputField.SetTextWithoutNotify(
                firstCharacterPet.characterName
            );
        }

        Debug.Log(
            "[squadsetter] Displaying squad: " + selectedSquad.name
        );
    }


    // ============================================================
    // POP ANIMATION
    // ============================================================

    private void TriggerPopEffect()
    {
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


    // ============================================================
    // CLEANUP
    // ============================================================

    private void OnDestroy()
    {
        if (petNameInputField != null)
        {
            petNameInputField.onValueChanged.RemoveListener(ChangePetName);
        }
    }
}
