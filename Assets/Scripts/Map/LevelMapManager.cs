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

    public LevelNode(Transform transform, Vector2 position, int row, int column, EncounterDefinition encounter)
    {
        Transform = transform;
        Position = position;
        Row = row;
        Column = column;
        Encounter = encounter;
    }
}

// The run map: builds rows of level nodes from the current WorldSO,
// links them into routes, saves / loads them, and hands the clicked
// level to the EncounterManager.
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

    [Header("Route Notes")]
    [Tooltip("Shows the hovered level's name. Back to its own text when nothing is hovered.")]
    [SerializeField] private TMP_Text routeNotesTitle;
    [Tooltip("Shows the hovered level's objective and description.")]
    [SerializeField] private TMP_Text routeNotesBody;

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

    // Waymark look for map nodes: the MapBG disc (Waymark sprite in the
    // MapICON prefab) and icon are bright and bigger on the level you can
    // play next, muted green with the cleared mark once beaten, and
    // see-through and smaller while locked. The boss shows its crown.
    [Header("Map Icon Style")]
    [Tooltip("Shown instead of the level icon once a level is cleared.")]
    [SerializeField] private Sprite clearedNodeIcon;

    // ---------------------------------------------------------------
    // World settings (all read from the current WorldSO)

    private bool HasWorld => currentWorld != null;

    private Sprite defaultNodeIcon => HasWorld ? currentWorld.defaultNodeIcon : null;
    private float bossIconScale => HasWorld ? Mathf.Max(0.1f, currentWorld.bossIconScale) : 1.2f;
    private EncounterDefinition startEncounter => HasWorld ? currentWorld.startEncounter : null;
    private List<EncounterDefinition> normalEncounters => HasWorld ? currentWorld.normalEncounters : null;
    private List<EncounterDefinition> eliteEncounters => HasWorld ? currentWorld.eliteEncounters : null;
    private EncounterDefinition bossEncounter => HasWorld ? currentWorld.bossEncounter : null;
    private bool allowEncounterRepeats => HasWorld && currentWorld.allowEncounterRepeats;
    private int easyRows => HasWorld ? Mathf.Max(0, currentWorld.easyRows) : 0;
    private int mediumRows => HasWorld ? Mathf.Max(0, currentWorld.mediumRows) : 0;
    private int rows => HasWorld ? Mathf.Max(2, currentWorld.rows) : 2;
    private int minNodesPerRow => HasWorld ? Mathf.Max(1, currentWorld.minNodesPerRow) : 1;
    private int maxNodesPerRow => HasWorld ? Mathf.Max(minNodesPerRow, currentWorld.maxNodesPerRow) : minNodesPerRow;
    private float maxRandomOffset => HasWorld ? Mathf.Max(0f, currentWorld.maxRandomOffset) : 0f;
    private float spawnHeightOffset => HasWorld ? currentWorld.spawnHeightOffset : 0f;
    private float minNodeDistance => HasWorld ? Mathf.Max(0f, currentWorld.minNodeDistance) : 0f;
    private int maxPositionAttempts => HasWorld ? Mathf.Max(1, currentWorld.maxPositionAttempts) : 1;
    private float horizontalSpacing => HasWorld ? currentWorld.horizontalSpacing : 2.5f;
    private float verticalSpacing => HasWorld ? currentWorld.verticalSpacing : 2f;
    private float spawnWidthOffset => HasWorld ? currentWorld.spawnWidthOffset : 0f;
    private float lineWidth => HasWorld ? Mathf.Max(0.001f, currentWorld.lineWidth) : 0.08f;
    private float lineEndPadding => HasWorld ? Mathf.Max(0f, currentWorld.lineEndPadding) : 0f;
    private bool centerLine => HasWorld && currentWorld.centerLine;
    private string iconSortingLayerName => HasWorld ? currentWorld.iconSortingLayerName : "Default";
    private int lockedIconSortingOrder => HasWorld ? currentWorld.lockedIconSortingOrder : 1;
    private int unlockedIconSortingOrder => HasWorld ? currentWorld.unlockedIconSortingOrder : 2;
    private int completedIconSortingOrder => HasWorld ? currentWorld.completedIconSortingOrder : 1;
    private bool hideMapDuringEncounter => HasWorld && currentWorld.hideMapDuringEncounter;

    // ---------------------------------------------------------------
    // State

    private readonly List<List<LevelNode>> mapNodes = new List<List<LevelNode>>();
    private readonly List<Image> linePool = new List<Image>();

    private LevelNode currentNode;
    private bool mapGenerated;

    private bool runCompletePending;
    private bool pendingUpgradeReward;
    private bool pendingBossReward;
    private bool rewardChoiceOpen;
    private string newUnlock;

    private string routeNotesDefaultTitle;
    private string routeNotesDefaultBody;
    private bool routeNotesDefaultsSaved;

    private IEnumerable<LevelNode> AllNodes
    {
        get
        {
            foreach (List<LevelNode> row in mapNodes)
            {
                foreach (LevelNode node in row)
                {
                    if (node != null)
                        yield return node;
                }
            }
        }
    }

    // ---------------------------------------------------------------
    // Lifetime

    private void Start()
    {
        if (currentWorld == null)
            return;

        UpdateWorldName();

        GameSession session = GameSession.Instance;

        if (session != null && session.NewRunPending && !session.IsLoadingSavedRun)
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

    // ---------------------------------------------------------------
    // World name and route notes

    private void UpdateWorldName()
    {
        if (worldNameText != null)
            worldNameText.text = currentWorld != null ? currentWorld.worldName : "";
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

    // The level under the mouse, written into the route notes instead of
    // a floating tooltip.
    public void ShowRouteNotes(EncounterDefinition encounter)
    {
        if (encounter == null)
            return;

        if (!routeNotesDefaultsSaved)
        {
            routeNotesDefaultTitle = routeNotesTitle != null ? routeNotesTitle.text : null;
            routeNotesDefaultBody = routeNotesBody != null ? routeNotesBody.text : null;
            routeNotesDefaultsSaved = true;
        }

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

    // ---------------------------------------------------------------
    // Worlds

    public void SelectWorld1() => SetWorldAndGenerate(world1);

    public void SelectWorld2() => SetWorldAndGenerate(world2);

    public void SetWorld(WorldSO world)
    {
        if (world == null)
            return;

        currentWorld = world;
        UpdateWorldName();
    }

    public void SetWorldAndGenerate(WorldSO world)
    {
        if (world == null)
            return;

        SetWorld(world);
        GenerateMap();
    }

    public WorldSO GetCurrentWorld() => currentWorld;

    // ---------------------------------------------------------------
    // Generating

    private void LoadMapOrGenerate()
    {
        if (!LoadMap())
            GenerateMap();
    }

    [ContextMenu("Regenerate Map")]
    public void GenerateMap()
    {
        if (currentWorld == null ||
            iconPrefab == null || linePrefab == null ||
            iconParent == null || lineParent == null)
        {
            return;
        }

        ClearMap();

        SpawnNodes();
        GeneratePaths();
        DrawLines2D();

        if (mapNodes.Count > 0 && mapNodes[0].Count > 0)
            UnlockNode(mapNodes[0][0]);

        mapGenerated = true;

        ShowMap();

        GameSession session = GameSession.Instance;

        if (session != null)
            session.NewRunMapGenerated();

        if (session == null || !session.StartingUpgradePending)
            SaveMap();
    }

    public void RegenerateMap() => GenerateMap();

    private void SpawnNodes()
    {
        Vector2 baseOrigin = (Vector2)transform.position + Vector2.right * spawnHeightOffset;

        for (int row = 0; row < rows; row++)
        {
            List<LevelNode> currentRow = new List<LevelNode>();

            int countInRow = row == 0 || row == rows - 1
                ? 1
                : GameRandom.Range(minNodesPerRow, maxNodesPerRow + 1);

            for (int column = 0; column < countInRow; column++)
            {
                Vector2 position = GetValidNodePosition(baseOrigin, row, column, countInRow, currentRow);
                LevelNode node = CreateNode(row, column, position, GetEncounterForNode(row), false, false);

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

        string encounterName = encounter != null ? encounter.encounterName : "NO_ENCOUNTER";
        icon.name = $"LevelNode_Row{row}_Column{column}_{encounterName}";

        if (icon.TryGetComponent(out RectTransform rect))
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

        if (!icon.TryGetComponent(out IconBehav behaviour))
            behaviour = icon.AddComponent<IconBehav>();

        behaviour.SetMapManager(this);
        behaviour.SetEncounter(encounter);
        behaviour.SetNodeState(isUnlocked, isCompleted);

        LevelNode node = new LevelNode(icon.transform, position, row, column, encounter)
        {
            IsUnlocked = isUnlocked,
            IsCompleted = isCompleted
        };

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
        float y = (column - (countInRow - 1) / 2f) * horizontalSpacing + spawnWidthOffset;

        Vector2 position = baseOrigin + new Vector2(x, y);

        if (row == 0 || row == rows - 1)
            return position;

        for (int attempt = 0; attempt < maxPositionAttempts; attempt++)
        {
            position = baseOrigin + new Vector2(
                x + GameRandom.Range(-maxRandomOffset / 2f, maxRandomOffset / 2f),
                y + GameRandom.Range(-maxRandomOffset, maxRandomOffset));

            if (IsPositionValid(position, currentRow))
                return position;
        }

        return position;
    }

    private bool IsPositionValid(Vector2 position, List<LevelNode> currentRow)
    {
        float minDistanceSqr = minNodeDistance * minNodeDistance;

        foreach (LevelNode node in AllNodes)
        {
            if ((position - node.Position).sqrMagnitude < minDistanceSqr)
                return false;
        }

        foreach (LevelNode node in currentRow)
        {
            if (node != null && (position - node.Position).sqrMagnitude < minDistanceSqr)
                return false;
        }

        return true;
    }

    // ---------------------------------------------------------------
    // Encounters

    private EncounterDefinition GetEncounterForNode(int row)
    {
        if (row == 0)
            return startEncounter;

        if (row == rows - 1)
            return bossEncounter;

        int easyEnd = 1 + easyRows;
        int mediumEnd = easyEnd + mediumRows;

        Difficulty difficulty =
            row < easyEnd ? Difficulty.Easy :
            row < mediumEnd ? Difficulty.Medium :
            Difficulty.Hard;

        List<EncounterDefinition> pool = new List<EncounterDefinition>();
        AddMatching(normalEncounters, difficulty, pool);
        AddMatching(eliteEncounters, difficulty, pool);

        if (pool.Count == 0)
            return null;

        if (allowEncounterRepeats)
            return pool[GameRandom.Range(0, pool.Count)];

        List<EncounterDefinition> unused = pool.FindAll(candidate => !IsEncounterAlreadyUsed(candidate));

        return unused.Count > 0
            ? unused[GameRandom.Range(0, unused.Count)]
            : pool[GameRandom.Range(0, pool.Count)];
    }

    private static void AddMatching(
        List<EncounterDefinition> source,
        Difficulty difficulty,
        List<EncounterDefinition> pool)
    {
        if (source == null)
            return;

        foreach (EncounterDefinition encounter in source)
        {
            if (encounter != null && encounter.difficulty == difficulty)
                pool.Add(encounter);
        }
    }

    private bool IsEncounterAlreadyUsed(EncounterDefinition encounter)
    {
        foreach (LevelNode node in AllNodes)
        {
            if (node.Encounter == encounter)
                return true;
        }

        return false;
    }

    private EncounterDefinition FindEncounterByName(string encounterName)
    {
        if (string.IsNullOrEmpty(encounterName) || currentWorld == null)
            return null;

        if (currentWorld.startEncounter != null && currentWorld.startEncounter.encounterName == encounterName)
            return currentWorld.startEncounter;

        if (currentWorld.bossEncounter != null && currentWorld.bossEncounter.encounterName == encounterName)
            return currentWorld.bossEncounter;

        return FindByName(currentWorld.normalEncounters, encounterName)
            ?? FindByName(currentWorld.eliteEncounters, encounterName);
    }

    private static EncounterDefinition FindByName(List<EncounterDefinition> list, string encounterName)
    {
        if (list == null)
            return null;

        foreach (EncounterDefinition encounter in list)
        {
            if (encounter != null && encounter.encounterName == encounterName)
                return encounter;
        }

        return null;
    }

    // ---------------------------------------------------------------
    // Paths and lines

    private void GeneratePaths()
    {
        for (int row = 0; row < mapNodes.Count - 1; row++)
        {
            List<LevelNode> current = mapNodes[row];
            List<LevelNode> next = mapNodes[row + 1];

            if (current.Count == 0 || next.Count == 0)
                continue;

            for (int i = 0; i < current.Count; i++)
                AddConnection(current[i], next[GetPrimaryTargetIndex(i, current.Count, next.Count)]);

            // Some nodes get a second route to a neighbour.
            for (int i = 0; i < current.Count; i++)
            {
                if (next.Count < 2 || GameRandom.Value > 0.5f)
                    continue;

                int mainTarget = GetPrimaryTargetIndex(i, current.Count, next.Count);
                int direction = GameRandom.Value > 0.5f ? 1 : -1;
                int extraIndex = mainTarget + direction;

                if (extraIndex < 0 || extraIndex >= next.Count)
                    extraIndex = mainTarget - direction;

                if (extraIndex >= 0 && extraIndex < next.Count)
                    AddConnection(current[i], next[extraIndex]);
            }

            // No node is left unreachable.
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

    private static int GetPrimaryTargetIndex(int currentIndex, int currentCount, int nextCount)
    {
        float ratio = (float)currentIndex / Mathf.Max(1, currentCount - 1);

        return Mathf.Clamp(Mathf.RoundToInt(ratio * (nextCount - 1)), 0, nextCount - 1);
    }

    private static void AddConnection(LevelNode from, LevelNode to)
    {
        if (from != null && to != null && !from.NextNodes.Contains(to))
            from.NextNodes.Add(to);
    }

    private static bool HasIncomingConnection(LevelNode target, List<LevelNode> previousRow)
    {
        foreach (LevelNode node in previousRow)
        {
            if (node != null && node.NextNodes.Contains(target))
                return true;
        }

        return false;
    }

    private static LevelNode GetClosestNode(LevelNode target, List<LevelNode> pool)
    {
        if (target == null || pool == null)
            return null;

        LevelNode closest = null;
        float minDistanceSqr = float.MaxValue;

        foreach (LevelNode candidate in pool)
        {
            if (candidate == null)
                continue;

            float distanceSqr = (target.Position - candidate.Position).sqrMagnitude;

            if (distanceSqr < minDistanceSqr)
            {
                minDistanceSqr = distanceSqr;
                closest = candidate;
            }
        }

        return closest;
    }

    private void HideAllLines()
    {
        foreach (Image line in linePool)
        {
            if (line != null)
                line.gameObject.SetActive(false);
        }
    }

    private void DrawLines2D()
    {
        HideAllLines();

        int lineIndex = 0;

        foreach (LevelNode node in AllNodes)
        {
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

    private void SetupLineImage(Image line, Vector2 start, Vector2 end)
    {
        Vector2 direction = end - start;
        float distance = direction.magnitude;

        if (distance <= 0.001f)
        {
            line.gameObject.SetActive(false);
            return;
        }

        Vector2 padding = direction / distance * lineEndPadding;
        Vector2 paddedStart = start + padding;
        Vector2 paddedEnd = end - padding;

        Vector2 finalDirection = paddedEnd - paddedStart;
        float finalDistance = finalDirection.magnitude;

        if (finalDistance <= 0.001f)
        {
            line.gameObject.SetActive(false);
            return;
        }

        RectTransform rect = line.rectTransform;

        rect.anchoredPosition = centerLine ? (paddedStart + paddedEnd) * 0.5f : paddedStart;
        rect.sizeDelta = new Vector2(finalDistance, lineWidth);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(finalDirection.y, finalDirection.x) * Mathf.Rad2Deg);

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

        if (!obj.TryGetComponent(out Image image))
        {
            Destroy(obj);
            return null;
        }

        image.rectTransform.localScale = Vector3.one;
        image.rectTransform.localRotation = Quaternion.identity;
        image.raycastTarget = false;

        linePool.Add(image);

        return image;
    }

    // ---------------------------------------------------------------
    // Save / load

    private void RestoreSelectedSquad(string squadId, string petName = null, bool alternate = false)
    {
        if (string.IsNullOrEmpty(squadId) || GameSession.Instance == null)
            return;

        SquadSO match = null;

        if (availableSquads != null)
        {
            foreach (SquadSO squad in availableSquads)
            {
                if (squad != null && squad.squadId == squadId)
                {
                    match = squad;
                    break;
                }
            }
        }

        // A class that is only in the main menu's list.
        if (match == null)
            match = GameSession.FindSquad(squadId);

        if (match != null)
            GameSession.Instance.RestoreSelectedSquad(match, petName, alternate);
    }

    public void SaveMap()
    {
        if (GameSaverScript.Instance == null || !mapGenerated || currentWorld == null)
            return;

        PlayerDataManager playerData = PlayerDataManager.Instance;

        // A dead hero ends the run (either hero in co-op): nothing to save.
        if (playerData != null && playerData.IsInitialized() && playerData.IsDead())
            return;

        if (playerData != null && GameSession.Instance != null && GameSession.Instance.IsCoop &&
            playerData.IsInitialized(1) && playerData.IsDead(1))
            return;

        GameSaveData saveData = new GameSaveData();
        GameSession session = GameSession.Instance;

        if (session != null)
        {
            SquadSO squad = session.GetSelectedSquad();

            saveData.selectedSquadId = squad != null ? squad.squadId : "";
            saveData.petName = session.PetName;
            saveData.alternateLoadout = session.AlternateLoadout;

            // Local co-op: player 2.
            if (session.IsCoop)
            {
                saveData.coopSquadId = session.CoopSquadAsset != null ? session.CoopSquadAsset.squadId : session.CoopSquad.squadId;
                saveData.coopPetName = session.CoopPetName;
                saveData.coopAlternateLoadout = session.CoopAlternateLoadout;
            }

            saveData.rngSeed = GameRandom.Seed;
            saveData.rngState = GameRandom.State;
        }
        else
        {
            saveData.selectedSquadId = "";
        }

        saveData.worldId = currentWorld.worldId;

        List<LevelNode> allNodes = new List<LevelNode>(AllNodes);
        Dictionary<LevelNode, int> nodeIndices = new Dictionary<LevelNode, int>();

        for (int i = 0; i < allNodes.Count; i++)
            nodeIndices[allNodes[i]] = i;

        foreach (LevelNode node in allNodes)
        {
            SavedNode savedNode = new SavedNode
            {
                row = node.Row,
                column = node.Column,
                x = node.Position.x,
                y = node.Position.y,
                encounterName = node.Encounter != null ? node.Encounter.encounterName : "",
                isUnlocked = node.IsUnlocked,
                isCompleted = node.IsCompleted,
                nextNodes = new List<int>()
            };

            foreach (LevelNode nextNode in node.NextNodes)
            {
                if (nextNode != null && nodeIndices.TryGetValue(nextNode, out int index))
                    savedNode.nextNodes.Add(index);
            }

            saveData.nodes.Add(savedNode);
        }

        GameSaveData previousSave = GameSaverScript.Instance.LoadGame();

        if (UpdateManager.Instance != null)
            saveData.purchasedUpgradeIds = UpdateManager.Instance.GetPurchasedUpgradeIds();
        else if (previousSave?.purchasedUpgradeIds != null)
            saveData.purchasedUpgradeIds = new List<string>(previousSave.purchasedUpgradeIds);

        if (saveData.purchasedUpgradeIds == null)
            saveData.purchasedUpgradeIds = new List<string>();

        if (!string.IsNullOrEmpty(saveData.coopSquadId))
        {
            saveData.coopUpgradeIds = UpdateManager.Instance != null
                ? UpdateManager.Instance.GetPurchasedUpgradeIds(1)
                : new List<string>(previousSave?.coopUpgradeIds ?? new List<string>());

            saveData.coopPlayerHealth = GetPlayerHealthForSave(previousSave, 1);
        }

        saveData.pendingReward = !pendingUpgradeReward && !rewardChoiceOpen
            ? GameSaveData.NoReward
            : pendingBossReward ? GameSaveData.ArtifactReward : GameSaveData.RingReward;

        saveData.playerHealth = GetPlayerHealthForSave(previousSave);
        saveData.runStats = RunStats.ToSaveList();

        GameSaverScript.Instance.SaveGame(saveData);
    }

    private static int GetPlayerHealthForSave(GameSaveData previousSave, int player = 0)
    {
        PlayerDataManager playerData = PlayerDataManager.Instance;

        if (playerData != null && playerData.IsInitialized(player) && playerData.IsAlive(player))
            return playerData.GetHealth(player);

        if (player == 0 && previousSave != null && previousSave.HasPlayerHealth())
            return previousSave.playerHealth;

        if (player == 1 && previousSave != null && previousSave.HasCoopPlayerHealth())
            return previousSave.coopPlayerHealth;

        return GameSaveData.UnknownHealth;
    }

    public bool LoadMap()
    {
        if (GameSaverScript.Instance == null || currentWorld == null)
            return false;

        GameSaveData data = GameSaverScript.Instance.LoadGame();

        // Never load a map that belongs to a different world.
        if (data == null ||
            string.IsNullOrEmpty(data.worldId) ||
            data.worldId != currentWorld.worldId ||
            data.nodes == null ||
            data.nodes.Count == 0)
        {
            return false;
        }

        RestoreSelectedSquad(data.selectedSquadId, data.petName, data.alternateLoadout);

        // Gameplay dice pick up where the save left them.
        if (data.rngState != 0)
        {
            GameRandom.InitState(data.rngSeed);
            GameRandom.State = data.rngState;
        }

        // Local co-op: player 2 (none in a solo or older save).
        GameSession.Instance?.ClearCoop();
        SquadSO coopSquad = GameSession.FindSquad(data.coopSquadId);

        if (coopSquad != null)
            GameSession.Instance?.SetCoopSquad(coopSquad, data.coopPetName, data.coopAlternateLoadout);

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

            if (savedNode == null || savedNode.row < 0 || savedNode.row >= mapNodes.Count)
                continue;

            LevelNode node = CreateNode(
                savedNode.row,
                savedNode.column,
                new Vector2(savedNode.x, savedNode.y),
                FindEncounterByName(savedNode.encounterName),
                savedNode.isUnlocked,
                savedNode.isCompleted);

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

            if (savedNode?.nextNodes == null || loadedNodes[i] == null)
                continue;

            foreach (int nextIndex in savedNode.nextNodes)
            {
                if (nextIndex >= 0 && nextIndex < loadedNodes.Length && loadedNodes[nextIndex] != null)
                    AddConnection(loadedNodes[i], loadedNodes[nextIndex]);
            }
        }

        DrawLines2D();

        mapGenerated = true;
        currentNode = null;

        ShowMap();

        UpdateManager.Instance?.RestorePurchasedUpgrades(data.purchasedUpgradeIds ?? new List<string>());

        if (coopSquad != null)
            UpdateManager.Instance?.RestorePurchasedUpgrades(data.coopUpgradeIds ?? new List<string>(), 1);

        RunStats.LoadFromSave(data.runStats);

        PlayerDataManager.Instance?.RestoreFromSave(
            data.HasPlayerHealth() ? data.playerHealth : 0,
            data.HasCoopPlayerHealth() ? data.coopPlayerHealth : 0);

        GameSession.Instance?.FinishLoadingSavedRun();

        // A reward was won but not picked before the game closed: offer it now.
        if (data.pendingReward != GameSaveData.NoReward)
        {
            pendingUpgradeReward = true;
            pendingBossReward = data.pendingReward == GameSaveData.ArtifactReward;
            StartCoroutine(ShowPendingRewardNextFrame());
        }

        return true;
    }

    // ---------------------------------------------------------------
    // Picking and finishing levels

    private void UnlockNode(LevelNode node)
    {
        if (node == null || node.IsCompleted)
            return;

        node.IsUnlocked = true;
        UpdateIconState(node);
    }

    private LevelNode GetSelectableNode(IconBehav icon)
    {
        LevelNode node = icon != null ? FindNode(icon.transform) : null;

        return node != null && node.IsUnlocked && !node.IsCompleted && node.Encounter != null
            ? node
            : null;
    }

    public void SetCurrentNode(IconBehav icon)
    {
        LevelNode node = GetSelectableNode(icon);

        if (node == null)
            return;

        SelectRoute(node);
        currentNode = node;
        SaveMap();
    }

    public void HandleNodeClicked(IconBehav icon)
    {
        LevelNode node = GetSelectableNode(icon);

        if (node == null)
            return;

        EncounterManager encounterManager = FindFirstObjectByType<EncounterManager>();

        if (encounterManager == null || encounterManager.IsEncounterRunning())
            return;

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

    // Locks every other open level: the player committed to this route.
    private void SelectRoute(LevelNode selectedNode)
    {
        foreach (LevelNode node in AllNodes)
        {
            if (node == selectedNode || node.IsCompleted)
                continue;

            node.IsUnlocked = false;
            UpdateIconState(node);
        }

        selectedNode.IsUnlocked = true;
        UpdateIconState(selectedNode);
    }

    private void HandleEncounterVictory(EncounterDefinition completedEncounter)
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

            // Local co-op: player 2's class unlocks too.
            SquadSO coop = GameSession.Instance.CoopSquadAsset;

            if (coop != null && coop != squad && coop.UnlockAfterFinalBoss())
                newUnlock = string.IsNullOrEmpty(newUnlock) ? coop.RewardName : newUnlock + ", " + coop.RewardName;
        }

        if (isFinalNode && GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        if (upgradeChoiceUI == null)
            upgradeChoiceUI = FindFirstObjectByType<UpgradeChoiceUI>();

        EnableVictoryContinue();
    }

    private void EnableVictoryContinue()
    {
        if (victoryManager == null)
            victoryManager = FindFirstObjectByType<VictoryManager>();

        if (victoryManager != null)
            victoryManager.SetContinueButtonInteractable(true);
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
            UnlockNode(nextNode);

        currentNode = null;
        SaveMap();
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

    private IEnumerator ShowPendingRewardNextFrame()
    {
        // Let the rest of the scene finish starting up first.
        yield return null;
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
            OnRewardSelected();
        else if (pendingBossReward)
            upgradeChoiceUI.ShowArtifactChoices(OnRewardSelected);
        else
            upgradeChoiceUI.ShowRingChoices(OnRewardSelected);
    }

    private void OnRewardSelected()
    {
        rewardChoiceOpen = false;
        pendingBossReward = false;

        if (runCompletePending)
        {
            runCompletePending = false;
            CompleteRun();
            return;
        }

        EnableVictoryContinue();
        SaveMap();
    }

    private void CompleteRun()
    {
        if (GameSaverScript.Instance != null)
            GameSaverScript.Instance.DeleteSave();

        GameStateManager gameStateManager = FindFirstObjectByType<GameStateManager>();

        if (gameStateManager != null)
            gameStateManager.RunCompleted();

        string message = "You cleared the final encounter.";

        if (!string.IsNullOrEmpty(newUnlock))
            message += "\nUnlocked: " + newUnlock + ".";

        newUnlock = null;

        RunCompleteUI.Show("Run complete", message, "Main menu", RunFlow.ReturnToMainMenu);
    }

    // ---------------------------------------------------------------
    // Showing the map

    private void SetMapObjectsActive(bool active)
    {
        if (mapCanvas != null)
        {
            mapCanvas.SetActive(active);
            return;
        }

        if (iconParent != null)
            iconParent.gameObject.SetActive(active);

        if (lineParent != null)
            lineParent.gameObject.SetActive(active);
    }

    public void HideMap()
    {
        SetWorldNameVisible(false);
        SetMapObjectsActive(false);

        SetupMusicManager();

        if (musicManager != null)
            musicManager.StopMusic();
    }

    public void ShowMap()
    {
        SetMapObjectsActive(true);
        SetWorldNameVisible(true);

        SetupMusicManager();

        if (musicManager != null)
            musicManager.PlayMapMusic();
    }

    public void ToggleMap()
    {
        if (IsMapVisible())
            HideMap();
        else
            ShowMap();
    }

    public bool IsMapVisible()
    {
        if (mapCanvas != null)
            return mapCanvas.activeSelf;

        return iconParent != null && iconParent.gameObject.activeSelf;
    }

    private void SetupMusicManager()
    {
        if (musicManager == null)
            musicManager = FindFirstObjectByType<musicManager>();
    }

    // ---------------------------------------------------------------
    // Node icons

    private LevelNode FindNode(Transform target)
    {
        if (target == null)
            return null;

        foreach (LevelNode node in AllNodes)
        {
            if (node.Transform == target)
                return node;
        }

        return null;
    }

    private void UpdateIconState(LevelNode node)
    {
        if (node == null || node.Transform == null)
            return;

        if (node.Transform.TryGetComponent(out IconBehav icon))
            icon.SetNodeState(node.IsUnlocked, node.IsCompleted);

        if (node.Transform.TryGetComponent(out SpriteRenderer sprite))
        {
            sprite.sortingLayerName = iconSortingLayerName;
            sprite.sortingOrder =
                node.IsCompleted ? completedIconSortingOrder :
                node.IsUnlocked ? unlockedIconSortingOrder :
                lockedIconSortingOrder;
        }

        Transform picture = node.Transform.Find("MapIconImage");

        if (picture != null && picture.TryGetComponent(out Image mapIconImage))
        {
            mapIconImage.sprite = node.Encounter != null && node.Encounter.mapNodeIcon != null
                ? node.Encounter.mapNodeIcon
                : defaultNodeIcon;
        }

        StyleNodeIcon(node);
    }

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

        icon.rectTransform.localScale = Vector3.one * (active ? 0.66f : 0.54f);
        icon.preserveAspect = true;
        icon.color = active || node.IsCompleted
            ? Color.white
            : new Color(0.86f, 0.77f, 0.72f, 0.82f);

        if (node.IsCompleted && clearedNodeIcon != null)
            icon.sprite = clearedNodeIcon;

        Transform crown = node.Transform.Find("Crown");

        if (crown != null)
            crown.gameObject.SetActive(node.Encounter != null && node.Encounter == bossEncounter);
    }

    // ---------------------------------------------------------------
    // Clearing and queries

    private void ClearMap()
    {
        if (iconParent != null)
        {
            for (int i = iconParent.childCount - 1; i >= 0; i--)
                Destroy(iconParent.GetChild(i).gameObject);
        }

        HideAllLines();

        mapNodes.Clear();
        currentNode = null;
        mapGenerated = false;
    }

    public List<List<LevelNode>> GetMapNodes() => mapNodes;

    public LevelNode GetCurrentNode() => currentNode;

    public bool IsMapGenerated() => mapGenerated;

    public bool IsNodeUnlocked(int row, int column)
    {
        if (row < 0 || row >= mapNodes.Count || column < 0 || column >= mapNodes[row].Count)
            return false;

        return mapNodes[row][column] != null && mapNodes[row][column].IsUnlocked;
    }
}
