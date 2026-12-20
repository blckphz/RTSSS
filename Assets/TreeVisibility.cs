using UnityEngine;
using System.Collections.Generic;

public class TreeVisibility : MonoBehaviour
{
    [Header("Settings")]
    public float visibilityRadius = 2f;

    [Tooltip("Seconds between attempts to find the player while none is on the board.")]
    [SerializeField, Min(0.05f)]
    private float playerSearchInterval = 0.5f;

    private Transform player;
    private float nextPlayerSearchTime;

    public List<SpriteRenderer> trees = new List<SpriteRenderer>();

    void Start()
    {
        // Find all SpriteRenderers in the scene
        SpriteRenderer[] allSprites =
            FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None);

        // Keep only objects with "Tree" in their name
        foreach (SpriteRenderer sprite in allSprites)
        {
            if (sprite.gameObject.name.Contains("Tree"))
            {
                trees.Add(sprite);
            }
        }
    }

    void Update()
    {
        if (trees.Count == 0)
            return;

        if (!TryGetPlayer())
            return;

        Vector2 playerPosition = player.position;
        float radiusSqr = visibilityRadius * visibilityRadius;

        for (int i = 0; i < trees.Count; i++)
        {
            SpriteRenderer tree = trees[i];

            if (tree == null)
                continue;

            Vector2 offset = (Vector2)tree.bounds.center - playerPosition;

            bool visible = offset.sqrMagnitude >= radiusSqr;

            if (tree.enabled != visible)
                tree.enabled = visible;
        }
    }

    // The player is looked up only while it is missing, and at most
    // every playerSearchInterval seconds, instead of every frame.
    private bool TryGetPlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy)
            return true;

        player = null;

        if (Time.time < nextPlayerSearchTime)
            return false;

        nextPlayerSearchTime = Time.time + playerSearchInterval;

        GameObject playerObject = GameObject.Find("Player");

        if (playerObject != null)
        {
            player = playerObject.transform;
            return true;
        }

        List<AttackUnit> players = CombatUtility.GetUnitsByTeam(Team.Player);

        if (players.Count > 0 && players[0] != null)
        {
            player = players[0].transform;
            return true;
        }

        return false;
    }
}
