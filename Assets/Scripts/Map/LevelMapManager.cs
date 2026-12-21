
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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

    [Header("Map Music")]
    [SerializeField] private musicManager musicManager;

    [Header("Map Parents")]
    [SerializeField] private Transform iconParent;
    [SerializeField] private Transform lineParent;

    [Header("Map Canvas")]
    [SerializeField] private GameObject mapCanvas;
    [SerializeField] private Image mapPaper;
    [SerializeField] private Image mapTable;
    // The header + route notes object in the scene ("Region").
    [SerializeField] private CampaignMapView mapView;
    private bool mapViewReady;
    private bool mapLayoutReady;

    [Header("Prefabs")]
    [SerializeField] private GameObject iconPrefab;
    [SerializeField] private GameObject linePrefab;

    [Header("Default Node Icon")]
    [SerializeField] private Sprite defaultNodeIcon;

    [Header("Boss Icon Size")]
    [SerializeField, Min(0.1f)]
    private float bossIconScale = 1.2f;

    [Header("Encounters")]
    [SerializeField] private EncounterDefinition startEncounter;
    [SerializeField] private List<EncounterDefinition> normalEncounters = new List<EncounterDefinition>();
    [SerializeField] private List<EncounterDefinition> eliteEncounters = new List<EncounterDefinition>();
    [SerializeField] private EncounterDefinition bossEncounter;

    [Header("Encounter Selection")]
    [SerializeField] private bool allowEncounterRepeats = true;

    [Header("Difficulty Progression")]
    [Tooltip("Number of rows containing Easy encounters.")]
    [Min(0)]
    [SerializeField] private int easyRows = 2;

    [Tooltip("Number of rows containing Medium encounters.")]
    [Min(0)]
    [SerializeField] private int mediumRows = 3;

    [Tooltip("Number of rows containing Hard encounters.")]
    [Min(0)]
    [SerializeField] private int hardRows = 2;

    [Header("Map Settings")]
    [SerializeField] private int rows = 8;
    [SerializeField] private int minNodesPerRow = 2;
    [SerializeField] private int maxNodesPerRow = 4;
    [SerializeField] private float maxRandomOffset = 0.4f;
    [SerializeField] private float spawnHeightOffset = 0f;

    [Header("Minimum Node Distance")]
    [SerializeField] private float minNodeDistance = 1.5f;
    [SerializeField] private int maxPositionAttempts = 30;

    [Header("2D World Spacing")]
    [SerializeField] private float horizontalSpacing = 2.5f;
    [SerializeField] private float verticalSpacing = 2f;
    [SerializeField] private float spawnWidthOffset = 0f;

    [Header("Image Connection Settings")]
    [SerializeField] private float lineWidth = 0.08f;
    [SerializeField] private float lineEndPadding = 0.15f;
    [SerializeField] private bool centerLine = true;

    [Header("Icon Sorting")]
    [SerializeField] private string iconSortingLayerName = "Default";
    [SerializeField] private int lockedIconSortingOrder = 1;
    [SerializeField] private int unlockedIconSortingOrder = 2;
    [SerializeField] private int completedIconSortingOrder = 1;

    [Header("Map Visibility")]
    [SerializeField] private bool hideMapDuringEncounter = true;

    [Header("Upgrade Rewards")]
    [SerializeField] private UpgradeChoiceUI upgradeChoiceUI;
    [SerializeField] private VictoryManager victoryManager;

    [Header("Squad Save / Load")]
    [SerializeField] private SquadSO[] availableSquads;

    private readonly List<List<LevelNode>> mapNodes = new List<List<LevelNode>>();
    private readonly List<Image> linePool = new List<Image>();

    private LevelNode currentNode;
    private bool mapGenerated;

    // Number of playable worlds in the list below (at least 1).
    public static int WorldCount { get; private set; } = 1;

    [Header("World progression")]
    [SerializeField] private CampaignWorld[] worlds;
    private CampaignWorld world;
    private int worldIndex;
    private MapReward pendingReward;
    private bool rewardOpen;
    private bool runCompletePending;
    private string newUnlock;

    public int WorldIndex => worldIndex;
    public CampaignWorld CurrentWorld => world;
    public MapReward PendingReward => pendingReward;

    private void SelectWorld(int index)
    {
        worldIndex = Mathf.Clamp(index, 0, WorldCount - 1);
        world = worlds != null && worldIndex < worlds.Length ? worlds[worldIndex] : null;
        if (world == null || !world.IsPlayable())
        {
            // Keep the original inspector setup usable in standalone test scenes.
            world = null;
            return;
        }

        rows = world.Rows;
        startEncounter = world.entrance;
        bossEncounter = world.boss;
    }

    private void Start()
    {
        int playableWorlds = 0;
        if (worlds != null)
        {
            foreach (var candidate in worlds)
            {
                if (candidate == null || !candidate.IsPlayable())
                    break;
                playableWorlds++;
            }
        }
        WorldCount = Mathf.Max(1, playableWorlds);

        SelectWorld(0);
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
        IconBehav.InteractionChanged += SetNotesVisible;
    }

    private void OnDisable()
    {
        EncounterManager.OnEncounterVictory -= HandleEncounterVictory;
        IconBehav.InteractionChanged -= SetNotesVisible;
    }

    // ========================================================
    // LOAD OR GENERATE
    // ========================================================

    private void SetNotesVisible(bool interactable)
    {
        if (mapViewReady) mapView.SetVisible(interactable);
    }

    public bool Inspect(IconBehav marker, bool focused)
    {
        if (!mapViewReady)
            return false;
        mapView.Inspect(marker, focused);
        return true;
    }

    private void PreparePaper()
    {
        if (mapCanvas == null || mapPaper == null || mapTable == null ||
            world == null || mapNodes.Count < 2 ||
            mapNodes[0].Count == 0 || mapNodes[^1].Count == 0)
            return;

        if (!mapLayoutReady)
        {
            // The map and hand must not follow the combat camera when it
            // pans to a selected unit, zooms or returns from another fight.
            RuntimeUI.FitGameOverlay(mapCanvas.GetComponent<Canvas>(), 20);
            var root = mapCanvas.transform;
            RuntimeUI.Place(mapTable.rectTransform, root, Vector2.zero, Vector2.zero);
            RuntimeUI.Stretch(mapTable.rectTransform);
            mapTable.rectTransform.SetAsFirstSibling();
            mapTable.sprite = null;
            mapTable.color = new Color32(68, 34, 29, 255);
            mapTable.raycastTarget = true;
            RuntimeUI.Place(mapPaper.rectTransform, root, Vector2.zero, new Vector2(1584, 878));
            mapPaper.raycastTarget = false;
            mapLayoutReady = true;
        }

        mapPaper.color = world.paperTint;
        Vector2 center = (mapNodes[0][0].Position + mapNodes[^1][0].Position) * 0.5f;
        RuntimeUI.Place((RectTransform)lineParent, mapCanvas.transform, -center, new Vector2(100, 100));
        RuntimeUI.Place((RectTransform)iconParent, mapCanvas.transform, -center, new Vector2(100, 100));
        lineParent.SetAsLastSibling();
        iconParent.SetAsLastSibling();

        if (mapView == null)
            mapView = FindFirstObjectByType<CampaignMapView>(FindObjectsInactive.Include);
        mapViewReady = mapView != null;
        if (mapViewReady)
            mapView.Setup(world, worldIndex, WorldCount);
        RefreshRoute();
    }

    private void RefreshRoute()
    {
        DrawLines2D();
        if (mapViewReady) mapView.Refresh(mapNodes);
        SetNotesVisible(!IconBehav.InteractionBlocked && pendingReward == MapReward.None);
    }

    private void LoadMapOrGenerate()
    {
        if (!LoadMap())
            GenerateMap();
    }

    // ========================================================
    // MAP GENERATION
    // ========================================================

    [ContextMenu("Regenerate Map")]
    public void GenerateMap() => BuildMap(true);

    private void BuildMap(bool reveal)
    {
        ClearMap();

        if (!ValidateMapSettings())
            return;

        SpawnNodes();
        GeneratePaths();
        UnlockStartNode();
        PreparePaper();
        if (!mapViewReady)
            DrawLines2D();

        mapGenerated = true;

        if (reveal)
            ShowMap();

        GameSession session = GameSession.Instance;

        if (session != null)
            session.NewRunMapGenerated();

        if (session == null || !session.StartingUpgradePending)
            SaveMap();
    }

    private bool ValidateMapSettings()
    {
        if (iconPrefab == null || linePrefab == null ||
            iconParent == null || lineParent == null)
            return false;

        rows = Mathf.Max(2, rows);
        minNodesPerRow = Mathf.Max(1, minNodesPerRow);
        maxNodesPerRow = Mathf.Max(minNodesPerRow, maxNodesPerRow);

        easyRows = Mathf.Max(0, easyRows);
        mediumRows = Mathf.Max(0, mediumRows);
        hardRows = Mathf.Max(0, hardRows);

        lineWidth = Mathf.Max(0.001f, lineWidth);
        lineEndPadding = Mathf.Max(0f, lineEndPadding);
        minNodeDistance = Mathf.Max(0f, minNodeDistance);
        maxPositionAttempts = Mathf.Max(1, maxPositionAttempts);

        return true;
    }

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

            List<EncounterDefinition> options = null;
            if (world != null && row > 0 && row < rows - 1)
            {
                options = new List<EncounterDefinition>(world.forks[row - 1].choices);
                countInRow = Mathf.Min(countInRow, options.Count);
            }

            for (int column = 0; column < countInRow; column++)
            {
                Vector2 position = GetValidNodePosition(
                    baseOrigin,
                    row,
                    column,
                    countInRow,
                    currentRow
                );

                EncounterDefinition encounter;
                if (options != null)
                {
                    int choice = Random.Range(0, options.Count);
                    encounter = options[choice];
                    options.RemoveAt(choice);
                }
                else
                {
                    encounter = GetEncounterForNode(row);
                }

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
        {
            icon.transform.localScale *= bossIconScale;
        }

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

    // ========================================================
    // NODE POSITIONING
    // ========================================================

    private Vector2 GetValidNodePosition(
       Vector2 baseOrigin,
       int row,
       int column,
       int countInRow,
       List<LevelNode> currentRow)
    {
        // Horizontal progression: row determines X.
        float x = row * verticalSpacing;

        // Nodes are distributed vertically within each progression column.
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
                    return false;
            }
        }

        foreach (LevelNode node in currentRow)
        {
            if (node != null &&
                (position - node.Position).sqrMagnitude < minDistanceSqr)
                return false;
        }

        return true;
    }

    // ========================================================
    // NODE ICON
    // ========================================================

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

        // Search normal encounters.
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

        // Search elite encounters too.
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
        // First row always uses the starting encounter.
        if (row == 0)
            return startEncounter;

        // Last row always uses the boss encounter.
        if (row == rows - 1)
            return bossEncounter;

        Difficulty difficulty = GetDifficultyForRow(row);

        List<EncounterDefinition> pool =
            GetEncounterPool(difficulty);

        // Fallback if no encounters exist for this difficulty.
        if (pool == null || pool.Count == 0)
        {
            Debug.LogWarning(
                "No encounters found for difficulty: " +
                difficulty +
                ". Check your EncounterDefinition assets."
            );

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

    private EncounterDefinition ResolveEncounter(SavedNode node, int lastRow)
    {
        // Old saves only stored the title. In those builds both the boss
        // and the beacon were called "New Encounter".
        bool Matches(EncounterDefinition encounter)
        {
            if (encounter == null)
                return false;

            if (!string.IsNullOrEmpty(node.encounterId))
                return encounter.SaveId == node.encounterId;

            if (node.encounterName == "New Encounter")
                return node.row == lastRow ? encounter == bossEncounter : encounter.SaveId == "beacon1";

            if (node.encounterName == "Circle")
                return encounter.SaveId == "ForrestSurvival";

            return encounter.encounterName == node.encounterName;
        }

        if (Matches(startEncounter))
            return startEncounter;
        if (Matches(bossEncounter))
            return bossEncounter;

        if (world != null)
            foreach (var fork in world.forks)
                foreach (var choice in fork.choices)
                    if (Matches(choice))
                        return choice;

        // Preserve the old world-one routes from pre-campaign saves.
        foreach (var encounter in normalEncounters)
            if (Matches(encounter))
                return encounter;
        foreach (var encounter in eliteEncounters)
            if (Matches(encounter))
                return encounter;

        return null;
    }

    // ========================================================
    // SQUAD SAVE / LOAD
    // ========================================================

    private string GetSelectedSquadId()
    {
        if (GameSession.Instance == null)
            return "";

        SquadSO squad = GameSession.Instance.GetSelectedSquad();

        return squad != null ? squad.squadId : "";
    }

    private void RestoreSelectedSquad(string squadId, string petName, bool alternate)
    {
        if (string.IsNullOrEmpty(squadId) ||
            availableSquads == null ||
            GameSession.Instance == null)
            return;

        foreach (SquadSO squad in availableSquads)
        {
            if (squad != null && squad.squadId == squadId)
            {
                GameSession.Instance.RestoreSelectedSquad(squad, petName, alternate);
                if (UpdateManager.Instance != null)
                    UpdateManager.Instance.UseSquad(squad);
                return;
            }
        }
    }

    // ========================================================
    // SAVE MAP
    // ========================================================

    public void SaveMap()
    {
        if (GameSaverScript.Instance == null)
            return;

        if (!mapGenerated)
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
        saveData.worldIndex = worldIndex;
        saveData.pendingReward = pendingReward;
        if (GameSession.Instance != null)
        {
            saveData.petName = GameSession.Instance.PetName;
            saveData.alternateLoadout = GameSession.Instance.AlternateLoadout;
        }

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
                encounterId = node.Encounter != null ? node.Encounter.SaveId : "",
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
                    savedNode.nextNodes.Add(index);
            }

            saveData.nodes.Add(savedNode);
        }

        // Both managers own the current run. Re-reading the old file here
        // would copy the previous hero's health into a brand new game.
        if (UpdateManager.Instance != null)
            saveData.purchasedUpgradeIds = UpdateManager.Instance.GetPurchasedUpgradeIds();

        if (playerData != null)
            saveData.playerHealth = playerData.HealthForSave;

        saveData.runStats = RunStats.ToSaveList();
        GameSaverScript.Instance.SaveGame(saveData);
    }

    // ========================================================
    // LOAD MAP
    // ========================================================

    public bool LoadMap()
    {
        if (GameSaverScript.Instance == null)
            return false;

        GameSaveData data = GameSaverScript.Instance.LoadGame();

        if (data == null || data.nodes == null || data.nodes.Count == 0)
            return false;

        SelectWorld(data.worldIndex);
        pendingReward = data.pendingReward;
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
                continue;

            EncounterDefinition encounter =
                ResolveEncounter(savedNode, maxRow);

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
                continue;

            foreach (int nextIndex in savedNode.nextNodes)
            {
                if (nextIndex >= 0 &&
                    nextIndex < loadedNodes.Length)
                    AddConnection(loadedNodes[i], loadedNodes[nextIndex]);
            }
        }

        PreparePaper();
        if (!mapViewReady)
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

        if (pendingReward != MapReward.None)
            StartCoroutine(ResumeReward());
        return true;
    }

    private System.Collections.IEnumerator ResumeReward()
    {
        yield return null;
        OnReturnedToMap();
    }

    // ========================================================
    // PATH GENERATION
    // ========================================================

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

            // Give every current node at least one connection.
            for (int i = 0; i < current.Count; i++)
            {
                int targetIndex = GetPrimaryTargetIndex(
                    i,
                    current.Count,
                    next.Count
                );

                AddConnection(current[i], next[targetIndex]);
            }

            // Add occasional alternative routes.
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

            // Ensure every node in the next column has an incoming connection.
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
            from.NextNodes.Add(to);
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

    // ========================================================
    // LINE DRAWING
    // ========================================================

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

                    if (line == null)
                        continue;

                    bool traveled = node.IsCompleted && nextNode.IsCompleted;
                    bool available = node.IsCompleted && nextNode.IsUnlocked;
                    line.color = traveled ? new Color32(38, 95, 74, 255) :
                        available ? new Color32(161, 67, 25, 255) :
                        new Color32(90, 50, 37, 104);
                    SetupLineImage(line, node.Position + Vector2.up * 14,
                        nextNode.Position + Vector2.up * 14);
                    if (traveled || available)
                        line.rectTransform.sizeDelta += Vector2.up * 3;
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

        rect.localRotation = Quaternion.Euler(
            0f,
            0f,
            angle
        );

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
    // ========================================================
    // START NODE
    // ========================================================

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

    // ========================================================
    // NODE SELECTION
    // ========================================================

    public bool SetCurrentNode(IconBehav icon)
    {
        if (icon == null)
            return false;

        LevelNode node = FindNode(icon.transform);

        if (!IsNodeSelectable(node))
            return false;

        SelectRoute(node);
        currentNode = node;
        SaveMap();
        return true;
    }

    public void HandleNodeClicked(IconBehav icon)
    {
        if (icon == null)
            return;

        LevelNode node = FindNode(icon.transform);

        if (!IsNodeSelectable(node))
            return;

        EncounterManager encounterManager =
            FindAnyObjectByType<EncounterManager>();

        if (encounterManager == null ||
            encounterManager.IsEncounterRunning())
            return;

        SelectRoute(node);
        currentNode = node;

        SaveMap();

        // Hide the map if configured.
        if (hideMapDuringEncounter)
            HideMap();

        // Always stop map music when entering an encounter.
        SetupMusicManager();

        if (musicManager != null)
            musicManager.StopMusic();

        encounterManager.SetCurrentEncounter(node.Encounter);
        encounterManager.StartEncounter();
    }

    private bool IsNodeSelectable(LevelNode node)
    {
        return pendingReward == MapReward.None && !runCompletePending &&
               node != null &&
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
                    continue;

                node.IsUnlocked = false;
                UpdateIconState(node);
            }
        }

        selectedNode.IsUnlocked = true;
        UpdateIconState(selectedNode);
    }

    // ========================================================
    // VICTORY AND REWARDS
    // ========================================================

    private void HandleEncounterVictory(
        EncounterDefinition completedEncounter)
    {
        if (currentNode == null)
            return;

        if (completedEncounter != currentNode.Encounter)
            return;

        bool isBoss = currentNode.Row == mapNodes.Count - 1 && completedEncounter == bossEncounter;
        CompleteCurrentNode();

        if (isBoss && (world == null || worldIndex == WorldCount - 1))
        {
            runCompletePending = true;
            var squad = GameSession.Instance != null ? GameSession.Instance.SelectedSquad : null;
            if (world != null && worldIndex == WorldCount - 1 &&
                squad != null && squad.UnlockAfterFinalBoss())
                newUnlock = squad.RewardName;

            if (GameSaverScript.Instance != null)
                GameSaverScript.Instance.DeleteSave();
        }
        else if (isBoss)
        {
            // Checkpoint the new route before leaving the victory screen, with
            // the artifact still owed. Do not reset the party or its upgrades.
            pendingReward = MapReward.Artifact;
            SelectWorld(worldIndex + 1);
            if (PlayerDataManager.Instance != null)
                PlayerDataManager.Instance.FullHeal();
            BuildMap(false);
        }
        else
        {
            pendingReward = MapReward.Ring;
            SaveMap();
        }

        if (victoryManager == null)
            victoryManager = FindAnyObjectByType<VictoryManager>();
        if (victoryManager != null)
            victoryManager.SetContinueButtonInteractable(true);
    }

    public void OnReturnedToMap()
    {
        // Zoom the camera back out to the whole map, as it was when the
        // game scene was first entered.
        cameraMoveScript mapCamera = FindFirstObjectByType<cameraMoveScript>();
        if (mapCamera != null)
            mapCamera.ReturnToMapZoom();

        if (runCompletePending)
        {
            runCompletePending = false;
            CompleteRun();
            return;
        }

        if (rewardOpen || pendingReward == MapReward.None)
            return;

        rewardOpen = true;
        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindAnyObjectByType<UpgradeChoiceUI>();

        if (upgradeChoiceUI == null)
            OnRewardSelected();
        else if (pendingReward == MapReward.Artifact)
            upgradeChoiceUI.ShowArtifactChoices(OnRewardSelected);
        else
            upgradeChoiceUI.ShowRingChoices(OnRewardSelected);
    }

    private void OnRewardSelected()
    {
        pendingReward = MapReward.None;
        rewardOpen = false;
        SetNotesVisible(true);
        if (victoryManager != null)
            victoryManager.SetContinueButtonInteractable(true);
        SaveMap();
    }

    private void CompleteRun()
    {
        if (mapViewReady) mapView.HideForEndScreen();
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        GameStateManager gameStateManager =
            FindAnyObjectByType<GameStateManager>();

        if (gameStateManager != null)
            gameStateManager.RunCompleted();

        RunCompleteUI.Show(
            "Run complete",
            string.IsNullOrEmpty(newUnlock) ? "The road ends at the Bone March." :
                "Unlocked " + newUnlock + " for your next run.",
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
        RefreshRoute();
    }

    // ========================================================
    // MAP VISIBILITY
    // ========================================================

    public void HideMap()
    {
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
        UIManager.ClearSelection();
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

    // ========================================================
    // FIND NODE
    // ========================================================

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

    // ========================================================
    // UPDATE ICON
    // ========================================================

    private void UpdateIconState(LevelNode node)
    {
        if (node == null || node.Transform == null)
            return;

        IconBehav icon = node.Transform.GetComponent<IconBehav>();

        if (icon != null)
            icon.SetNodeState(node.IsUnlocked, node.IsCompleted);

        // Keep SpriteRenderer sorting if your prefab uses one.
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

        // Only update MapIconImage.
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
                if (world != null)
                    CampaignMapView.StyleNode(node, node.Encounter == bossEncounter);
            }
        }
    }

    // ========================================================
    // CLOSEST NODE
    // ========================================================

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

    // ========================================================
    // CLEAR MAP
    // ========================================================

    private void ClearMap()
    {
        if (iconParent != null)
        {
            for (int i = iconParent.childCount - 1; i >= 0; i--)
            {
                Transform child = iconParent.GetChild(i);

                if (child != null)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }
        }

        foreach (Image line in linePool)
        {
            if (line != null)
                line.gameObject.SetActive(false);
        }

        mapViewReady = false;
        mapNodes.Clear();
        currentNode = null;
        mapGenerated = false;
    }

    // ========================================================
    // GETTERS
    // ========================================================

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
            return false;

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
            musicManager = FindAnyObjectByType<musicManager>();
    }

}
