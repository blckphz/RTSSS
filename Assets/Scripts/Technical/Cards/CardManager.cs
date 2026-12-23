using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CardManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GridManager gridManager;

    [Header("Card Settings")]
    [SerializeField] private GameObject cardPrefab;

    [Header("Hand Settings")]
    [SerializeField] private Transform handArea;
    [SerializeField] private float cardSpacing = 120f;

    [Tooltip("Local co-op: extra space between player 1's cards and player 2's cards below them.")]
    [SerializeField] private float playerGap = 60f;

    [Header("Hand Limit")]
    [Min(0)]
    [SerializeField] private int maxHandSize = 3;

    [Header("Grid Placement")]
    [SerializeField] private Camera mainCamera;

    [Header("Card Placement Effects")]
    [SerializeField] private GameObject cardPlacementParticlePrefab;
    [SerializeField] private Vector3 cardPlacementParticleOffset = Vector3.zero;

    [Header("Runtime Card Test")]
    [SerializeField] private CharacterSO testCharacter;

    [Header("Hand Ripple Animation")]
    [SerializeField] private float rippleDistance = 25f;
    [SerializeField] private float rippleDuration = 0.3f;
    [SerializeField] private float rippleDelay = 0.06f;
    [SerializeField] private float rippleCooldown = 1.5f;
    [SerializeField] private float rippleStartDelay = 2f;
    [SerializeField] private bool continuousRipple = true;

    private readonly List<CardUI> hand = new List<CardUI>();

    private Coroutine rippleCoroutine;

    // The per-card slides of the current wave, so stopping the ripple
    // stops them too (otherwise they slide cards back to old slots).
    private readonly List<Coroutine> cardRipples = new List<Coroutine>();
    private bool cardBeingDragged;

    private void OnDestroy()
    {
        RoundManager.ActivePlayerChanged -= OnActivePlayerChanged;
    }

    // Co-op: the other player's part began; show their hand.
    private void OnActivePlayerChanged(int player) => ArrangeHand();

    private void Awake()
    {
        RoundManager.ActivePlayerChanged -= OnActivePlayerChanged;
        RoundManager.ActivePlayerChanged += OnActivePlayerChanged;
        InitializeReferences();
    }

    private void OnDisable()
    {
        StopHandRipple();
    }

    private void InitializeReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (mainCamera == null)
            mainCamera = Camera.main;
    }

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

    public void StartNewEncounterHand()
    {
        RebuildSquadHand();
    }

    public void RestoreHandAfterLoad()
    {
        RebuildSquadHand();
    }

    private void RebuildSquadHand()
    {
        cardBeingDragged = false;

        StopHandRipple();

        ClearHand();

        if (GameSession.Instance == null)
        {
            return;
        }

        CreateSquadHand();

        ArrangeHand();

        PlayHandRipple();
    }

    private void ClearHand()
    {
        for (int i = hand.Count - 1; i >= 0; i--)
        {
            CardUI card = hand[i];

            if (card != null)
                Destroy(card.gameObject);
        }

        hand.Clear();

        foreach (CardUI card in remoteCards)
        {
            if (card != null)
                Destroy(card.gameObject);
        }

        remoteCards.Clear();
    }

    private void CreateSquadHand()
    {
        if (GameSession.Instance == null)
            return;

        SquadSO selectedSquad =
            GameSession.Instance.GetSelectedSquad();

        if (selectedSquad == null)
        {
            return;
        }

        if (selectedSquad.squadMembers == null ||
            selectedSquad.squadMembers.Length == 0)
        {
            return;
        }

        foreach (CharacterSO character in selectedSquad.squadMembers)
        {
            if (character == null)
            {
                continue;
            }

            CreateCard(character);
        }

        // Local co-op: player 2's squad joins the same hand.
        SquadSO coopSquad = GameSession.Instance.CoopSquad;

        if (GameSession.Instance.IsCoop && coopSquad != null && coopSquad.squadMembers != null)
        {
            foreach (CharacterSO character in coopSquad.squadMembers)
            {
                if (character != null)
                    CreateCard(character, 1);
            }
        }
    }

    public void CreateCard(CharacterSO character)
    {
        CreateCard(character, 0);
    }

    // ownerPlayer: who the unit belongs to in local co-op (0 = player 1).
    public void CreateCard(CharacterSO character, int ownerPlayer)
    {
        if (character == null)
        {
            return;
        }

        // Remove destroyed cards before checking the hand limit.
        hand.RemoveAll(card => card == null);

        // Each player has their own hand. Online, the other player's
        // cards are kept here too but hidden (remoteCards), so their
        // placements can be played back on this PC.
        bool remote = !LocalPlayers.CanControl(ownerPlayer);
        remoteCards.RemoveAll(card => card == null);

        // Hand limit check, per player.
        int owned = 0;

        foreach (CardUI held in remote ? remoteCards : hand)
        {
            if (held.GetOwnerPlayer() == ownerPlayer)
                owned++;
        }

        if (owned >= Mathf.Max(0, maxHandSize))
        {
            return;
        }

        if (cardPrefab == null || handArea == null)
        {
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
            Destroy(cardObject);
            return;
        }

        Canvas.ForceUpdateCanvases();

        if (!cardObject.TryGetComponent<CardUI>(out CardUI card))
        {
            Destroy(cardObject);
            return;
        }

        card.Setup(this, character);
        card.SetOwnerPlayer(ownerPlayer);

        if (remote)
        {
            remoteCards.Add(card);
            cardObject.SetActive(false);
            return;
        }

        hand.Add(card);

        ArrangeHand();
    }

    // Online: the other player's (hidden) cards.
    private readonly List<CardUI> remoteCards = new List<CardUI>();

    // The other player left: their cards join this PC's hand.
    public void AdoptRemoteCards()
    {
        remoteCards.RemoveAll(card => card == null);

        foreach (CardUI card in remoteCards)
        {
            card.gameObject.SetActive(true);

            if (!hand.Contains(card))
                hand.Add(card);
        }

        remoteCards.Clear();
        ArrangeHand();
    }

    // The card of this player and character, in the hand or hidden.
    public CardUI FindCard(int ownerPlayer, CharacterSO character)
    {
        foreach (CardUI card in hand)
        {
            if (card != null && card.GetOwnerPlayer() == ownerPlayer && card.Character == character)
                return card;
        }

        foreach (CardUI card in remoteCards)
        {
            if (card != null && card.GetOwnerPlayer() == ownerPlayer && card.Character == character)
                return card;
        }

        return null;
    }

    public void RemoveCard(CardUI card)
    {
        if (card == null)
            return;

        StopHandRipple();

        remoteCards.Remove(card);
        hand.Remove(card);

        ArrangeHand();

        if (hand.Count > 0)
            PlayHandRipple();
    }

    public void ReturnCardToHand(CardUI card)
    {
        if (card == null)
        {
            return;
        }

        hand.RemoveAll(existingCard => existingCard == null);

        // Online: the other player's card stays hidden.
        if (remoteCards.Contains(card))
            return;

        // Already tracked cards do not consume another slot. Co-op: the
        // limit is per player (both hands share this row).
        if (!hand.Contains(card) &&
            hand.FindAll(held => held.GetOwnerPlayer() == card.GetOwnerPlayer()).Count >= Mathf.Max(0, maxHandSize))
        {
            return;
        }

        StopHandRipple();

        card.transform.SetParent(handArea, false);

        if (!hand.Contains(card))
            hand.Add(card);

        card.transform.localScale = Vector3.one;

        ArrangeHand();

        PlayHandRipple();
    }

    public void ArrangeHand()
    {
        hand.RemoveAll(card => card == null);

        int count = hand.Count;

        if (count == 0)
            return;

        // Local co-op: player 1's cards on top, player 2's below them,
        // each in their own order.
        if (GameSession.Instance != null && GameSession.Instance.IsCoop)
        {
            List<CardUI> sorted = new List<CardUI>(hand);
            hand.Clear();

            for (int player = 0; player < UpdateManager.MaxPlayers; player++)
            {
                foreach (CardUI held in sorted)
                {
                    if (held.GetOwnerPlayer() == player)
                        hand.Add(held);
                }
            }

            foreach (CardUI held in sorted)
            {
                if (!hand.Contains(held))
                    hand.Add(held);
            }
        }

        // Local co-op: only the hand of the player whose part of the round
        // it is. (Online each PC only holds its own hand anyway.)
        bool splitHands = GameSession.Instance != null && GameSession.Instance.IsCoop && (!CoopSession.IsOnline || CoopSession.PeerAway);
        List<CardUI> shown = new List<CardUI>(hand.Count);

        foreach (CardUI held in hand)
        {
            bool visible = !splitHands || held.GetOwnerPlayer() == RoundManager.ActivePlayer;

            if (held.gameObject.activeSelf != visible)
                held.gameObject.SetActive(visible);

            if (visible)
                shown.Add(held);
        }

        count = shown.Count;

        float gap = 0f;

        for (int i = 0; i < count; i++)
        {
            CardUI card = shown[i];

            if (card == null)
                continue;

            RectTransform rect = card.GetComponent<RectTransform>();

            if (rect == null)
                continue;

            // The gap starts at the first card of the next player.
            if (i > 0 && card.GetOwnerPlayer() != shown[i - 1].GetOwnerPlayer())
                gap += playerGap;

            float yPosition = -(i * cardSpacing) - gap;

            rect.anchoredPosition = new Vector2(0f, yPosition);

            rect.SetSiblingIndex(i);

            card.UpdateHandPosition();
        }
    }

    public void OnCardDragStarted()
    {
        cardBeingDragged = true;

        StopHandRipple();
    }

    public void OnCardDragEnded(bool returnedToHand)
    {
        cardBeingDragged = false;

        if (returnedToHand && hand.Count > 0)
        {
            ArrangeHand();
            PlayHandRipple();
        }
    }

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

    public void StopHandRipple()
    {
        if (rippleCoroutine != null)
        {
            StopCoroutine(rippleCoroutine);
            rippleCoroutine = null;
        }

        for (int i = 0; i < cardRipples.Count; i++)
        {
            if (cardRipples[i] != null)
                StopCoroutine(cardRipples[i]);
        }

        cardRipples.Clear();

        foreach (CardUI card in hand)
        {
            if (card == null)
                continue;

            RectTransform rect = card.GetComponent<RectTransform>();

            if (rect != null)
                rect.anchoredPosition = card.GetHandPosition();
        }
    }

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

            cardRipples.Clear();

            for (int i = 0; i < cards.Count; i++)
            {
                if (cardBeingDragged)
                    break;

                if (cards[i] == null)
                    continue;

                Vector2 original = originalPositions[i];

                Vector2 leftPosition =
                    original + Vector2.left * rippleDistance;

                cardRipples.Add(StartCoroutine(
                    AnimateCardRipple(
                        cards[i],
                        original,
                        leftPosition
                    )
                ));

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
