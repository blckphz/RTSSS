
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class HologramManager : MonoBehaviour
{
    [Header("Hologram")]
    [SerializeField] private GameObject hologramPrefab;
    [SerializeField]
    private Vector3 hologramOffset =
        new Vector3(0f, 0.05f, 0f);

    [Header("Hologram Pool")]
    [SerializeField, Min(1)] private int poolSize = 1;

    private readonly List<GameObject> hologramPool =
        new List<GameObject>();

    private readonly List<SpriteRenderer> hologramSpriteRenderers =
        new List<SpriteRenderer>();

    private GameObject hologramInstance;
    private SpriteRenderer hologramSpriteRenderer;
    private Vector3 hologramBaseScale = Vector3.one;

    [Header("Path Line Renderer")]
    [SerializeField] private GameObject lineRendererManagerObject;
    [SerializeField] private Vector3 lineOffset = Vector3.zero;

    private LineRenderer pathLineRenderer;

    [Header("Settings")]
    [SerializeField] private bool showHologram = true;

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

    [Header("Debug")]
    [SerializeField] private bool debugRetreatHologram;

    // ============================================================
    // STATE
    // ============================================================

    private AttackUnit selectedEnemy;
    private UnitMoveBrain selectedMoveBrain;
    private SpriteRenderer cachedEnemySpriteRenderer;

    private Coroutine effectsCoroutine;

    private bool isShowing;
    private bool wasRetreating;
    private bool isBoardRotating;

    private bool hiddenForBomb;

    // ============================================================
    // UNITY
    // ============================================================

    private void Awake()
    {
        FindLineRenderer();
        CreateHologramPool();
        HideHologram();
    }

    private void OnEnable()
    {
        HoverInfoTrigger.SelectionChanged += OnSelectionChanged;
        UnitMoveBrain.OnMovementStarted += OnAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished += OnAnyUnitMovementFinished;
    }

    private void OnDisable()
    {
        HoverInfoTrigger.SelectionChanged -= OnSelectionChanged;
        UnitMoveBrain.OnMovementStarted -= OnAnyUnitMovementStarted;
        UnitMoveBrain.OnMovementFinished -= OnAnyUnitMovementFinished;

        StopEffectsCoroutine();
        ClearSelection();
    }

    private void Update()
    {
        // The tracked unit was destroyed (killed, level cleared).
        if (isShowing &&
            (selectedEnemy == null || selectedMoveBrain == null))
        {
            ClearSelection();
            return;
        }

        if (isBoardRotating || !showHologram || hiddenForBomb)
            return;

        if (selectedEnemy == null || selectedMoveBrain == null)
            return;

        if (selectedEnemy.IsDead())
        {
            ClearSelection();
            return;
        }

        BossLobsterBrain bossBrain =
            selectedEnemy.GetComponent<BossLobsterBrain>();

        bool retreating =
            bossBrain != null && bossBrain.IsRetreating();

        if (retreating)
        {
            if (!wasRetreating && debugRetreatHologram)
            {
                Debug.Log(
                    "[Hologram] Unit started retreating.",
                    selectedEnemy
                );
            }

            RefreshHologram();
        }
        else if (wasRetreating)
        {
            if (debugRetreatHologram)
            {
                Debug.Log(
                    "[Hologram] Unit stopped retreating.",
                    selectedEnemy
                );
            }

            RefreshHologram();
        }

        wasRetreating = retreating;
    }

    // ============================================================
    // BOARD ROTATION
    // ============================================================


    public void OnBoardRotationStarted()
    {
        Debug.Log(
            "[Hologram Debug] =====================================",
            this
        );

        Debug.Log(
            "[Hologram Debug] BOARD ROTATION STARTED",
            this
        );

        isBoardRotating = true;

        // Stop hologram animation effects.
        StopEffectsCoroutine();

        Debug.Log(
            "[Hologram Debug] Effects coroutine stopped.",
            this
        );

        // Mark hologram as hidden.
        isShowing = false;

        // Disable every hologram in the pool.
        int disabledCount = 0;

        for (int i = 0; i < hologramPool.Count; i++)
        {
            if (hologramPool[i] != null)
            {
                hologramPool[i].SetActive(false);
                disabledCount++;

                Debug.Log(
                    "[Hologram Debug] Disabled hologram: " +
                    hologramPool[i].name,
                    hologramPool[i]
                );
            }
        }

        Debug.Log(
            "[Hologram Debug] Total holograms disabled: " +
            disabledCount,
            this
        );

        // Disable and clear path line.
        if (pathLineRenderer != null)
        {
            pathLineRenderer.positionCount = 0;
            pathLineRenderer.enabled = false;

            Debug.Log(
                "[Hologram Debug] Path LineRenderer DISABLED and CLEARED.",
                pathLineRenderer
            );
        }
        else
        {
            Debug.LogWarning(
                "[Hologram Debug] Path LineRenderer is NULL!",
                this
            );
        }

        Debug.Log(
            "[Hologram Debug] Rotation protection active. " +
            "Hologram and path line must remain hidden.",
            this
        );

        Debug.Log(
            "[Hologram Debug] =====================================",
            this
        );
    }



    public void OnBoardRotationFinished()
    {
        Debug.Log(
            "[Hologram Debug] BOARD ROTATION FINISHED.",
            this
        );

        isBoardRotating = false;

        if (!showHologram)
        {
            Debug.Log(
                "[Hologram Debug] Restoration skipped: Hologram visibility disabled.",
                this
            );

            return;
        }

        if (hiddenForBomb)
        {
            Debug.Log(
                "[Hologram Debug] Restoration skipped: Hidden for bomb.",
                this
            );

            return;
        }

        if (selectedEnemy == null || selectedMoveBrain == null)
        {
            Debug.LogWarning(
                "[Hologram Debug] Restoration skipped: No selected enemy or movement brain.",
                this
            );

            return;
        }

        if (selectedEnemy.IsDead())
        {
            Debug.LogWarning(
                "[Hologram Debug] Restoration skipped: Selected enemy is dead.",
                this
            );

            ClearSelection();
            return;
        }

        Debug.Log(
            "[Hologram Debug] Recalculating hologram destination...",
            selectedEnemy
        );

        // Recalculate destination using the rotated board.
        RefreshHologram();

        Debug.Log(
            "[Hologram Debug] Refresh complete. IsShowing: " +
            isShowing,
            this
        );

        if (isShowing)
        {
            StartEffectsCoroutine();

            Debug.Log(
                "[Hologram Debug] Hologram restored successfully. " +
                "Path line recalculated.",
                this
            );
        }
        else
        {
            Debug.LogWarning(
                "[Hologram Debug] Hologram was not restored. " +
                "No valid predicted destination was found.",
                this
            );
        }

        Debug.Log(
            "[Hologram Debug] =====================================",
            this
        );
    }


    // ============================================================
    // LINE RENDERER
    // ============================================================

    private void FindLineRenderer()
    {
        if (pathLineRenderer != null)
            return;

        if (lineRendererManagerObject != null)
        {
            pathLineRenderer =
                lineRendererManagerObject.GetComponent<LineRenderer>();

            if (pathLineRenderer == null)
            {
                pathLineRenderer =
                    lineRendererManagerObject
                        .GetComponentInChildren<LineRenderer>();
            }
        }

        if (pathLineRenderer == null)
        {
            pathLineRenderer =
                GetComponentInChildren<LineRenderer>();
        }

        if (pathLineRenderer == null)
        {
            Debug.LogWarning(
                "[Hologram] Path LineRenderer could not be found!",
                this
            );
        }
    }

    // ============================================================
    // CREATE POOL
    // ============================================================

    private void CreateHologramPool()
    {
        if (hologramPrefab == null)
        {
            Debug.LogError(
                "[Hologram] Hologram Prefab is unassigned!",
                this
            );

            return;
        }

        poolSize = Mathf.Max(1, poolSize);

        hologramPool.Clear();
        hologramSpriteRenderers.Clear();

        for (int i = 0; i < poolSize; i++)
        {
            GameObject hologram =
                Instantiate(hologramPrefab, transform);

            hologram.name = $"Unit Movement Hologram {i}";
            hologram.SetActive(false);

            SpriteRenderer spriteRenderer =
                hologram.GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer == null)
            {
                Debug.LogWarning(
                    "[Hologram] No SpriteRenderer found!",
                    hologram
                );
            }

            hologramPool.Add(hologram);
            hologramSpriteRenderers.Add(spriteRenderer);
        }

        if (hologramPool.Count > 0)
        {
            hologramInstance = hologramPool[0];
            hologramSpriteRenderer = hologramSpriteRenderers[0];

            if (hologramInstance != null)
                hologramBaseScale =
                    hologramInstance.transform.localScale;
        }
    }

    // ============================================================
    // GET INSTANCE
    // ============================================================

    private void EnsureHologramInstance()
    {
        if (hologramInstance != null &&
            hologramSpriteRenderer != null)
            return;

        if (hologramPool.Count == 0)
            CreateHologramPool();

        if (hologramPool.Count == 0)
            return;

        for (int i = 0; i < hologramPool.Count; i++)
        {
            GameObject hologram = hologramPool[i];

            if (hologram == null)
                continue;

            if (!hologram.activeSelf)
            {
                hologramInstance = hologram;
                hologramSpriteRenderer =
                    hologramSpriteRenderers[i];

                hologramBaseScale =
                    hologramInstance.transform.localScale;

                return;
            }
        }

        hologramInstance = hologramPool[0];
        hologramSpriteRenderer = hologramSpriteRenderers[0];

        if (hologramInstance != null)
        {
            hologramBaseScale =
                hologramInstance.transform.localScale;
        }
    }

    // ============================================================
    // SELECTION
    // ============================================================

    private void OnSelectionChanged(
        HoverInfoTrigger trigger,
        bool selected)
    {
        if (trigger == null || isBoardRotating)
            return;

        AttackUnit unit = trigger.GetAttackUnit();

        // Deselecting keeps the hologram: the last enemy you inspected
        // keeps showing where it will move while you move your units.
        if (!selected)
            return;

        if (unit == null || unit.IsDead())
            return;

        // Selecting one of your own units (to move it) keeps the
        // current enemy hologram instead of hiding it. Only units with
        // a movement prediction (AI-controlled) replace it.
        UnitMoveBrain newMoveBrain = unit.GetComponent<UnitMoveBrain>();

        if (newMoveBrain == null || !newMoveBrain.CanUseAIMovement())
            return;

        hiddenForBomb = false;

        selectedEnemy = unit;

        selectedMoveBrain =
            selectedEnemy.GetComponent<UnitMoveBrain>();

        if (selectedMoveBrain == null)
        {
            Debug.LogError(
                "[Hologram] Selected unit has no UnitMoveBrain!",
                selectedEnemy
            );

            ClearSelection();
            return;
        }

        cachedEnemySpriteRenderer =
            selectedEnemy.GetComponentInChildren<SpriteRenderer>();

        if (cachedEnemySpriteRenderer == null)
        {
            Debug.LogWarning(
                "[Hologram] Selected unit has no SpriteRenderer!",
                selectedEnemy
            );

            ClearSelection();
            return;
        }

        BossLobsterBrain bossBrain =
            selectedEnemy.GetComponent<BossLobsterBrain>();

        wasRetreating =
            bossBrain != null && bossBrain.IsRetreating();

        UpdateHologramSprite();
        RefreshHologram();
        StartEffectsCoroutine();
    }

    // ============================================================
    // MOVEMENT
    // ============================================================

    // The tracked enemy walking means its predicted move is happening:
    // the hologram has done its job.
    private void OnAnyUnitMovementStarted(UnitMoveBrain movingUnit)
    {
        if (movingUnit != null && movingUnit == selectedMoveBrain)
            ClearSelection();
    }

    // Another unit moved, so the enemy's predicted tile may have
    // changed: recalculate it.
    private void OnAnyUnitMovementFinished(UnitMoveBrain movingUnit)
    {
        if (selectedEnemy == null || selectedMoveBrain == null)
            return;

        if (movingUnit == selectedMoveBrain)
            return;

        Refresh();
    }

    // ============================================================
    // REFRESH
    // ============================================================

    public void RefreshHologram()
    {
        if (isBoardRotating || hiddenForBomb || !showHologram)
        {
            HideHologram();
            return;
        }

        if (selectedEnemy == null || selectedMoveBrain == null)
        {
            HideHologram();
            return;
        }

        if (selectedEnemy.IsDead())
        {
            ClearSelection();
            return;
        }

        GridManager gridManager =
            selectedMoveBrain.GetGridManager();

        if (gridManager == null)
        {
            HideHologram();
            return;
        }

        BossLobsterBrain bossBrain =
            selectedEnemy.GetComponent<BossLobsterBrain>();

        // SPECIAL RETREAT PREDICTION
        if (bossBrain != null && bossBrain.IsRetreating())
        {
            if (TryGetRetreatPrediction(
                bossBrain,
                out Vector2Int retreatTile))
            {
                if (debugRetreatHologram)
                {
                    Debug.Log(
                        $"[Hologram] Retreat prediction | " +
                        $"Unit={selectedEnemy.name} | " +
                        $"Tile={retreatTile} | " +
                        $"MoveRange={selectedMoveBrain.GetMoveRange()}",
                        selectedEnemy
                    );
                }

                ShowHologramAt(gridManager, retreatTile);
            }
            else
            {
                HideHologram();
            }

            return;
        }

        // SHARED MOVEMENT PREDICTION FOR ALL TEAMS
        if (selectedMoveBrain.TryGetPredictedMoveTile(
            out Vector2Int predictedTile,
            true))
        {
            ShowHologramAt(gridManager, predictedTile);
            return;
        }

        HideHologram();
    }

    // ============================================================
    // RETREAT PREDICTION
    // ============================================================

    private bool TryGetRetreatPrediction(
        BossLobsterBrain bossBrain,
        out Vector2Int predictedTile)
    {
        predictedTile = Vector2Int.zero;

        if (bossBrain == null || selectedMoveBrain == null)
            return false;

        if (!selectedMoveBrain.TryGetCurrentTile(
            out Vector2Int currentTile))
            return false;

        Vector2Int spawnTile = bossBrain.GetSpawnTile();

        if (currentTile == spawnTile)
        {
            predictedTile = currentTile;
            return true;
        }

        int movementRange = selectedMoveBrain.GetMoveRange();

        if (movementRange <= 0)
            return false;

        List<Vector2Int> retreatPath =
            new List<Vector2Int>();

        bool pathFound =
            selectedMoveBrain.GetPreviewPath(
                spawnTile,
                retreatPath
            );

        if (!pathFound || retreatPath.Count < 2)
            return false;

        int destinationIndex = Mathf.Min(
            movementRange,
            retreatPath.Count - 1
        );

        predictedTile = retreatPath[destinationIndex];

        return true;
    }

    // ============================================================
    // SPRITE
    // ============================================================

    private void UpdateHologramSprite()
    {
        if (cachedEnemySpriteRenderer == null)
            return;

        EnsureHologramInstance();

        if (hologramSpriteRenderer == null)
            return;

        hologramSpriteRenderer.sprite =
            cachedEnemySpriteRenderer.sprite;

        hologramSpriteRenderer.flipX =
            cachedEnemySpriteRenderer.flipX;

        hologramSpriteRenderer.flipY =
            cachedEnemySpriteRenderer.flipY;

        hologramSpriteRenderer.sortingLayerID =
            cachedEnemySpriteRenderer.sortingLayerID;

        hologramSpriteRenderer.sortingOrder =
            cachedEnemySpriteRenderer.sortingOrder;
    }

    // ============================================================
    // SHOW
    // ============================================================

    private void ShowHologramAt(
        GridManager gridManager,
        Vector2Int tile)
    {
        if (isBoardRotating || hiddenForBomb || !showHologram)
            return;

        if (gridManager == null)
            return;

        EnsureHologramInstance();

        if (hologramInstance == null ||
            hologramSpriteRenderer == null)
            return;

        Vector3 worldPosition =
            gridManager.GridToWorldPosition(tile);

        hologramInstance.transform.position =
            worldPosition + hologramOffset;

        if (!hologramInstance.activeSelf)
            hologramInstance.SetActive(true);

        isShowing = true;

        UpdatePathLine(worldPosition);

        if (effectsCoroutine == null)
            StartEffectsCoroutine();
    }

    // ============================================================
    // PATH LINE
    // ============================================================

    private void UpdatePathLine(Vector3 destination)
    {
        if (isBoardRotating || hiddenForBomb || !showHologram)
        {
            if (pathLineRenderer != null)
            {
                pathLineRenderer.positionCount = 0;
                pathLineRenderer.enabled = false;
            }

            return;
        }

        if (selectedEnemy == null)
            return;

        if (pathLineRenderer == null)
            FindLineRenderer();

        if (pathLineRenderer == null)
            return;

        pathLineRenderer.positionCount = 2;

        pathLineRenderer.SetPosition(
            0,
            selectedEnemy.transform.position + lineOffset
        );

        pathLineRenderer.SetPosition(
            1,
            destination + lineOffset
        );

        pathLineRenderer.enabled = true;
    }

    // ============================================================
    // EFFECT COROUTINE
    // ============================================================

    private void StartEffectsCoroutine()
    {
        StopEffectsCoroutine();

        if (isBoardRotating || hiddenForBomb || !showHologram)
            return;

        if (!pulseHologram && transparencySpeed <= 0f)
            return;

        if (!isShowing)
            return;

        effectsCoroutine =
            StartCoroutine(HologramEffectsRoutine());
    }

    private void StopEffectsCoroutine()
    {
        if (effectsCoroutine == null)
            return;

        StopCoroutine(effectsCoroutine);
        effectsCoroutine = null;
    }

    private IEnumerator HologramEffectsRoutine()
    {
        while (
            isShowing &&
            !isBoardRotating &&
            !hiddenForBomb &&
            showHologram &&
            hologramInstance != null
        )
        {
            if (!hologramInstance.activeSelf)
                break;

            float time = Time.time;

            if (pulseHologram)
            {
                float pulse =
                    1f + Mathf.Sin(time * pulseSpeed) * pulseAmount;

                hologramInstance.transform.localScale =
                    hologramBaseScale * pulse;
            }

            if (transparencySpeed > 0f)
            {
                float pingPong =
                    Mathf.PingPong(time * transparencySpeed, 1f);

                float alpha =
                    Mathf.Lerp(maxAlpha, minAlpha, pingPong);

                SetHologramAlpha(alpha);
            }

            yield return null;
        }

        effectsCoroutine = null;
    }

    // ============================================================
    // ALPHA
    // ============================================================

    private void SetHologramAlpha(float alpha)
    {
        if (hologramSpriteRenderer == null)
            return;

        Color color = hologramSpriteRenderer.color;
        color.a = Mathf.Clamp01(alpha);

        hologramSpriteRenderer.color = color;
    }

    // ============================================================
    // HIDE
    // ============================================================

    private void HideHologram()
    {
        isShowing = false;

        StopEffectsCoroutine();

        for (int i = 0; i < hologramPool.Count; i++)
        {
            GameObject hologram = hologramPool[i];

            if (hologram != null)
                hologram.SetActive(false);
        }

        if (hologramInstance != null)
        {
            hologramInstance.transform.localScale =
                hologramBaseScale;
        }

        if (hologramSpriteRenderer != null)
            SetHologramAlpha(maxAlpha);

        if (pathLineRenderer != null)
        {
            pathLineRenderer.positionCount = 0;
            pathLineRenderer.enabled = false;
        }
    }

    // ============================================================
    // CLEAR
    // ============================================================

    private void ClearSelection()
    {
        selectedEnemy = null;
        selectedMoveBrain = null;
        cachedEnemySpriteRenderer = null;
        wasRetreating = false;

        HideHologram();
    }

    // ============================================================
    // PUBLIC API
    // ============================================================

    public void Hide()
    {
        ClearSelection();
    }

    public void HideForBomb()
    {
        hiddenForBomb = true;
        HideHologram();
    }

    public void ShowAfterBomb()
    {
        hiddenForBomb = false;

        if (isBoardRotating || !showHologram)
            return;

        if (selectedEnemy == null || selectedMoveBrain == null)
            return;

        RefreshHologram();

        if (isShowing)
            StartEffectsCoroutine();
    }

    public bool IsHiddenForBomb()
    {
        return hiddenForBomb;
    }

    public AttackUnit GetSelectedEnemy()
    {
        return selectedEnemy;
    }

    public UnitMoveBrain GetSelectedMoveBrain()
    {
        return selectedMoveBrain;
    }

    public bool IsShowingHologram()
    {
        return isShowing;
    }

    public void SetHologramVisible(bool visible)
    {
        showHologram = visible;

        if (isBoardRotating || !visible || hiddenForBomb)
        {
            HideHologram();
            return;
        }

        if (selectedEnemy != null)
        {
            RefreshHologram();

            if (isShowing)
                StartEffectsCoroutine();
        }
    }

    public void Refresh()
    {
        if (isBoardRotating || hiddenForBomb || !showHologram)
            return;

        RefreshHologram();

        if (isShowing)
            StartEffectsCoroutine();
    }
}
