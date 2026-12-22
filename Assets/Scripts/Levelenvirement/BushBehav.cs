using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class BushBehav : MonoBehaviour
{
    [Header("Player Bush Opacity")]
    [SerializeField, Range(0f, 1f)]
    private float hiddenOpacity = 0.5f;

    [Header("Bush Sound Effects")]
    [SerializeField] private AudioClip enterBushSound;
    [SerializeField] private AudioClip exitBushSound;
    [SerializeField, Range(0f, 1f)]
    private float bushSoundVolume = 1f;

    [Header("Bush Stealth")]
    [SerializeField] private int maxHiddenTurns = 3;

    [Header("Exhausted Bush")]
    [SerializeField, Range(0f, 1f)]
    private float exhaustedBushOpacity = 0.5f;

    private GridManager gridManager;
    private Vector2Int bushGridPosition;

    private bool wasHidden = false;

    // How many completed rounds this bush has provided stealth.
    // Per player (co-op): each player has their own stealth rounds in
    // this bush, so one player using it up doesn't spend the other's.
    private readonly int[] hiddenTurns = new int[UpdateManager.MaxPlayers];

    private int HiddenTurnsOf(AttackUnit unit) =>
        hiddenTurns[Mathf.Clamp(unit != null ? unit.GetOwnerPlayer() : 0, 0, hiddenTurns.Length - 1)];

    // Looks used up once every player in the run has used it up.
    private bool IsExhaustedForEveryone()
    {
        int players = GameSession.Instance != null && GameSession.Instance.IsCoop ? 2 : 1;

        for (int i = 0; i < players && i < hiddenTurns.Length; i++)
        {
            if (hiddenTurns[i] < maxHiddenTurns)
                return false;
        }

        return true;
    }

    // Prevents this bush from being processed twice
    // during the same round.
    private int lastProcessedRound = -1;

    // Existing RoundManager event connection.
    // No public API changes.
    private RoundManager roundManager;
    private bool subscribedToRoundManager = false;

    private void Awake()
    {
        gridManager =
            FindFirstObjectByType<GridManager>();

        roundManager =
            FindFirstObjectByType<RoundManager>();
    }

    private void OnEnable()
    {
        if (!activeBushes.Contains(this))
            activeBushes.Add(this);

        SubscribeToRoundManager();
    }

    private void OnDisable()
    {
        activeBushes.Remove(this);

        UnsubscribeFromRoundManager();
    }

    // Every enabled bush. Bushes register themselves, so nothing has
    // to search the scene for them.
    private static readonly System.Collections.Generic.List<BushBehav>
        activeBushes =
            new System.Collections.Generic.List<BushBehav>();

    // The heroes: units whose character is marked as the player
    // character (two in local co-op). Searched again at most once per
    // frame while one is missing.
    private static readonly System.Collections.Generic.List<AttackUnit> heroes =
        new System.Collections.Generic.List<AttackUnit>();
    private static int lastHeroSearchFrame = -1;
    private const int HeroSearchInterval = 10;

    private static System.Collections.Generic.List<AttackUnit> GetHeroes()
    {
        heroes.RemoveAll(hero => hero == null || !hero.isActiveAndEnabled || hero.IsDead());

        // Searched again every few frames whatever the list holds, so a
        // hero placed later (player 2's, a second hero) is always picked
        // up, co-op flag or not.
        if (heroes.Count > 0 && Time.frameCount - lastHeroSearchFrame < HeroSearchInterval)
            return heroes;

        if (lastHeroSearchFrame == Time.frameCount)
            return heroes;

        lastHeroSearchFrame = Time.frameCount;
        heroes.Clear();

        AttackUnit[] units =
            FindObjectsByType<AttackUnit>(FindObjectsSortMode.None);

        for (int i = 0; i < units.Length; i++)
        {
            CharacterSO character = units[i].GetCharacterData();

            if (character != null &&
                character.isPlayerCharacter &&
                !units[i].IsDead())
            {
                heroes.Add(units[i]);
            }
        }

        return heroes;
    }
    private void Start()
    {
        RefreshBushGridPosition();

        // Safety in case RoundManager was not available
        // during OnEnable.
        SubscribeToRoundManager();
    }

    // The hero's see-through look and the enter/exit sound are handled
    // by one bush only (the first one). Before, every bush did it each
    // frame with its own "was hidden" flag, so entering a bush played
    // the sound once per bush in the level.
    // Per hero (co-op has two): hidden last frame, opacity applied.
    private class HeroLook
    {
        public bool wasHidden;
        public float appliedOpacity = -1f;
    }

    private static readonly System.Collections.Generic.Dictionary<AttackUnit, HeroLook> heroLooks =
        new System.Collections.Generic.Dictionary<AttackUnit, HeroLook>();

    private static HeroLook LookOf(AttackUnit hero)
    {
        if (!heroLooks.TryGetValue(hero, out HeroLook look))
        {
            // Forget heroes from earlier fights.
            if (heroLooks.Count > 8)
                heroLooks.Clear();

            look = new HeroLook();
            heroLooks[hero] = look;
        }

        return look;
    }

    private void Update()
    {
        if (activeBushes.Count == 0 || activeBushes[0] != this)
            return;

        System.Collections.Generic.List<AttackUnit> found = GetHeroes();

        for (int i = 0; i < found.Count; i++)
            UpdatePlayerOpacity(found[i].gameObject);
    }

    private void SubscribeToRoundManager()
    {
        if (subscribedToRoundManager)
        {
            return;
        }

        if (roundManager == null)
        {
            roundManager =
                FindFirstObjectByType<RoundManager>();
        }

        if (roundManager == null)
        {
            return;
        }

        roundManager.OnRoundChanged +=
            HandleRoundChanged;

        subscribedToRoundManager = true;
    }

    private void UnsubscribeFromRoundManager()
    {
        if (!subscribedToRoundManager)
        {
            return;
        }

        if (roundManager != null)
        {
            roundManager.OnRoundChanged -=
                HandleRoundChanged;
        }

        subscribedToRoundManager = false;
    }

    private void HandleRoundChanged(
        int newRound)
    {
        // Round 1 is generated by ResetRounds().
        //
        // Start a new encounter with fresh bushes.
        if (newRound == 1)
        {
            System.Array.Clear(hiddenTurns, 0, hiddenTurns.Length);
            lastProcessedRound = -1;
            wasHidden = false;
            heroLooks.Clear();

            RestoreBushOpacity();

            return;
        }

        // RoundManager increments currentRound AFTER
        // the previous round has completely finished.
        //
        // Example:
        //
        // Round 1 finishes
        // currentRound becomes 2
        //
        // Therefore:
        // completedRound = newRound - 1
        int completedRound =
            newRound - 1;

        // Already processed this round.
        if (lastProcessedRound == completedRound)
        {
            return;
        }

        lastProcessedRound =
            completedRound;

        // A hero must still be occupying this bush
        // when the round ends for this bush to consume
        // one stealth round.
        //
        // IMPORTANT:
        // Leaving the bush does NOT reset hiddenTurns.
        // Each hero spends their own player's rounds.
        System.Collections.Generic.List<AttackUnit> found = GetHeroes();

        for (int i = 0; i < found.Count; i++)
        {
            if (!IsPlayerOnBush(found[i]))
                continue;

            int owner = Mathf.Clamp(found[i].GetOwnerPlayer(), 0, hiddenTurns.Length - 1);

            // Already exhausted for this player.
            if (hiddenTurns[owner] < maxHiddenTurns)
                hiddenTurns[owner]++;
        }

        if (IsExhaustedForEveryone())
        {
            SetExhaustedBushOpacity();
        }
    }

    public void RefreshBushGridPosition()
    {
        if (gridManager == null)
        {
            gridManager =
                FindFirstObjectByType<GridManager>();
        }

        if (gridManager == null)
        {
            return;
        }

        bushGridPosition =
            gridManager.WorldToGridPosition(
                transform.position
            );
    }

    public Vector2Int GetBushGridPosition()
    {
        RefreshBushGridPosition();

        return bushGridPosition;
    }

    public bool IsPlayerOnBush(
        AttackUnit player)
    {
        if (player == null)
        {
            return false;
        }

        return player.GetCurrentGridPosition() ==
               GetBushGridPosition();
    }

    private void UpdatePlayerOpacity(
        GameObject playerObject)
    {
        if (playerObject == null)
        {
            return;
        }

        AttackUnit player =
            playerObject.GetComponentInParent<AttackUnit>();

        if (player == null)
        {
            return;
        }

        bool hidden =
            IsHidden(playerObject);

        BushBehav occupiedBush = GetBushAt(player.GetCurrentGridPosition());

        HeroLook look = LookOf(player);

        if (hidden != look.wasHidden)
        {
            // From the bush the hero is in (or just left).
            BushBehav soundBush = occupiedBush != null ? occupiedBush : this;

            if (hidden)
            {
                soundBush.PlayBushSound(
                    soundBush.enterBushSound
                );
            }
            else
            {
                soundBush.PlayBushSound(
                    soundBush.exitBushSound
                );
            }

            look.wasHidden = hidden;
        }

        float opacity = hidden && occupiedBush != null
            ? occupiedBush.hiddenOpacity
            : 1f;

        // Only when it changes, so other effects on the hero's sprites
        // are not overwritten every frame.
        if (!Mathf.Approximately(opacity, look.appliedOpacity))
        {
            SetPlayerOpacity(playerObject, opacity);

            look.appliedOpacity = opacity;
        }
    }

    private static BushBehav GetBushAt(Vector2Int tile)
    {
        for (int i = 0; i < activeBushes.Count; i++)
        {
            BushBehav bush = activeBushes[i];

            if (bush != null && bush.GetBushGridPosition() == tile)
                return bush;
        }

        return null;
    }

    private void SetExhaustedBushOpacity()
    {
        SpriteRenderer[] renderers =
            GetComponentsInChildren<SpriteRenderer>(
                true
            );

        foreach (
            SpriteRenderer spriteRenderer
            in renderers
        )
        {
            if (spriteRenderer == null)
            {
                continue;
            }

            Color color =
                spriteRenderer.color;

            color.a =
                exhaustedBushOpacity;

            spriteRenderer.color =
                color;
        }
    }

    private void RestoreBushOpacity()
    {
        SpriteRenderer[] renderers =
            GetComponentsInChildren<SpriteRenderer>(
                true
            );

        foreach (
            SpriteRenderer spriteRenderer
            in renderers
        )
        {
            if (spriteRenderer == null)
            {
                continue;
            }

            Color color =
                spriteRenderer.color;

            color.a = 1f;

            spriteRenderer.color =
                color;
        }
    }

    private void PlayBushSound(
        AudioClip clip)
    {
        if (clip == null)
        {
            return;
        }

        GameAudio.PlaySfxAtPoint(
            clip,
            transform.position,
            bushSoundVolume
        );
    }

    public static bool IsHidden(
        GameObject playerObject)
    {
        if (playerObject == null)
        {
            return false;
        }

        AttackUnit player =
            playerObject.GetComponentInParent<AttackUnit>();

        if (player == null)
        {
            return false;
        }

        Vector2Int playerTile =
            player.GetCurrentGridPosition();

        System.Collections.Generic.List<BushBehav> bushes =
            activeBushes;

        foreach (
            BushBehav bush
            in bushes
        )
        {
            if (bush == null)
            {
                continue;
            }

            Vector2Int bushTile =
                bush.GetBushGridPosition();

            if (playerTile != bushTile)
            {
                continue;
            }

            if (
                bush.HiddenTurnsOf(player) <
                bush.maxHiddenTurns
            )
            {
                return true;
            }

            return false;
        }

        return false;
    }

    private static void SetPlayerOpacity(
        GameObject playerObject,
        float opacity)
    {
        if (playerObject == null)
        {
            return;
        }

        SpriteRenderer[] renderers =
            playerObject.GetComponentsInChildren<SpriteRenderer>(
                true
            );

        foreach (
            SpriteRenderer spriteRenderer
            in renderers
        )
        {
            if (spriteRenderer == null)
            {
                continue;
            }

            Color color =
                spriteRenderer.color;

            color.a =
                opacity;

            spriteRenderer.color =
                color;
        }
    }
}