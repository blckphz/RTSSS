using System.Collections.Generic;
using UnityEngine;

// Walking holograms.
//
// Every enemy shows a ghost of itself on the tile it will walk to next,
// with a line from the enemy to that tile. Nothing has to be selected:
// selecting or deselecting units does not change them.
//
// An enemy that will not move this turn shows no ghost: it is already in
// attack range of its target, it has no target or path, or it has no
// movement. While an enemy walks, its ghost stays on the tile it is
// walking to.
[DisallowMultipleComponent]
public class HologramManager : MonoBehaviour
{
    [Header("Hologram")]
    [SerializeField] private GameObject hologramPrefab;
    [SerializeField]
    private Vector3 hologramOffset =
        new Vector3(0f, 0.05f, 0f);

    [Header("Hologram Pool")]
    [Tooltip("Ghosts made up front. More are made when there are more enemies.")]
    [SerializeField, Min(1)] private int poolSize = 1;

    [Header("Path Line Renderer")]
    [Tooltip("Its LineRenderer is the look every enemy's path line copies.")]
    [SerializeField] private GameObject lineRendererManagerObject;
    [SerializeField] private Vector3 lineOffset = Vector3.zero;

    [Header("Settings")]
    [SerializeField] private bool showHologram = true;

    [Tooltip("On: only during your setup phase. Off: also during the enemy turn.")]
    [SerializeField] private bool onlyDuringPlayerTurn = false;

    [Tooltip("Only show the ghost and line of the enemy under the mouse.")]
    [SerializeField] private bool onlyHoveredEnemy = true;

    [Tooltip("Hide the ghosts while an ability is selected.")]
    [SerializeField] private bool hideWhenAbilitySelected = true;

    [Tooltip("Seconds between checks of where every enemy will walk.")]
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.2f;

    [Header("Hologram Pulse")]
    [SerializeField] private bool pulseHologram = true;
    [SerializeField] private float pulseSpeed = 1f;
    [SerializeField] private float pulseAmount = 0.08f;

    [Header("Hologram Transparency")]
    [SerializeField] private float transparencySpeed = 3f;

    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = 0.7f;

    [Range(0f, 1f)]
    [SerializeField] private float minAlpha = 0.5f;

    private class Ghost
    {
        public AttackUnit enemy;
        public UnitMoveBrain moveBrain;
        public SpriteRenderer enemySprite;

        public GameObject root;
        public SpriteRenderer sprite;
        public LineRenderer line;
        public Vector3 baseScale;

        public bool showing;
        public Vector3 destination;
    }

    private readonly List<Ghost> allGhosts = new List<Ghost>();
    private readonly List<Ghost> freeGhosts = new List<Ghost>();

    private readonly Dictionary<AttackUnit, Ghost> ghosts =
        new Dictionary<AttackUnit, Ghost>();

    private readonly HashSet<AttackUnit> seen = new HashSet<AttackUnit>();
    private readonly List<AttackUnit> staleKeys = new List<AttackUnit>();
    private readonly List<Vector2Int> retreatPath = new List<Vector2Int>();

    private LineRenderer templateLine;

    private EncounterManager encounterManager;
    private RoundManager roundManager;
    private CanvasInfoManager canvasInfoManager;

    // Units walking right now that are not AI-controlled (yours).
    private readonly HashSet<UnitMoveBrain> walkingNonEnemies =
        new HashSet<UnitMoveBrain>();

    // The last enemy that was clicked. Kept for GetSelectedEnemy.
    private AttackUnit lastClickedEnemy;

    private float refreshTimer;
    private bool isBoardRotating;
    private bool hiddenForBomb;

    private void Awake()
    {
        FindLineRenderer();

        if (templateLine != null)
        {
            templateLine.positionCount = 0;
            templateLine.enabled = false;
        }

        for (int i = 0; i < Mathf.Max(1, poolSize); i++)
        {
            Ghost ghost = CreateGhost();

            if (ghost != null)
                freeGhosts.Add(ghost);
        }
    }

    private void OnEnable()
    {
        HoverInfoTrigger.SelectionChanged += OnSelectionChanged;
        UnitMoveBrain.OnMovementStarted += OnAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished += OnAnyUnitMovementFinished;

        refreshTimer = 0f;
    }

    private void OnDisable()
    {
        HoverInfoTrigger.SelectionChanged -= OnSelectionChanged;
        UnitMoveBrain.OnMovementStarted -= OnAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished -= OnAnyUnitMovementFinished;

        HideAll();
    }

    private void Update()
    {
        if (!CanShow())
        {
            HideAll();
            return;
        }

        refreshTimer -= Time.unscaledDeltaTime;

        // Hovering another enemy (or none) switches the ghost at once.
        AttackUnit hovered = GetHoveredEnemy();

        if (hovered != lastHoveredEnemy)
        {
            lastHoveredEnemy = hovered;
            refreshTimer = refreshInterval;
            RefreshHologram();
        }

        // While one of your units walks, the ghosts keep showing what
        // they showed before the walk; they update when it stops.
        if (refreshTimer <= 0f && !IsNonEnemyWalking())
        {
            refreshTimer = refreshInterval;
            RefreshHologram();
        }

        Animate();
    }

    // ------------------------------------------------------------
    // When to show
    // ------------------------------------------------------------

    private bool CanShow()
    {
        if (!showHologram || isBoardRotating || hiddenForBomb)
            return false;

        // Aiming an ability: the ghosts would be in the way.
        if (hideWhenAbilitySelected)
        {
            if (canvasInfoManager == null)
                canvasInfoManager = FindFirstObjectByType<CanvasInfoManager>();

            if (canvasInfoManager != null &&
                canvasInfoManager.HasSelectedAbility())
                return false;
        }

        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (encounterManager != null &&
            !encounterManager.IsEncounterRunning())
            return false;

        if (!onlyDuringPlayerTurn)
            return true;

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        return roundManager != null &&
               !roundManager.IsRoundRunning() &&
               roundManager.IsSetupPhase();
    }

    // ------------------------------------------------------------
    // Events
    // ------------------------------------------------------------

    private void OnSelectionChanged(
        HoverInfoTrigger trigger,
        bool selected)
    {
        if (!selected || trigger == null)
            return;

        AttackUnit unit = trigger.GetAttackUnit();

        if (unit == null || unit.IsDead())
            return;

        UnitMoveBrain moveBrain = unit.GetComponent<UnitMoveBrain>();

        if (moveBrain != null && moveBrain.CanUseAIMovement())
            lastClickedEnemy = unit;
    }

    // An enemy started walking: its ghost moves to the tile it is
    // actually walking to and stays visible for the whole walk.
    private void OnAnyUnitMovementStarted(UnitMoveBrain movingUnit)
    {
        if (movingUnit != null && !movingUnit.CanUseAIMovement())
            walkingNonEnemies.Add(movingUnit);

        refreshTimer = 0f;
    }

    // Any unit that finished moving can change where enemies go next.
    private void OnAnyUnitMovementFinished(UnitMoveBrain movingUnit)
    {
        walkingNonEnemies.Remove(movingUnit);

        refreshTimer = 0f;
    }

    private AttackUnit lastHoveredEnemy;

    // The AI-controlled unit under the mouse, or null.
    private static AttackUnit GetHoveredEnemy()
    {
        HoverInfoTrigger hovered = HoverInfoTrigger.CurrentHovered;

        if (hovered == null)
            return null;

        AttackUnit unit = hovered.GetAttackUnit();

        if (unit == null || unit.IsDead())
            return null;

        UnitMoveBrain moveBrain = unit.GetComponent<UnitMoveBrain>();

        return moveBrain != null && moveBrain.CanUseAIMovement()
            ? unit
            : null;
    }

    private bool IsNonEnemyWalking()
    {
        walkingNonEnemies.RemoveWhere(unit => unit == null || !unit.IsMoving());

        return walkingNonEnemies.Count > 0;
    }

    // ------------------------------------------------------------
    // Prediction
    // ------------------------------------------------------------

    public void RefreshHologram()
    {
        if (!CanShow())
        {
            HideAll();
            return;
        }

        seen.Clear();

        AttackUnit hoveredEnemy = onlyHoveredEnemy ? GetHoveredEnemy() : null;

        List<AttackUnit> enemies = CombatUtility.GetUnitsByTeam(Team.Enemy);

        if (enemies != null)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                AttackUnit enemy = enemies[i];

                if (enemy == null || enemy.IsDead())
                    continue;

                UnitMoveBrain moveBrain = enemy.GetComponent<UnitMoveBrain>();

                if (moveBrain == null || !moveBrain.CanUseAIMovement())
                    continue;

                seen.Add(enemy);

                // Not the hovered enemy: no ghost.
                if (onlyHoveredEnemy && enemy != hoveredEnemy)
                {
                    if (ghosts.TryGetValue(enemy, out Ghost hidden))
                        HideGhost(hidden);

                    continue;
                }

                Ghost ghost = GetGhost(enemy, moveBrain);

                if (ghost == null)
                    continue;

                if (TryPredict(enemy, moveBrain, out Vector2Int tile))
                    ShowGhost(ghost, tile);
                else
                    HideGhost(ghost);
            }
        }

        // Enemies that died or left the board give their ghost back.
        staleKeys.Clear();

        foreach (KeyValuePair<AttackUnit, Ghost> entry in ghosts)
        {
            if (entry.Key == null || !seen.Contains(entry.Key))
                staleKeys.Add(entry.Key);
        }

        for (int i = 0; i < staleKeys.Count; i++)
            ReleaseGhost(staleKeys[i]);
    }

    private bool TryPredict(
        AttackUnit enemy,
        UnitMoveBrain moveBrain,
        out Vector2Int tile)
    {
        tile = Vector2Int.zero;

        // While walking, the ghost stays on the end of the walk.
        if (moveBrain.IsMoving())
        {
            if (!moveBrain.TryGetRemainingMovePath(retreatPath) ||
                retreatPath.Count == 0)
                return false;

            tile = retreatPath[retreatPath.Count - 1];
            return true;
        }

        // A boss with its own walk (the lobster retreating) is asked by
        // the move brain itself (ICustomMovePreview), so the ghost shows
        // the same tile the boss will really walk to.
        bool predicted = moveBrain.TryGetPredictedMoveTile(out tile, true);

        if (!predicted)
            return false;

        // Staying on its own tile is not a walk.
        return !moveBrain.TryGetCurrentTile(out Vector2Int current) ||
               current != tile;
    }

    // ------------------------------------------------------------
    // Ghosts
    // ------------------------------------------------------------

    private Ghost GetGhost(AttackUnit enemy, UnitMoveBrain moveBrain)
    {
        if (ghosts.TryGetValue(enemy, out Ghost ghost))
            return ghost;

        if (freeGhosts.Count > 0)
        {
            ghost = freeGhosts[freeGhosts.Count - 1];
            freeGhosts.RemoveAt(freeGhosts.Count - 1);
        }
        else
        {
            ghost = CreateGhost();
        }

        if (ghost == null)
            return null;

        ghost.enemy = enemy;
        ghost.moveBrain = moveBrain;
        ghost.enemySprite = enemy.GetComponentInChildren<SpriteRenderer>();

        ghosts[enemy] = ghost;

        return ghost;
    }

    private Ghost CreateGhost()
    {
        if (hologramPrefab == null)
            return null;

        GameObject root = Instantiate(hologramPrefab, transform);
        root.name = $"Unit Movement Hologram {allGhosts.Count}";
        root.SetActive(false);

        Ghost ghost = new Ghost
        {
            root = root,
            sprite = root.GetComponentInChildren<SpriteRenderer>(),
            baseScale = root.transform.localScale,
            line = CreateLine(allGhosts.Count)
        };

        allGhosts.Add(ghost);

        return ghost;
    }

    // A copy of the template line's look, one per ghost.
    private LineRenderer CreateLine(int index)
    {
        if (templateLine == null)
            return null;

        GameObject lineObject = new GameObject($"Hologram Path Line {index}");
        lineObject.transform.SetParent(transform, false);

        LineRenderer line = lineObject.AddComponent<LineRenderer>();

        line.sharedMaterials = templateLine.sharedMaterials;
        line.useWorldSpace = true;
        line.widthCurve = templateLine.widthCurve;
        line.widthMultiplier = templateLine.widthMultiplier;
        line.colorGradient = templateLine.colorGradient;
        line.numCapVertices = templateLine.numCapVertices;
        line.numCornerVertices = templateLine.numCornerVertices;
        line.alignment = templateLine.alignment;
        line.textureMode = templateLine.textureMode;
        line.sortingLayerID = templateLine.sortingLayerID;
        line.sortingOrder = templateLine.sortingOrder;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        line.positionCount = 0;
        line.enabled = false;

        return line;
    }

    private void ShowGhost(Ghost ghost, Vector2Int tile)
    {
        GridManager gridManager = ghost.moveBrain.GetGridManager();

        if (gridManager == null)
        {
            HideGhost(ghost);
            return;
        }

        ghost.destination = gridManager.GridToWorldPosition(tile);
        ghost.root.transform.position = ghost.destination + hologramOffset;

        if (!ghost.root.activeSelf)
        {
            CopySprite(ghost);
            ghost.root.SetActive(true);
        }

        if (ghost.line != null)
        {
            ghost.line.positionCount = 2;
            ghost.line.enabled = true;
        }

        ghost.showing = true;

        UpdateLine(ghost);
    }

    private void HideGhost(Ghost ghost)
    {
        if (ghost == null)
            return;

        ghost.showing = false;

        if (ghost.root != null)
        {
            ghost.root.SetActive(false);
            ghost.root.transform.localScale = ghost.baseScale;
        }

        SetAlpha(ghost, maxAlpha);

        if (ghost.line != null)
        {
            ghost.line.positionCount = 0;
            ghost.line.enabled = false;
        }
    }

    private void ReleaseGhost(AttackUnit key)
    {
        if (!ghosts.TryGetValue(key, out Ghost ghost))
            return;

        HideGhost(ghost);

        ghost.enemy = null;
        ghost.moveBrain = null;
        ghost.enemySprite = null;

        ghosts.Remove(key);
        freeGhosts.Add(ghost);
    }

    private void HideAll()
    {
        for (int i = 0; i < allGhosts.Count; i++)
        {
            if (allGhosts[i].showing ||
                (allGhosts[i].root != null && allGhosts[i].root.activeSelf))
                HideGhost(allGhosts[i]);
        }
    }

    // ------------------------------------------------------------
    // Look
    // ------------------------------------------------------------

    private void Animate()
    {
        float time = Time.time;

        float scale = pulseHologram
            ? 1f + Mathf.Sin(time * pulseSpeed) * pulseAmount
            : 1f;

        float alpha = transparencySpeed > 0f
            ? Mathf.Lerp(maxAlpha, minAlpha,
                Mathf.PingPong(time * transparencySpeed, 1f))
            : maxAlpha;

        for (int i = 0; i < allGhosts.Count; i++)
        {
            Ghost ghost = allGhosts[i];

            if (!ghost.showing)
                continue;

            if (ghost.enemy == null || ghost.enemy.IsDead())
            {
                HideGhost(ghost);
                continue;
            }

            CopySprite(ghost);

            ghost.root.transform.localScale = ghost.baseScale * scale;
            SetAlpha(ghost, alpha);

            UpdateLine(ghost);
        }
    }

    // The ghost follows the enemy's current animation frame.
    private void CopySprite(Ghost ghost)
    {
        if (ghost.sprite == null || ghost.enemySprite == null)
            return;

        ghost.sprite.sprite = ghost.enemySprite.sprite;
        ghost.sprite.flipX = ghost.enemySprite.flipX;
        ghost.sprite.flipY = ghost.enemySprite.flipY;
        ghost.sprite.sortingLayerID = ghost.enemySprite.sortingLayerID;
        ghost.sprite.sortingOrder = ghost.enemySprite.sortingOrder;
    }

    private void SetAlpha(Ghost ghost, float alpha)
    {
        if (ghost.sprite == null)
            return;

        Color color = ghost.sprite.color;
        color.a = Mathf.Clamp01(alpha);
        ghost.sprite.color = color;
    }

    private void UpdateLine(Ghost ghost)
    {
        if (ghost.line == null || ghost.enemy == null)
            return;

        ghost.line.SetPosition(0, ghost.enemy.transform.position + lineOffset);
        ghost.line.SetPosition(1, ghost.destination + lineOffset);
    }

    private void FindLineRenderer()
    {
        if (templateLine != null)
            return;

        if (lineRendererManagerObject != null)
        {
            templateLine =
                lineRendererManagerObject.GetComponent<LineRenderer>();

            if (templateLine == null)
            {
                templateLine =
                    lineRendererManagerObject
                        .GetComponentInChildren<LineRenderer>();
            }
        }

        if (templateLine == null)
            templateLine = GetComponentInChildren<LineRenderer>();
    }

    // ------------------------------------------------------------
    // Public
    // ------------------------------------------------------------

    public void OnBoardRotationStarted()
    {
        isBoardRotating = true;
        HideAll();
    }

    public void OnBoardRotationFinished()
    {
        isBoardRotating = false;

        // Recalculate on the rotated board.
        refreshTimer = 0f;
    }

    public void Hide()
    {
        lastClickedEnemy = null;
        HideAll();
    }

    public void HideForBomb()
    {
        hiddenForBomb = true;
        HideAll();
    }

    public void ShowAfterBomb()
    {
        hiddenForBomb = false;
        refreshTimer = 0f;
    }

    public bool IsHiddenForBomb()
    {
        return hiddenForBomb;
    }

    public AttackUnit GetSelectedEnemy()
    {
        return lastClickedEnemy;
    }

    public UnitMoveBrain GetSelectedMoveBrain()
    {
        return lastClickedEnemy != null
            ? lastClickedEnemy.GetComponent<UnitMoveBrain>()
            : null;
    }

    public bool IsShowingHologram()
    {
        for (int i = 0; i < allGhosts.Count; i++)
        {
            if (allGhosts[i].showing)
                return true;
        }

        return false;
    }

    public void SetHologramVisible(bool visible)
    {
        showHologram = visible;

        if (!visible)
            HideAll();
        else
            refreshTimer = 0f;
    }

    public void Refresh()
    {
        RefreshHologram();
    }
}
