
using UnityEngine;
using System.Collections.Generic;

public class TreeVisibility : MonoBehaviour
{
    [Header("Settings")]
    public float visibilityRadius = 2f;

    private Transform player;
    public List<SpriteRenderer> trees = new List<SpriteRenderer>();

    void Start()
    {
        // Find Player by GameObject name
        GameObject playerObject = GameObject.Find("Player");

        if (playerObject == null)
        {
            Debug.LogError("Could not find GameObject named Player!");
            return;
        }

        player = playerObject.transform;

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

        Debug.Log("Found " + trees.Count + " trees!");
    }

    void Update()
    {
        if (player == null)
            return;

        foreach (SpriteRenderer tree in trees)
        {
            if (tree == null)
                continue;

            float distance = Vector2.Distance(
                player.position,
                tree.bounds.center
            );

            tree.enabled = distance >= visibilityRadius;
        }
    }
}
