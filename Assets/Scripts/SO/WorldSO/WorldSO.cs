
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewWorld", menuName = "Game/World")]
public class WorldSO : ScriptableObject
{
    [Header("World Identity")]
    public string worldId;
    public string worldName;

    [TextArea(2, 5)]
    public string description;

    public Sprite worldIcon;
    public Sprite worldBackground;

    [Header("Encounters")]
    public EncounterDefinition startEncounter;
    public List<EncounterDefinition> normalEncounters = new List<EncounterDefinition>();
    public List<EncounterDefinition> eliteEncounters = new List<EncounterDefinition>();
    public EncounterDefinition bossEncounter;

    [Header("Encounter Selection")]
    public bool allowEncounterRepeats = true;

    [Header("Difficulty Progression")]
    [Min(0)] public int easyRows = 2;
    [Min(0)] public int mediumRows = 3;
    [Min(0)] public int hardRows = 2;

    [Header("Map Settings")]
    [Min(2)] public int rows = 8;
    [Min(1)] public int minNodesPerRow = 2;
    [Min(1)] public int maxNodesPerRow = 4;
    [Min(0f)] public float maxRandomOffset = 0.4f;
    public float spawnHeightOffset = 0f;

    [Header("Minimum Node Distance")]
    [Min(0f)] public float minNodeDistance = 1.5f;
    [Min(1)] public int maxPositionAttempts = 30;

    [Header("2D World Spacing")]
    public float horizontalSpacing = 2.5f;
    public float verticalSpacing = 2f;
    public float spawnWidthOffset = 0f;

    [Header("Image Connection Settings")]
    [Min(0.001f)] public float lineWidth = 0.08f;
    [Min(0f)] public float lineEndPadding = 0.15f;
    public bool centerLine = true;

    [Header("Node Appearance")]
    public Sprite defaultNodeIcon;
    [Min(0.1f)] public float bossIconScale = 1.2f;

    [Header("Icon Sorting")]
    public string iconSortingLayerName = "Default";
    public int lockedIconSortingOrder = 1;
    public int unlockedIconSortingOrder = 2;
    public int completedIconSortingOrder = 1;

    [Header("Map Visibility")]
    public bool hideMapDuringEncounter = true;
}
