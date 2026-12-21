using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class LevelNode
{
    public Transform Transform;
    public Vector2 Position;
    public int Row;
    public int Column;
    public EncounterDefinition Encounter;

    public List<LevelNode> NextNodes = new List<LevelNode>();

    public bool IsCompleted;
    public bool IsUnlocked;

    public LevelNode(
        Transform transform,
        Vector2 position,
        int row,
        int column,
        EncounterDefinition encounter)
    {
        Transform = transform;
        Position = position;
        Row = row;
        Column = column;
        Encounter = encounter;
    }
}

public class LevelMapManager : MonoBehaviour
{
    [Header("World Selection")]
    [SerializeField] private WorldSO world1;
    [SerializeField] private WorldSO world2;

    [Header("Current World")]
    [SerializeField] private WorldSO currentWorld;

    public WorldSO CurrentWorld => currentWorld;
    public WorldSO World1 => world1;
    public WorldSO World2 => world2;

    [Header("World Name UI")]
    [SerializeField] private TMP_Text worldNameText;

    private void UpdateWorldName()
    {
        if (worldNameText == null)
            return;

        worldNameText.text = currentWorld != null
            ? currentWorld.worldName
            : "";
    }

    public void SetWorldNameVisible(bool visible)
    {
        if (worldNameText == null)
            return;

        if (visible)
            UpdateWorldName();

        // Turn the text's whole canvas on or off (the world header and
        // everything on it), not just the text.
        worldNameText.enabled = true;
        Canvas canvas = worldNameText.canvas;

        if (canvas != null)
            canvas.enabled = visible;
        else
            worldNameText.enabled = visible;
    }

    [Header("Route Notes")]
    [Tooltip("Shows the hovered level's name. Back to its own text when nothing is hovered.")]
    [SerializeField] private TMP_Text routeNotesTitle;
    [Tooltip("Shows the hovered level's objective and description.")]
    [SerializeField] private TMP_Text routeNotesBody;

    private string routeNotesDefaultTitle;
    private string routeNotesDefaultBody;
    private bool routeNotesDefaultsSaved;

    // The level under the mouse, written into the route notes instead of
    // a floating tooltip.
    public void ShowRouteNotes(EncounterDefinition encounter)
    {
        if (encounter == null)
            return;

        SaveRouteNotesDefaults();

        if (routeNotesTitle != null)
            routeNotesTitle.text = encounter.encounterName;

        if (routeNotesBody != null)
        {
            string objective = GetObjectiveText(encounter);

            routeNotesBody.text = string.IsNullOrWhiteSpace(encounter.description)
                ? objective
                : objective + "  " + encounter.description;
        }
    }

    public void ClearRouteNotes()
    {
        if (!routeNotesDefaultsSaved)
            return;

        if (routeNotesTitle != null)
            routeNotesTitle.text = routeNotesDefaultTitle;

        if (routeNotesBody != null)
            routeNotesBody.text = routeNotesDefaultBody;
    }

    private void SaveRouteNotesDefaults()
    {
        if (routeNotesDefaultsSaved)
            return;

        routeNotesDefaultTitle = routeNotesTitle != null ? routeNotesTitle.text : null;
        routeNotesDefaultBody = routeNotesBody != null ? routeNotesBody.text : null;
        routeNotesDefaultsSaved = true;
    }

    private static string GetObjectiveText(EncounterDefinition encounter)
    {
        switch (encounter.victoryCondition)
        {
            case VictoryCondition.DefeatAllEnemies:
                return "Defeat all enemies.";

            case VictoryCondition.SurviveRounds:
                return $"Survive {encounter.roundsToSurvive} rounds.";

            case VictoryCondition.DefeatSpecificEnemy:
                return string.IsNullOrWhiteSpace(encounter.targetEnemyId)
                    ? "Defeat the target enemy."
                    : $"Defeat {encounter.targetEnemyId}.";

            case VictoryCondition.ProtectObject:
                return $"Protect {encounter.protectedObjectName}.";

            default:
                return string.Empty;
        }
    }

    private Sprite defaultNodeIcon =>
        currentWorld != null ? currentWorld.defaultNodeIcon : null;

    private float bossIconScale =>
        currentWorld != null ? Mathf.Max(0.1f, currentWorld.bossIconScale) : 1.2f;

    private EncounterDefinition startEncounter =>
        currentWorld != null ? currentWorld.startEncounter : null;

    private List<EncounterDefinition> normalEncounters =>
        currentWorld != null ? currentWorld.normalEncounters : null;

    private List<EncounterDefinition> eliteEncounters =>
        currentWorld != null ? currentWorld.eliteEncounters : null;

    private EncounterDefinition bossEncounter =>
        currentWorld != null ? currentWorld.bossEncounter : null;

    private bool allowEncounterRepeats =>
        currentWorld != null && currentWorld.allowEncounterRepeats;

    private int easyRows =>
        currentWorld != null ? Mathf.Max(0, currentWorld.easyRows) : 0;

    private int mediumRows =>
        currentWorld != null ? Mathf.Max(0, currentWorld.mediumRows) : 0;

    private int hardRows =>
        currentWorld != null ? Mathf.Max(0, currentWorld.hardRows) : 0;

    private int rows =>
        currentWorld != null ? Mathf.Max(2, currentWorld.rows) : 2;

    private int minNodesPerRow =>
        currentWorld != null ? Mathf.Max(1, currentWorld.minNodesPerRow) : 1;

    private int maxNodesPerRow =>
        currentWorld != null
            ? Mathf.Max(minNodesPerRow, currentWorld.maxNodesPerRow)
            : minNodesPerRow;

    private float maxRandomOffset =>
        currentWorld != null ? Mathf.Max(0f, currentWorld.maxRandomOffset) : 0f;

    private float spawnHeightOffset =>
        currentWorld != null ? currentWorld.spawnHeightOffset : 0f;

    private float minNodeDistance =>
        currentWorld != null ? Mathf.Max(0f, currentWorld.minNodeDistance) : 0f;

    private int maxPositionAttempts =>
        currentWorld != null ? Mathf.Max(1, currentWorld.maxPositionAttempts) : 1;

    private float horizontalSpacing =>
        currentWorld != null ? currentWorld.horizontalSpacing : 2.5f;

    private float verticalSpacing =>
        currentWorld != null ? currentWorld.verticalSpacing : 2f;

    private float spawnWidthOffset =>
        currentWorld != null ? currentWorld.spawnWidthOffset : 0f;

    private float lineWidth =>
        currentWorld != null ? Mathf.Max(0.001f, currentWorld.lineWidth) : 0.08f;

    private float lineEndPadding =>
        currentWorld != null ? Mathf.Max(0f, currentWorld.lineEndPadding) : 0f;

    private bool centerLine =>
        currentWorld != null && currentWorld.centerLine;

    private string iconSortingLayerName =>
        currentWorld != null ? currentWorld.iconSortingLayerName : "Default";

    private int lockedIconSortingOrder =>
        currentWorld != null ? currentWorld.lockedIconSortingOrder : 1;

    private int unlockedIconSortingOrder =>
        currentWorld != null ? currentWorld.unlockedIconSortingOrder : 2;

    private int completedIconSortingOrder =>
        currentWorld != null ? currentWorld.completedIconSortingOrder : 1;

    private bool hideMapDuringEncounter =>
        currentWorld != null && currentWorld.hideMapDuringEncounter;

    [Header("Map Music")]
    [SerializeField] private musicManager musicManager;

    [Header("Map Parents")]
    [SerializeField] private Transform iconParent;
    [SerializeField] private Transform lineParent;

    [Header("Map Canvas")]
    [SerializeField] private GameObject mapCanvas;

    [Header("Prefabs")]
    [SerializeField] private GameObject iconPrefab;
    [SerializeField] private GameObject linePrefab;

    [Header("Upgrade Rewards")]
    [SerializeField] private UpgradeChoiceUI upgradeChoiceUI;
    [SerializeField] private VictoryManager victoryManager;

    [Header("Squad Save / Load")]
    [SerializeField] private SquadSO[] availableSquads;

    private readonly List<List<LevelNode>> mapNodes =
        new List<List<LevelNode>>();

    private readonly List<Image> linePool =
        new List<Image>();

    private LevelNode currentNode;
    private bool mapGenerated;

    private bool runCompletePending;
    private bool pendingUpgradeReward;
    private bool pendingBossReward;
    private bool rewardChoiceOpen;

    private IEnumerator ShowPendingRewardNextFrame()
    {
        // Let the rest of the scene finish starting up first.
        yield return null;
        ShowPendingReward();
    }

    private void Start()
    {
        if (currentWorld == null)
        {
            return;
        }

        UpdateWorldName();

        GameSession session = GameSession.Instance;

        if (session != null &&
            session.NewRunPending &&
            !session.IsLoadingSavedRun)
        {
            GenerateMap();
            return;
        }

        LoadMapOrGenerate();
    }

    private void OnEnable()
    {
        EncounterManager.OnEncounterVictory += HandleEncounterVictory;
    }

    private void OnDisable()
    {
        EncounterManager.OnEncounterVictory -= HandleEncounterVictory;
    }

    public void SelectWorld1()
    {
        if (world1 == null)
        {
            return;
        }

        SetWorldAndGenerate(world1);
    }

    public void SelectWorld2()
    {
        if (world2 == null)
        {
            return;
        }

        SetWorldAndGenerate(world2);
    }

    public void SetWorld(WorldSO world)
    {
        if (world == null)
        {
            return;
        }

        currentWorld = world;

        UpdateWorldName();
    }

    public void SetWorldAndGenerate(WorldSO world)
    {
        if (world == null)
        {
            return;
        }

        SetWorld(world);
        GenerateMap();
    }

    public WorldSO GetCurrentWorld()
    {
        return currentWorld;
    }

    private void LoadMapOrGenerate()
    {
        if (!LoadMap())
            GenerateMap();
    }

    [ContextMenu("Regenerate Map")]
    public void GenerateMap()
    {
        if (!ValidateMapSettings())
            return;

        ClearMap();

        SpawnNodes();
        GeneratePaths();
        DrawLines2D();
        UnlockStartNode();

        mapGenerated = true;

        ShowMap();

        GameSession session = GameSession.Instance;

        if (session != null)
            session.NewRunMapGenerated();

        if (session == null || !session.StartingUpgradePending)
            SaveMap();
    }

    private bool ValidateMapSettings()
    {
        if (currentWorld == null)
        {
            return false;
        }

        if (iconPrefab == null || linePrefab == null ||
            iconParent == null || lineParent == null)
        {
            return false;
        }

        return true;
    }

    // Original node spawning logic
    private void SpawnNodes()
    {
        Vector2 baseOrigin = (Vector2)transform.position +
                             Vector2.right * spawnHeightOffset;

        for (int row = 0; row < rows; row++)
        {
            List<LevelNode> currentRow = new List<LevelNode>();

            int countInRow = row == 0 || row == rows - 1
                ? 1
                : Random.Range(minNodesPerRow, maxNodesPerRow + 1);

            for (int column = 0; column < countInRow; column++)
            {
                Vector2 position = GetValidNodePosition(
                    baseOrigin,
                    row,
                    column,
                    countInRow,
                    currentRow
                );

                EncounterDefinition encounter = GetEncounterForNode(row);

                LevelNode node = CreateNode(
                    row,
                    column,
                    position,
                    encounter,
                    false,
                    false
                );

                if (node != null)
                    currentRow.Add(node);
            }

            mapNodes.Add(currentRow);
        }
    }

    private LevelNode CreateNode(
        int row,
        int column,
        Vector2 position,
        EncounterDefinition encounter,
        bool isUnlocked,
        bool isCompleted)
    {
        if (iconPrefab == null || iconParent == null)
            return null;

        GameObject icon = Instantiate(iconPrefab, iconParent);

        if (icon == null)
            return null;

        icon.name = GetNodeName(row, column, encounter);

        RectTransform rect = icon.GetComponent<RectTransform>();

        if (rect != null)
        {
            rect.anchoredPosition = position;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }
        else
        {
            icon.transform.localPosition = position;
            icon.transform.localRotation = Quaternion.identity;
        }

        if (encounter != null && encounter == bossEncounter)
            icon.transform.localScale *= bossIconScale;

        SetNodeIconSprite(icon, encounter);

        IconBehav behaviour = icon.GetComponent<IconBehav>();

        if (behaviour == null)
            behaviour = icon.AddComponent<IconBehav>();

        behaviour.SetMapManager(this);
        behaviour.SetEncounter(encounter);
        behaviour.SetNodeState(isUnlocked, isCompleted);

        LevelNode node = new LevelNode(
            icon.transform,
            position,
            row,
            column,
            encounter
        );

        node.IsUnlocked = isUnlocked;
        node.IsCompleted = isCompleted;

        UpdateIconState(node);

        return node;
    }

    private Vector2 GetValidNodePosition(
        Vector2 baseOrigin,
        int row,
        int column,
        int countInRow,
        List<LevelNode> currentRow)
    {
        float x = row * verticalSpacing;

        float y = (column - (countInRow - 1) / 2f) * horizontalSpacing;

        y += spawnWidthOffset;

        Vector2 position = baseOrigin + new Vector2(x, y);

        if (row == 0 || row == rows - 1)
            return position;

        for (int attempt = 0; attempt < maxPositionAttempts; attempt++)
        {
            position = baseOrigin + new Vector2(
                x + Random.Range(-maxRandomOffset / 2f, maxRandomOffset / 2f),
                y + Random.Range(-maxRandomOffset, maxRandomOffset)
            );

            if (IsPositionValid(position, currentRow))
                return position;
        }

        return position;
    }

    private bool IsPositionValid(
        Vector2 position,
        List<LevelNode> currentRow)
    {
        float minDistanceSqr = minNodeDistance * minNodeDistance;

        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node != null &&
                    (position - node.Position).sqrMagnitude < minDistanceSqr)
                {
                    return false;
                }
            }
        }

        foreach (LevelNode node in currentRow)
        {
            if (node != null &&
                (position - node.Position).sqrMagnitude < minDistanceSqr)
            {
                return false;
            }
        }

        return true;
    }

    private void SetNodeIconSprite(
        GameObject iconObject,
        EncounterDefinition encounter)
    {
        if (iconObject == null)
            return;

        Transform iconTransform =
            iconObject.transform.Find("MapIconImage");

        if (iconTransform == null)
        {
            return;
        }

        Image image = iconTransform.GetComponent<Image>();

        if (image == null)
        {
            return;
        }

        Sprite sprite = defaultNodeIcon;

        if (encounter != null && encounter.mapNodeIcon != null)
            sprite = encounter.mapNodeIcon;

        image.sprite = sprite;
    }

    private Difficulty GetDifficultyForRow(int row)
    {
        int easyEnd = 1 + easyRows;
        int mediumEnd = easyEnd + mediumRows;

        if (row < easyEnd)
            return Difficulty.Easy;

        if (row < mediumEnd)
            return Difficulty.Medium;

        return Difficulty.Hard;
    }

    private List<EncounterDefinition> GetEncounterPool(
        Difficulty difficulty)
    {
        List<EncounterDefinition> pool =
            new List<EncounterDefinition>();

        if (normalEncounters != null)
        {
            foreach (EncounterDefinition encounter in normalEncounters)
            {
                if (encounter != null &&
                    encounter.difficulty == difficulty)
                {
                    pool.Add(encounter);
                }
            }
        }

        if (eliteEncounters != null)
        {
            foreach (EncounterDefinition encounter in eliteEncounters)
            {
                if (encounter != null &&
                    encounter.difficulty == difficulty)
                {
                    pool.Add(encounter);
                }
            }
        }

        return pool;
    }

    private EncounterDefinition GetEncounterForNode(int row)
    {
        if (row == 0)
            return startEncounter;

        if (row == rows - 1)
            return bossEncounter;

        Difficulty difficulty = GetDifficultyForRow(row);

        List<EncounterDefinition> pool =
            GetEncounterPool(difficulty);

        if (pool == null || pool.Count == 0)
        {
            return null;
        }

        return GetRandomEncounter(pool);
    }

    private EncounterDefinition GetRandomEncounter(
        List<EncounterDefinition> pool)
    {
        if (pool == null || pool.Count == 0)
            return null;

        if (allowEncounterRepeats)
            return pool[Random.Range(0, pool.Count)];

        List<EncounterDefinition> unused =
            new List<EncounterDefinition>();

        foreach (EncounterDefinition candidate in pool)
        {
            if (candidate != null && !IsEncounterAlreadyUsed(candidate))
                unused.Add(candidate);
        }

        return unused.Count > 0
            ? unused[Random.Range(0, unused.Count)]
            : pool[Random.Range(0, pool.Count)];
    }

    private bool IsEncounterAlreadyUsed(EncounterDefinition encounter)
    {
        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node != null && node.Encounter == encounter)
                    return true;
            }
        }

        return false;
    }

    private string GetNodeName(
        int row,
        int column,
        EncounterDefinition encounter)
    {
        string encounterName = encounter != null
            ? encounter.encounterName
            : "NO_ENCOUNTER";

        return $"LevelNode_Row{row}_Column{column}_{encounterName}";
    }

    private EncounterDefinition FindEncounterByName(string encounterName)
    {
        if (string.IsNullOrEmpty(encounterName) || currentWorld == null)
            return null;

        if (currentWorld.startEncounter != null &&
            currentWorld.startEncounter.encounterName == encounterName)
        {
            return currentWorld.startEncounter;
        }

        if (currentWorld.bossEncounter != null &&
            currentWorld.bossEncounter.encounterName == encounterName)
        {
            return currentWorld.bossEncounter;
        }

        if (currentWorld.normalEncounters != null)
        {
            foreach (EncounterDefinition encounter in currentWorld.normalEncounters)
            {
                if (encounter != null &&
                    encounter.encounterName == encounterName)
                {
                    return encounter;
                }
            }
        }

        if (currentWorld.eliteEncounters != null)
        {
            foreach (EncounterDefinition encounter in currentWorld.eliteEncounters)
            {
                if (encounter != null &&
                    encounter.encounterName == encounterName)
                {
                    return encounter;
                }
            }
        }

        return null;
    }

    private string GetSelectedSquadId()
    {
        if (GameSession.Instance == null)
            return "";

        SquadSO squad = GameSession.Instance.GetSelectedSquad();

        return squad != null ? squad.squadId : "";
    }

    private void RestoreSelectedSquad(string squadId, string petName = null, bool alternate = false)
    {
        if (string.IsNullOrEmpty(squadId) ||
            availableSquads == null ||
            GameSession.Instance == null)
        {
            return;
        }

        foreach (SquadSO squad in availableSquads)
        {
            if (squad != null && squad.squadId == squadId)
            {
                GameSession.Instance.RestoreSelectedSquad(squad, petName, alternate);
                return;
            }
        }
    }

    public void SaveMap()
    {
        if (GameSaverScript.Instance == null)
            return;

        if (!mapGenerated || currentWorld == null)
            return;

        PlayerDataManager playerData = PlayerDataManager.Instance;

        if (playerData != null &&
            playerData.IsInitialized() &&
            playerData.IsDead())
        {
            return;
        }

        GameSaveData saveData = new GameSaveData();

        saveData.selectedSquadId = GetSelectedSquadId();

        if (GameSession.Instance != null)
        {
            saveData.petName = GameSession.Instance.PetName;
            saveData.alternateLoadout = GameSession.Instance.AlternateLoadout;
        }
        saveData.worldId = currentWorld.worldId;

        Dictionary<LevelNode, int> nodeIndices =
            new Dictionary<LevelNode, int>();

        List<LevelNode> allNodes = new List<LevelNode>();

        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node == null)
                    continue;

                nodeIndices[node] = allNodes.Count;
                allNodes.Add(node);
            }
        }

        foreach (LevelNode node in allNodes)
        {
            SavedNode savedNode = new SavedNode
            {
                row = node.Row,
                column = node.Column,
                x = node.Position.x,
                y = node.Position.y,

                encounterName = node.Encounter != null
                    ? node.Encounter.encounterName
                    : "",

                isUnlocked = node.IsUnlocked,
                isCompleted = node.IsCompleted,
                nextNodes = new List<int>()
            };

            foreach (LevelNode nextNode in node.NextNodes)
            {
                if (nextNode != null &&
                    nodeIndices.TryGetValue(nextNode, out int index))
                {
                    savedNode.nextNodes.Add(index);
                }
            }

            saveData.nodes.Add(savedNode);
        }

        GameSaveData previousSave =
            GameSaverScript.Instance.LoadGame();

        if (UpdateManager.Instance != null)
        {
            saveData.purchasedUpgradeIds =
                UpdateManager.Instance.GetPurchasedUpgradeIds();
        }
        else if (previousSave != null &&
                 previousSave.purchasedUpgradeIds != null)
        {
            saveData.purchasedUpgradeIds =
                new List<string>(previousSave.purchasedUpgradeIds);
        }

        if (saveData.purchasedUpgradeIds == null)
            saveData.purchasedUpgradeIds = new List<string>();

        saveData.pendingReward = !pendingUpgradeReward && !rewardChoiceOpen
            ? GameSaveData.NoReward
            : pendingBossReward ? GameSaveData.ArtifactReward : GameSaveData.RingReward;

        saveData.playerHealth = GetPlayerHealthForSave(previousSave);
        saveData.runStats = RunStats.ToSaveList();

        GameSaverScript.Instance.SaveGame(saveData);
    }

    private int GetPlayerHealthForSave(GameSaveData previousSave)
    {
        PlayerDataManager playerData = PlayerDataManager.Instance;

        if (playerData != null &&
            playerData.IsInitialized() &&
            playerData.IsAlive())
        {
            return playerData.GetHealth();
        }

        if (previousSave != null && previousSave.HasPlayerHealth())
            return previousSave.playerHealth;

        return GameSaveData.UnknownHealth;
    }

    public bool LoadMap()
    {
        if (GameSaverScript.Instance == null || currentWorld == null)
            return false;

        GameSaveData data = GameSaverScript.Instance.LoadGame();

        if (data == null)
            return false;

        // Prevent loading a map belonging to a different world.
        if (string.IsNullOrEmpty(data.worldId) ||
            data.worldId != currentWorld.worldId)
        {
            return false;
        }

        if (data.nodes == null || data.nodes.Count == 0)
            return false;

        RestoreSelectedSquad(data.selectedSquadId, data.petName, data.alternateLoadout);

        ClearMap();

        int maxRow = 0;

        foreach (SavedNode savedNode in data.nodes)
        {
            if (savedNode != null)
                maxRow = Mathf.Max(maxRow, savedNode.row);
        }

        for (int i = 0; i <= maxRow; i++)
            mapNodes.Add(new List<LevelNode>());

        LevelNode[] loadedNodes = new LevelNode[data.nodes.Count];

        for (int i = 0; i < data.nodes.Count; i++)
        {
            SavedNode savedNode = data.nodes[i];

            if (savedNode == null ||
                savedNode.row < 0 ||
                savedNode.row >= mapNodes.Count)
            {
                continue;
            }

            EncounterDefinition encounter =
                FindEncounterByName(savedNode.encounterName);

            LevelNode node = CreateNode(
                savedNode.row,
                savedNode.column,
                new Vector2(savedNode.x, savedNode.y),
                encounter,
                savedNode.isUnlocked,
                savedNode.isCompleted
            );

            if (node == null)
                continue;

            loadedNodes[i] = node;
            mapNodes[savedNode.row].Add(node);
        }

        foreach (List<LevelNode> row in mapNodes)
            row.Sort((a, b) => a.Column.CompareTo(b.Column));

        for (int i = 0; i < data.nodes.Count; i++)
        {
            SavedNode savedNode = data.nodes[i];

            if (savedNode == null ||
                loadedNodes[i] == null ||
                savedNode.nextNodes == null)
            {
                continue;
            }

            foreach (int nextIndex in savedNode.nextNodes)
            {
                if (nextIndex >= 0 &&
                    nextIndex < loadedNodes.Length &&
                    loadedNodes[nextIndex] != null)
                {
                    AddConnection(loadedNodes[i], loadedNodes[nextIndex]);
                }
            }
        }

        DrawLines2D();

        mapGenerated = true;
        currentNode = null;

        ShowMap();

        if (UpdateManager.Instance != null)
        {
            UpdateManager.Instance.RestorePurchasedUpgrades(
                data.purchasedUpgradeIds ?? new List<string>()
            );
        }

        RunStats.LoadFromSave(data.runStats);

        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.RestoreFromSave(
                data.HasPlayerHealth() ? data.playerHealth : 0
            );
        }

        if (GameSession.Instance != null)
            GameSession.Instance.FinishLoadingSavedRun();

        // A reward was won but not picked before the game closed: offer it now.
        if (data.pendingReward != GameSaveData.NoReward)
        {
            pendingUpgradeReward = true;
            pendingBossReward = data.pendingReward == GameSaveData.ArtifactReward;
            StartCoroutine(ShowPendingRewardNextFrame());
        }

        return true;
    }

    private void GeneratePaths()
    {
        if (mapNodes.Count < 2)
            return;

        for (int row = 0; row < mapNodes.Count - 1; row++)
        {
            List<LevelNode> current = mapNodes[row];
            List<LevelNode> next = mapNodes[row + 1];

            if (current.Count == 0 || next.Count == 0)
                continue;

            for (int i = 0; i < current.Count; i++)
            {
                int targetIndex = GetPrimaryTargetIndex(
                    i,
                    current.Count,
                    next.Count
                );

                AddConnection(current[i], next[targetIndex]);
            }

            for (int i = 0; i < current.Count; i++)
            {
                if (next.Count < 2 || Random.value > 0.5f)
                    continue;

                int mainTarget = GetPrimaryTargetIndex(
                    i,
                    current.Count,
                    next.Count
                );

                int direction = Random.value > 0.5f ? 1 : -1;
                int extraIndex = mainTarget + direction;

                if (extraIndex < 0 || extraIndex >= next.Count)
                    extraIndex = mainTarget - direction;

                if (extraIndex < 0 || extraIndex >= next.Count)
                    continue;

                AddConnection(current[i], next[extraIndex]);
            }

            foreach (LevelNode nextNode in next)
            {
                if (HasIncomingConnection(nextNode, current))
                    continue;

                LevelNode closest = GetClosestNode(nextNode, current);

                if (closest != null)
                    AddConnection(closest, nextNode);
            }
        }
    }

    private int GetPrimaryTargetIndex(
        int currentIndex,
        int currentCount,
        int nextCount)
    {
        float ratio = (float)currentIndex /
                      Mathf.Max(1, currentCount - 1);

        return Mathf.Clamp(
            Mathf.RoundToInt(ratio * (nextCount - 1)),
            0,
            nextCount - 1
        );
    }

    private void AddConnection(LevelNode from, LevelNode to)
    {
        if (from != null && to != null &&
            !from.NextNodes.Contains(to))
        {
            from.NextNodes.Add(to);
        }
    }

    private bool HasIncomingConnection(
        LevelNode target,
        List<LevelNode> previousRow)
    {
        foreach (LevelNode node in previousRow)
        {
            if (node != null && node.NextNodes.Contains(target))
                return true;
        }

        return false;
    }

    private void DrawLines2D()
    {
        foreach (Image line in linePool)
        {
            if (line != null)
                line.gameObject.SetActive(false);
        }

        int lineIndex = 0;

        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node == null)
                    continue;

                foreach (LevelNode nextNode in node.NextNodes)
                {
                    if (nextNode == null)
                        continue;

                    Image line = GetOrCreateLine(lineIndex++);

                    if (line != null)
                        SetupLineImage(line, node.Position, nextNode.Position);
                }
            }
        }
    }

    private void SetupLineImage(
        Image line,
        Vector2 start,
        Vector2 end)
    {
        if (line == null)
            return;

        RectTransform rect = line.rectTransform;

        Vector2 direction = end - start;
        float distance = direction.magnitude;

        if (distance <= 0.001f)
        {
            line.gameObject.SetActive(false);
            return;
        }

        Vector2 normalizedDirection = direction / distance;

        Vector2 paddedStart =
            start + normalizedDirection * lineEndPadding;

        Vector2 paddedEnd =
            end - normalizedDirection * lineEndPadding;

        Vector2 finalDirection = paddedEnd - paddedStart;
        float finalDistance = finalDirection.magnitude;

        if (finalDistance <= 0.001f)
        {
            line.gameObject.SetActive(false);
            return;
        }

        Vector2 finalPosition = centerLine
            ? (paddedStart + paddedEnd) * 0.5f
            : paddedStart;

        rect.anchoredPosition = finalPosition;

        rect.sizeDelta = new Vector2(
            finalDistance,
            lineWidth
        );

        float angle = Mathf.Atan2(
            finalDirection.y,
            finalDirection.x
        ) * Mathf.Rad2Deg;

        rect.localRotation = Quaternion.Euler(0f, 0f, angle);

        line.gameObject.SetActive(true);
    }

    private Image GetOrCreateLine(int index)
    {
        if (index < linePool.Count)
            return linePool[index];

        if (linePrefab == null || lineParent == null)
            return null;

        GameObject obj = Instantiate(linePrefab, lineParent);

        if (obj == null)
            return null;

        Image image = obj.GetComponent<Image>();

        if (image == null)
        {
            Destroy(obj);
            return null;
        }

        RectTransform rect = image.rectTransform;

        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;

        image.raycastTarget = false;

        linePool.Add(image);

        return image;
    }

    private void UnlockStartNode()
    {
        if (mapNodes.Count > 0 && mapNodes[0].Count > 0)
            UnlockNode(mapNodes[0][0]);
    }

    private void UnlockNode(LevelNode node)
    {
        if (node == null || node.IsCompleted)
            return;

        node.IsUnlocked = true;
        UpdateIconState(node);
    }

    public void SetCurrentNode(IconBehav icon)
    {
        if (icon == null)
            return;

        LevelNode node = FindNode(icon.transform);

        if (!IsNodeSelectable(node))
            return;

        SelectRoute(node);
        currentNode = node;
        SaveMap();
    }

    public void HandleNodeClicked(IconBehav icon)
    {
        if (icon == null)
            return;

        LevelNode node = FindNode(icon.transform);

        if (!IsNodeSelectable(node))
            return;

        EncounterManager encounterManager =
            FindFirstObjectByType<EncounterManager>();

        if (encounterManager == null ||
            encounterManager.IsEncounterRunning())
        {
            return;
        }

        SelectRoute(node);
        currentNode = node;

        SaveMap();

        if (hideMapDuringEncounter)
            HideMap();

        SetupMusicManager();

        if (musicManager != null)
            musicManager.StopMusic();

        encounterManager.SetCurrentEncounter(node.Encounter);
        encounterManager.StartEncounter();
    }

    private bool IsNodeSelectable(LevelNode node)
    {
        return node != null &&
               node.IsUnlocked &&
               !node.IsCompleted &&
               node.Encounter != null;
    }

    private void SelectRoute(LevelNode selectedNode)
    {
        if (selectedNode == null)
            return;

        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node == null ||
                    node == selectedNode ||
                    node.IsCompleted)
                {
                    continue;
                }

                node.IsUnlocked = false;
                UpdateIconState(node);
            }
        }

        selectedNode.IsUnlocked = true;
        UpdateIconState(selectedNode);
    }

    private void HandleEncounterVictory(
        EncounterDefinition completedEncounter)
    {
        if (currentNode == null)
            return;

        bool isBoss =
            currentWorld != null &&
            (currentNode.Encounter == currentWorld.bossEncounter ||
             completedEncounter == currentWorld.bossEncounter);

        bool isFinalNode = currentNode.Row >= mapNodes.Count - 1;

        // Set before CompleteCurrentNode saves, so the save owes the reward.
        pendingUpgradeReward = true;
        pendingBossReward = isBoss;

        CompleteCurrentNode();

        runCompletePending = isFinalNode;

        // Beating the game unlocks the class's other loadout for good.
        if (isFinalNode && GameSession.Instance != null)
        {
            SquadSO squad = GameSession.Instance.SelectedSquad;

            if (squad != null && squad.UnlockAfterFinalBoss())
                newUnlock = squad.RewardName;
        }

        if (isFinalNode && GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindFirstObjectByType<UpgradeChoiceUI>();

        if (victoryManager == null)
            victoryManager = FindFirstObjectByType<VictoryManager>();

        if (victoryManager != null)
            victoryManager.SetContinueButtonInteractable(true);
    }

    public void OnReturnedToMap()
    {
        ShowMap();

        // The level may have left the camera zoomed in; go back to
        // the zoom the map had when the scene first opened.
        cameraMoveScript mapCamera = FindFirstObjectByType<cameraMoveScript>();

        if (mapCamera != null)
            mapCamera.ReturnToMapZoom();

        ShowPendingReward();
    }

    // Shows the ring or artifact choice the player has won and not picked yet.
    private void ShowPendingReward()
    {
        if (!pendingUpgradeReward)
            return;

        pendingUpgradeReward = false;
        rewardChoiceOpen = true;

        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindFirstObjectByType<UpgradeChoiceUI>();

        if (upgradeChoiceUI == null)
        {
            OnRewardSelected();
            return;
        }

        if (pendingBossReward)
            upgradeChoiceUI.ShowArtifactChoices(OnRewardSelected);
        else
            upgradeChoiceUI.ShowRingChoices(OnRewardSelected);
    }

    private void OnRewardSelected()
    {
        rewardChoiceOpen = false;

        if (runCompletePending)
        {
            runCompletePending = false;
            pendingBossReward = false;
            CompleteRun();
            return;
        }

        if (victoryManager == null)
            victoryManager = FindFirstObjectByType<VictoryManager>();

        if (victoryManager != null)
            victoryManager.SetContinueButtonInteractable(true);

        pendingBossReward = false;

        SaveMap();
    }

    private string newUnlock;

    private void CompleteRun()
    {
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        GameStateManager gameStateManager =
            FindFirstObjectByType<GameStateManager>();

        if (gameStateManager != null)
            gameStateManager.RunCompleted();

        string message = "You cleared the final encounter.";

        if (!string.IsNullOrEmpty(newUnlock))
            message += "\nUnlocked: " + newUnlock + ".";

        newUnlock = null;

        RunCompleteUI.Show(
            "Run complete",
            message,
            "Main menu",
            RunFlow.ReturnToMainMenu
        );
    }

    private void CompleteCurrentNode()
    {
        if (currentNode == null)
            return;

        LevelNode completedNode = currentNode;

        completedNode.IsCompleted = true;
        completedNode.IsUnlocked = false;

        UpdateIconState(completedNode);

        foreach (LevelNode nextNode in completedNode.NextNodes)
        {
            if (nextNode != null && !nextNode.IsCompleted)
                UnlockNode(nextNode);
        }

        currentNode = null;
        SaveMap();
    }

    public void HideMap()
    {
        SetWorldNameVisible(false);

        if (mapCanvas != null)
        {
            mapCanvas.SetActive(false);
        }
        else
        {
            if (iconParent != null)
                iconParent.gameObject.SetActive(false);

            if (lineParent != null)
                lineParent.gameObject.SetActive(false);
        }

        SetupMusicManager();

        if (musicManager != null)
            musicManager.StopMusic();
    }

    public void ShowMap()
    {
        if (mapCanvas != null)
        {
            mapCanvas.SetActive(true);
        }
        else
        {
            if (iconParent != null)
                iconParent.gameObject.SetActive(true);

            if (lineParent != null)
                lineParent.gameObject.SetActive(true);
        }

        SetWorldNameVisible(true);

        SetupMusicManager();

        if (musicManager != null)
            musicManager.PlayMapMusic();
    }

    public void ToggleMap()
    {
        bool visible = mapCanvas != null
            ? mapCanvas.activeSelf
            : iconParent != null && iconParent.gameObject.activeSelf;

        if (visible)
            HideMap();
        else
            ShowMap();
    }

    private LevelNode FindNode(Transform target)
    {
        if (target == null)
            return null;

        foreach (List<LevelNode> row in mapNodes)
        {
            foreach (LevelNode node in row)
            {
                if (node != null && node.Transform == target)
                    return node;
            }
        }

        return null;
    }

    private void UpdateIconState(LevelNode node)
    {
        if (node == null || node.Transform == null)
            return;

        IconBehav icon = node.Transform.GetComponent<IconBehav>();

        if (icon != null)
            icon.SetNodeState(node.IsUnlocked, node.IsCompleted);

        SpriteRenderer sprite =
            node.Transform.GetComponent<SpriteRenderer>();

        if (sprite != null)
        {
            sprite.sortingLayerName = iconSortingLayerName;

            sprite.sortingOrder = node.IsCompleted
                ? completedIconSortingOrder
                : node.IsUnlocked
                    ? unlockedIconSortingOrder
                    : lockedIconSortingOrder;
        }

        Transform iconTransform =
            node.Transform.Find("MapIconImage");

        if (iconTransform != null)
        {
            Image mapIconImage = iconTransform.GetComponent<Image>();

            if (mapIconImage != null)
            {
                Sprite encounterSprite = defaultNodeIcon;

                if (node.Encounter != null &&
                    node.Encounter.mapNodeIcon != null)
                {
                    encounterSprite = node.Encounter.mapNodeIcon;
                }

                mapIconImage.sprite = encounterSprite;
            }
        }

        StyleNodeIcon(node);
    }

    // Waymark look for map nodes: the MapBG disc (Waymark sprite in the
    // MapICON prefab) and icon are bright and bigger on the level you can
    // play next, muted green with the cleared mark once beaten, and
    // see-through and smaller while locked. The boss shows its crown.
    [Header("Map Icon Style")]
    [Tooltip("Shown instead of the level icon once a level is cleared.")]
    [SerializeField] private Sprite clearedNodeIcon;

    private void StyleNodeIcon(LevelNode node)
    {
        Transform background = node.Transform.Find("MapBG");
        Transform picture = node.Transform.Find("MapIconImage");

        if (background == null || picture == null ||
            !background.TryGetComponent(out Image disk) ||
            !picture.TryGetComponent(out Image icon))
            return;

        bool active = node.IsUnlocked && !node.IsCompleted;

        disk.rectTransform.localScale = Vector3.one * (active ? 1.14f : 0.91f);
        disk.rectTransform.anchoredPosition =
            new Vector2(0f, 14f / Mathf.Max(0.01f, node.Transform.localScale.x));
        icon.rectTransform.anchoredPosition = disk.rectTransform.anchoredPosition;
        disk.color = active
            ? Color.white
            : node.IsCompleted
                ? (Color)new Color32(145, 151, 114, 255)
                : new Color32(157, 145, 142, 128);

        icon.rectTransform.localScale =
            Vector3.one * (active ? 0.66f : 0.54f);
        icon.preserveAspect = true;
        icon.color = active || node.IsCompleted
            ? Color.white
            : new Color(0.86f, 0.77f, 0.72f, 0.82f);

        if (node.IsCompleted && clearedNodeIcon != null)
            icon.sprite = clearedNodeIcon;

        Transform crown = node.Transform.Find("Crown");

        if (crown != null)
            crown.gameObject.SetActive(
                node.Encounter != null && node.Encounter == bossEncounter);
    }

    private LevelNode GetClosestNode(
        LevelNode target,
        List<LevelNode> pool)
    {
        if (target == null || pool == null || pool.Count == 0)
            return null;

        LevelNode closest = null;
        float minDistanceSqr = float.MaxValue;

        foreach (LevelNode candidate in pool)
        {
            if (candidate == null)
                continue;

            float distanceSqr =
                (target.Position - candidate.Position).sqrMagnitude;

            if (distanceSqr < minDistanceSqr)
            {
                minDistanceSqr = distanceSqr;
                closest = candidate;
            }
        }

        return closest;
    }

    private void ClearMap()
    {
        if (iconParent != null)
        {
            for (int i = iconParent.childCount - 1; i >= 0; i--)
            {
                Transform child = iconParent.GetChild(i);

                if (child != null)
                    Destroy(child.gameObject);
            }
        }

        foreach (Image line in linePool)
        {
            if (line != null)
                line.gameObject.SetActive(false);
        }

        mapNodes.Clear();
        currentNode = null;
        mapGenerated = false;
    }

    public List<List<LevelNode>> GetMapNodes()
    {
        return mapNodes;
    }

    public LevelNode GetCurrentNode()
    {
        return currentNode;
    }

    public bool IsMapGenerated()
    {
        return mapGenerated;
    }

    public bool IsNodeUnlocked(int row, int column)
    {
        if (row < 0 || row >= mapNodes.Count ||
            column < 0 || column >= mapNodes[row].Count)
        {
            return false;
        }

        return mapNodes[row][column] != null &&
               mapNodes[row][column].IsUnlocked;
    }

    public bool IsMapVisible()
    {
        if (mapCanvas != null)
            return mapCanvas.activeSelf;

        return iconParent != null &&
               iconParent.gameObject.activeSelf;
    }

    public void RegenerateMap()
    {
        GenerateMap();
    }

    private void SetupMusicManager()
    {
        if (musicManager == null)
            musicManager = FindFirstObjectByType<musicManager>();
    }
}
