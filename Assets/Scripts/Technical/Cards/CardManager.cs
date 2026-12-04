
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CardManager : MonoBehaviour
{
    // ==================================================
    // REFERENCES
    // ==================================================

    [Header("References")]
    [SerializeField] private GridManager gridManager;

    // ==================================================
    // CARD SETTINGS
    // ==================================================

    [Header("Card Settings")]
    [SerializeField] private GameObject cardPrefab;

    // ==================================================
    // HAND SETTINGS
    // ==================================================

    [Header("Hand Settings")]
    [SerializeField] private Transform handArea;
    [SerializeField] private float cardSpacing = 120f;

    // ==================================================
    // HAND LIMIT
    // ==================================================

    [Header("Hand Limit")]
    [Min(0)]
    [SerializeField] private int maxHandSize = 3;

    // ==================================================
    // GRID PLACEMENT
    // ==================================================

    [Header("Grid Placement")]
    [SerializeField] private Camera mainCamera;

    // ==================================================
    // CARD PLACEMENT PARTICLES
    // ==================================================

    [Header("Card Placement Effects")]
    [SerializeField] private GameObject cardPlacementParticlePrefab;
    [SerializeField] private Vector3 cardPlacementParticleOffset = Vector3.zero;

    // ==================================================
    // RUNTIME CARD TEST
    // ==================================================

    [Header("Runtime Card Test")]
    [SerializeField] private CharacterSO testCharacter;

    // ==================================================
    // INPUT
    // ==================================================

    [Header("Input")]
    [SerializeField] private InputActionReference spawnCardAction;

    // ==================================================
    // HAND RIPPLE ANIMATION
    // ==================================================

    [Header("Hand Ripple Animation")]
    [SerializeField] private float rippleDistance = 25f;
    [SerializeField] private float rippleDuration = 0.3f;
    [SerializeField] private float rippleDelay = 0.06f;
    [SerializeField] private float rippleCooldown = 1.5f;
    [SerializeField] private float rippleStartDelay = 2f;
    [SerializeField] private bool continuousRipple = true;

    // ==================================================
    // RUNTIME
    // ==================================================

    private readonly List<CardUI> hand = new List<CardUI>();

    private Coroutine rippleCoroutine;
    private bool cardBeingDragged;

    // ==================================================
    // UNITY
    // ==================================================

    private void Awake()
    {
        InitializeReferences();
        ValidateReferences();
    }

    private void OnEnable()
    {
        if (spawnCardAction != null)
        {
            spawnCardAction.action.performed += OnSpawnCard;
            spawnCardAction.action.Enable();
        }
        else
        {
            Debug.LogWarning(
                "[CardManager] Spawn Card Input Action is missing."
            );
        }
    }

    private void OnDisable()
    {
        if (spawnCardAction != null)
        {
            spawnCardAction.action.performed -= OnSpawnCard;
            spawnCardAction.action.Disable();
        }

        StopHandRipple();
    }

    // ==================================================
    // INPUT
    // ==================================================

    private void OnSpawnCard(InputAction.CallbackContext context)
    {
        Debug.Log("[CardManager] Spawn input received.");

        if (testCharacter == null)
        {
            Debug.LogWarning(
                "[CardManager] Test Character is not assigned."
            );
            return;
        }

        CreateCard(testCharacter);
        PlayHandRipple();
    }

    // ==================================================
    // INITIALIZATION
    // ==================================================

    private void InitializeReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (mainCamera == null)
            mainCamera = Camera.main;
    }

    // ==================================================
    // VALIDATION
    // ==================================================

    private void ValidateReferences()
    {
        if (gridManager == null)
            Debug.LogError("[CardManager] GridManager missing.", this);

        if (mainCamera == null)
            Debug.LogError("[CardManager] Main Camera missing.", this);

        if (cardPrefab == null)
            Debug.LogError("[CardManager] Card prefab missing.", this);

        if (handArea == null)
            Debug.LogError("[CardManager] Hand Area missing.", this);

        if (spawnCardAction == null)
            Debug.LogWarning(
                "[CardManager] Spawn Card Input Action is not assigned.",
                this
            );
    }

    // ==================================================
    // PLAY CARD PLACEMENT PARTICLE
    // ==================================================

    public void PlayCardPlacementParticle(Vector3 position)
    {
        if (cardPlacementParticlePrefab == null)
            return;

        Vector3 effectPosition =
            position + cardPlacementParticleOffset;

        Instantiate(
            cardPlacementParticlePrefab,
            effectPosition,
            Quaternion.identity
        );
    }

    // ==================================================
    // START NEW ENCOUNTER HAND
    // ==================================================

    public void StartNewEncounterHand()
    {
        Debug.Log("[CardManager] Starting new encounter hand.");

        RebuildSquadHand();
    }

    // ==================================================
    // RESTORE HAND AFTER LOADING
    // ==================================================

    public void RestoreHandAfterLoad()
    {
        Debug.Log("[CardManager] Restoring hand after loading.");

        RebuildSquadHand();
    }

    // ==================================================
    // REBUILD HAND
    // ==================================================

    private void RebuildSquadHand()
    {
        cardBeingDragged = false;

        StopHandRipple();

        ClearHand();

        if (GameSession.Instance == null)
        {
            Debug.LogError(
                "[CardManager] GameSession.Instance is missing!",
                this
            );
            return;
        }

        CreateSquadHand();

        ArrangeHand();

        PlayHandRipple();

        Debug.Log(
            "[CardManager] Hand rebuild complete. Cards: " + hand.Count
        );
    }

    // ==================================================
    // CLEAR HAND
    // ==================================================

    private void ClearHand()
    {
        for (int i = hand.Count - 1; i >= 0; i--)
        {
            CardUI card = hand[i];

            if (card != null)
                Destroy(card.gameObject);
        }

        hand.Clear();
    }

    // ==================================================
    // CREATE SQUAD HAND
    // ==================================================

    private void CreateSquadHand()
    {
        if (GameSession.Instance == null)
            return;

        SquadSO selectedSquad =
            GameSession.Instance.GetSelectedSquad();

        if (selectedSquad == null)
        {
            Debug.LogError(
                "[CardManager] No squad selected in GameSession!",
                this
            );
            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length == 0)
        {
            Debug.LogError(
                "[CardManager] Selected squad has no members!",
                this
            );
            return;
        }

        foreach (CharacterSO character in selectedSquad.squadMembers)
        {
            if (character == null)
            {
                Debug.LogWarning(
                    "[CardManager] Squad contains a null character."
                );
                continue;
            }

            CreateCard(character);
        }

        Debug.Log(
            "[CardManager] Squad hand created. Total cards: " + hand.Count
        );
    }

    // ==================================================
    // CREATE CARD
    // ==================================================

    public void CreateCard(CharacterSO character)
    {
        if (character == null)
        {
            Debug.LogWarning("[CardManager] Cannot create null character.");
            return;
        }

        // Remove destroyed cards before checking the hand limit.
        hand.RemoveAll(card => card == null);

        // HAND LIMIT CHECK
        if (hand.Count >= Mathf.Max(0, maxHandSize))
        {
            Debug.LogWarning(
                "[CardManager] Hand is full. Cannot add another card. " +
                "Limit: " + maxHandSize,
                this
            );
            return;
        }

        if (cardPrefab == null || handArea == null)
        {
            Debug.LogError(
                "[CardManager] Card prefab or hand area is missing!",
                this
            );
            return;
        }

        GameObject cardObject = Instantiate(
            cardPrefab,
            handArea,
            false
        );

        cardObject.name = character.characterName + "_Card";

        RectTransform rect = cardObject.GetComponent<RectTransform>();

        if (rect == null)
        {
            Debug.LogError(
                "[CardManager] Card prefab has no RectTransform."
            );
            Destroy(cardObject);
            return;
        }

        Canvas.ForceUpdateCanvases();

        if (!cardObject.TryGetComponent<CardUI>(out CardUI card))
        {
            Debug.LogError(
                "[CardManager] Card prefab is missing CardUI.",
                cardObject
            );
            Destroy(cardObject);
            return;
        }

        card.Setup(this, character);

        hand.Add(card);

        ArrangeHand();

        Debug.Log(
            "[CardManager] Card registered: " + card.name +
            " | Total tracked cards: " + hand.Count
        );
    }

    // ==================================================
    // REMOVE CARD
    // ==================================================

    public void RemoveCard(CardUI card)
    {
        if (card == null)
            return;

        StopHandRipple();

        hand.Remove(card);

        ArrangeHand();

        Debug.Log("[CardManager] Card removed: " + card.name);

        if (hand.Count > 0)
            PlayHandRipple();
    }

    // ==================================================
    // RETURN CARD TO HAND
    // ==================================================

    public void ReturnCardToHand(CardUI card)
    {
        if (card == null)
        {
            Debug.LogWarning("[CardManager] Cannot return null card.");
            return;
        }

        hand.RemoveAll(existingCard => existingCard == null);

        // Already tracked cards do not consume another slot.
        if (!hand.Contains(card) &&
            hand.Count >= Mathf.Max(0, maxHandSize))
        {
            Debug.LogWarning(
                "[CardManager] Cannot return card because the hand is full. " +
                "Limit: " + maxHandSize,
                this
            );
            return;
        }

        StopHandRipple();

        card.transform.SetParent(handArea, false);

        if (!hand.Contains(card))
            hand.Add(card);

        card.transform.localScale = Vector3.one;

        ArrangeHand();

        Debug.Log("[CardManager] Card returned to hand: " + card.name);

        PlayHandRipple();
    }

    // ==================================================
    // ARRANGE HAND
    // ==================================================

    public void ArrangeHand()
    {
        hand.RemoveAll(card => card == null);

        int count = hand.Count;

        if (count == 0)
            return;

        for (int i = 0; i < count; i++)
        {
            CardUI card = hand[i];

            if (card == null)
                continue;

            RectTransform rect = card.GetComponent<RectTransform>();

            if (rect == null)
                continue;

            float yPosition = -(i * cardSpacing);

            rect.anchoredPosition = new Vector2(0f, yPosition);

            rect.SetSiblingIndex(i);

            card.UpdateHandPosition();
        }
    }

    // ==================================================
    // CARD DRAG STARTED
    // ==================================================

    public void OnCardDragStarted()
    {
        cardBeingDragged = true;

        StopHandRipple();
    }

    // ==================================================
    // CARD DRAG ENDED
    // ==================================================

    public void OnCardDragEnded(bool returnedToHand)
    {
        cardBeingDragged = false;

        Debug.Log("[CardManager] Card drag ended.");

        if (returnedToHand && hand.Count > 0)
        {
            ArrangeHand();
            PlayHandRipple();
        }
    }

    // ==================================================
    // PLAY HAND RIPPLE
    // ==================================================

    public void PlayHandRipple()
    {
        if (!continuousRipple)
            return;

        if (cardBeingDragged)
            return;

        if (rippleCoroutine != null)
            return;

        if (hand.Count == 0)
            return;

        rippleCoroutine = StartCoroutine(HandRippleRoutine());
    }

    // ==================================================
    // STOP HAND RIPPLE
    // ==================================================

    public void StopHandRipple()
    {
        if (rippleCoroutine != null)
        {
            StopCoroutine(rippleCoroutine);
            rippleCoroutine = null;
        }

        foreach (CardUI card in hand)
        {
            if (card == null)
                continue;

            RectTransform rect = card.GetComponent<RectTransform>();

            if (rect != null)
                rect.anchoredPosition = card.GetHandPosition();
        }
    }

    // ==================================================
    // CONTINUOUS HAND RIPPLE
    // ==================================================

    private IEnumerator HandRippleRoutine()
    {
        if (rippleStartDelay > 0f)
            yield return new WaitForSeconds(rippleStartDelay);

        while (continuousRipple && hand.Count > 0 && !cardBeingDragged)
        {
            hand.RemoveAll(card => card == null);

            if (hand.Count == 0 || cardBeingDragged)
                break;

            List<RectTransform> cards = new List<RectTransform>();
            List<Vector2> originalPositions = new List<Vector2>();

            foreach (CardUI card in hand)
            {
                if (card == null)
                    continue;

                RectTransform rect = card.GetComponent<RectTransform>();

                if (rect == null)
                    continue;

                cards.Add(rect);
                originalPositions.Add(card.GetHandPosition());
            }

            if (cards.Count == 0)
                break;

            for (int i = 0; i < cards.Count; i++)
            {
                if (cardBeingDragged)
                    break;

                if (cards[i] == null)
                    continue;

                Vector2 original = originalPositions[i];

                Vector2 leftPosition =
                    original + Vector2.left * rippleDistance;

                StartCoroutine(
                    AnimateCardRipple(
                        cards[i],
                        original,
                        leftPosition
                    )
                );

                if (rippleDelay > 0f)
                    yield return new WaitForSeconds(rippleDelay);
            }

            if (cardBeingDragged)
                break;

            float waveDuration =
                rippleDuration * 2f +
                Mathf.Max(0, cards.Count - 1) * rippleDelay;

            yield return new WaitForSeconds(waveDuration);

            if (cardBeingDragged)
                break;

            if (rippleCooldown > 0f)
                yield return new WaitForSeconds(rippleCooldown);
        }

        rippleCoroutine = null;
    }

    // ==================================================
    // INDEPENDENT CARD RIPPLE ANIMATION
    // ==================================================

    private IEnumerator AnimateCardRipple(
        RectTransform rect,
        Vector2 original,
        Vector2 leftPosition)
    {
        if (rect == null || cardBeingDragged)
            yield break;

        float duration = Mathf.Max(0.001f, rippleDuration);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (rect == null || cardBeingDragged)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            t = Mathf.SmoothStep(0f, 1f, t);

            rect.anchoredPosition =
                Vector2.Lerp(original, leftPosition, t);

            yield return null;
        }

        if (rect == null || cardBeingDragged)
            yield break;

        rect.anchoredPosition = leftPosition;

        elapsed = 0f;

        while (elapsed < duration)
        {
            if (rect == null || cardBeingDragged)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            t = Mathf.SmoothStep(0f, 1f, t);

            rect.anchoredPosition =
                Vector2.Lerp(leftPosition, original, t);

            yield return null;
        }

        if (rect != null && !cardBeingDragged)
            rect.anchoredPosition = original;
    }

    // ==================================================
    // GETTERS
    // ==================================================

    public GridManager GetGridManager()
    {
        return gridManager;
    }

    public Camera GetCamera()
    {
        return mainCamera;
    }

    public IReadOnlyList<CardUI> GetHandCards()
    {
        return hand;
    }

    public int GetHandCount()
    {
        return hand.Count;
    }

    public bool IsCardTracked(CardUI card)
    {
        return card != null && hand.Contains(card);
    }
}
