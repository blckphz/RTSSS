
using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================
// VICTORY CONDITION
// ============================================================

public enum VictoryCondition
{
    DefeatAllEnemies,
    SurviveRounds,
    DefeatSpecificEnemy,
    ProtectObject
}

public enum Difficulty
{
    Easy,
    Medium,
    Hard
}

// ============================================================
// DAY / NIGHT
// ============================================================

public enum DayNight
{
    Day,
    Night
}

// ============================================================
// ENCOUNTER DEFINITION
// ============================================================

[CreateAssetMenu(
    fileName = "EncounterDefinition",
    menuName = "Game/Encounter Definition"
)]
public class EncounterDefinition : ScriptableObject
{
    [Header("Encounter")]
    public string encounterName = "New Encounter";

    [Tooltip("Keep this ID stable across renames. Defaults to the asset name.")]
    [SerializeField] private string saveId;
    public string SaveId => string.IsNullOrEmpty(saveId) ? name : saveId;

    [TextArea(2, 5)]
    public string description;

    [Header("Map Node")]
    public Sprite mapNodeIcon;

    [Header("Difficultiy")]
    public Difficulty difficulty;

    [Header("Biome")]
    public string biomeGameObjectName;

    [Header("Day / Night")]
    public DayNight dayNight = DayNight.Day;

    [Header("Music")]
    public AudioClip music;

    public AudioClip[] BackgroundFX;

    // ========================================================
    // GRID
    // ========================================================

    [Header("Grid")]
    [Min(1)]
    public int width = 11;

    [Min(1)]
    public int height = 11;

    public GridShapeType shape = GridShapeType.Box;

    [Header("Donut Settings")]
    [Min(0)]
    public int minRadius = 2;

    [Min(1)]
    public int maxRadius = 5;

    // ========================================================
    // ENEMY SPAWN DISTRIBUTION
    // ========================================================

    [Header("Enemy Spawn Distribution")]
    [Tooltip(
        "Controls enemy spawn preference based on distance " +
        "from the grid centre. " +
        "Positive = centre preference. " +
        "Negative = edge preference. " +
        "Zero = uniform random."
    )]
    [Range(-3f, 3f)]
    public float centreWeight = 0.5f;

    // ========================================================
    // TIDE
    // ========================================================

    [Header("Tide Settings")]
    [Tooltip("Enable tide movement and grid shrinking for this encounter.")]
    public bool useTide = false;

    // ========================================================
    // MISSION
    // ========================================================

    [Header("Mission")]
    public VictoryCondition victoryCondition =
        VictoryCondition.DefeatAllEnemies;

    // ========================================================
    // SPECIFIC TARGET
    // ========================================================

    [Header("Specific Target")]
    public string targetEnemyId;

    // ========================================================
    // SURVIVAL
    // ========================================================

    [Header("Survival")]
    [Min(1)]
    public int roundsToSurvive = 5;

    // ========================================================
    // PROTECT OBJECT
    // ========================================================

    [Header("Protect Object")]
    [Tooltip("Prefab of the object the player must protect.")]
    public GameObject protectedObjectPrefab;

    [Tooltip("Display name of the protected object.")]
    public string protectedObjectName = "Protected Object";

  

    // ========================================================
    // OBSTACLES
    // ========================================================

    [Header("Obstacle Spawn")]
    public List<ObstacleSpawnData> obstacles =
        new List<ObstacleSpawnData>();

    // ========================================================
    // BUSHES
    // ========================================================

    [Header("Bush Spawn")]
    public List<ObstacleSpawnData> bushes =
        new List<ObstacleSpawnData>();

    // ========================================================
    // ENEMIES
    // ========================================================

    [Header("Enemy Spawn")]
    public List<EnemySpawnData> enemies =
        new List<EnemySpawnData>();

    // ========================================================
    // BOSSES
    // ========================================================

    [Header("Boss Spawn")]
    public List<EnemySpawnData> bosses =
        new List<EnemySpawnData>();
}

// ============================================================
// OBSTACLE SPAWN DATA
// ============================================================

[Serializable]
public class ObstacleSpawnData
{
    [Header("Prefab")]
    public GameObject prefab;

    [Header("Amount")]
    [Min(1)]
    public int amount = 1;
}

// ============================================================
// ENEMY SPAWN DATA
// ============================================================

[Serializable]
public class EnemySpawnData
{
    [Header("Prefab")]
    public GameObject prefab;

    [Header("Character")]
    [Tooltip(
        "Sets the name and passives. " +
        "By default health, team and abilities come from the prefab. " +
        "Empty = use the character that is on the prefab."
    )]
    public CharacterSO character;

    [Tooltip("Use this character's health and abilities with the existing prefab and animations.")]
    public bool useCharacterStats;

    [Min(0.5f)] public float visualScale = 1f;
    [Tooltip("Optional headpiece, positioned in the prefab's local coordinates.")]
    public Sprite crest;
    public Vector2 crestOffset;
    [Min(0.01f)] public float crestWidth = 0.65f;

    [Header("Encounter ID")]
    [Tooltip(
        "Only needed for Defeat Specific Enemy: " +
        "must match Target Enemy Id."
    )]
    public string enemyId;

    [Header("Amount")]
    [Tooltip("How many to spawn. Bosses always spawn once, in the centre.")]
    [Min(1)]
    public int amount = 1;
}
