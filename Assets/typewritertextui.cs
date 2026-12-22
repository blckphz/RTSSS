using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public class typewritertextui : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject background;
    [SerializeField] private TMP_Text textMeshPro;

    [Header("Idle Settings")]
    [SerializeField] private float idleTime = 5f;
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private float disappearDelay = 3f;

    [Header("Character Settings")]
    [SerializeField] private bool chooseRandomCharacter = true;
    [SerializeField] private CharacterSO specificCharacter;

    [Header("Typing Sound")]
    [SerializeField] private bool playTypingSound = true;
    [SerializeField] private float soundInterval = 0.04f;

    private Vector2 lastMousePosition;
    private float idleTimer;

    private bool dialogueStarted;
    private Coroutine dialogueCoroutine;

    private float lastSoundTime;

    // Every hero has one of these: only one of them talks at a time.
    private static typewritertextui talking;

    private void Start()
    {
        if (Mouse.current != null)
            lastMousePosition = Mouse.current.position.ReadValue();

        HideDialogue();
    }

    private void Update()
    {
        if (Mouse.current == null)
            return;

        Vector2 currentMousePosition =
            Mouse.current.position.ReadValue();

        // Detect mouse movement.
        if (currentMousePosition != lastMousePosition)
        {
            lastMousePosition = currentMousePosition;
            idleTimer = 0f;

            if (dialogueStarted)
                StopDialogue();

            return;
        }

        // Mouse is idle.
        idleTimer += Time.deltaTime;

        if (idleTimer >= idleTime && !dialogueStarted &&
            (talking == null || !talking.isActiveAndEnabled))
        {
            CharacterSO character = GetRandomCharacter();

            if (character == null)
                return;

            string song = character.GetRandomSong();

            if (string.IsNullOrWhiteSpace(song))
                return;

            dialogueStarted = true;
            talking = this;
            dialogueCoroutine = StartCoroutine(ShowDialogue(song));
        }
    }

    private CharacterSO GetRandomCharacter()
    {
        if (!chooseRandomCharacter)
            return specificCharacter;

        // The hero this box belongs to sings its own songs (both heroes
        // use the same prefab, so a random squad member could end up
        // singing over the other one's head).
        AttackUnit owner = GetComponentInParent<AttackUnit>();

        if (owner != null)
        {
            CharacterSO own = owner.GetCharacterData();

            if (own != null && own.Songs != null && own.Songs.Length > 0)
                return own;
        }

        if (GameSession.Instance == null)
            return null;

        SquadSO squad = GameSession.Instance.GetSelectedSquad();

        if (squad == null ||
            squad.squadMembers == null ||
            squad.squadMembers.Length == 0)
            return null;

        List<CharacterSO> validCharacters =
            new List<CharacterSO>();

        foreach (CharacterSO character in squad.squadMembers)
        {
            if (character != null &&
                character.Songs != null &&
                character.Songs.Length > 0)
            {
                validCharacters.Add(character);
            }
        }

        if (validCharacters.Count == 0)
            return null;

        int randomIndex =
            UnityEngine.Random.Range(0, validCharacters.Count);

        return validCharacters[randomIndex];
    }

    private IEnumerator ShowDialogue(string message)
    {
        if (background != null)
            background.SetActive(true);

        textMeshPro.gameObject.SetActive(true);
        textMeshPro.text = "";

        // Typewriter effect.
        foreach (char letter in message)
        {
            textMeshPro.text += letter;

            // Play typing sound.
            if (playTypingSound &&
                !char.IsWhiteSpace(letter) &&
                Time.time - lastSoundTime >= soundInterval)
            {
                if (AudioFXManager.Instance != null)
                    AudioFXManager.Instance.PlayTypewriterCharacter();

                lastSoundTime = Time.time;
            }

            yield return new WaitForSeconds(typingSpeed);
        }

        // Wait before disappearing.
        yield return new WaitForSeconds(disappearDelay);

        HideDialogue();

        dialogueStarted = false;
        dialogueCoroutine = null;
        idleTimer = 0f;
    }

    private void StopDialogue()
    {
        if (dialogueCoroutine != null)
        {
            StopCoroutine(dialogueCoroutine);
            dialogueCoroutine = null;
        }

        HideDialogue();
        dialogueStarted = false;
    }

    private void OnDisable()
    {
        StopDialogue();
    }

    private void HideDialogue()
    {
        if (talking == this)
            talking = null;

        if (background != null)
            background.SetActive(false);

        if (textMeshPro != null)
        {
            textMeshPro.text = "";
            textMeshPro.gameObject.SetActive(false);
        }
    }
}
