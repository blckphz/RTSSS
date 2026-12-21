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

    private AttackUnit selectedEnemy;
    private UnitMoveBrain selectedMoveBrain;
    private SpriteRenderer cachedEnemySpriteRenderer;

    private Coroutine effectsCoroutine;

    private bool isShowing;
    private bool wasRetreating;
    private bool isBoardRotating;

    private bool hiddenForBomb;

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
            RefreshHologram();
        }
        else if (wasRetreating)
        {
            RefreshHologram();
        }

        wasRetreating = retreating;
    }

    public void OnBoardRotationStarted()
    {
        isBoardRotating = true;

        // Stop hologram animation effects.
        StopEffectsCoroutine();

        // Mark hologram as hidden.
        isShowing = false;

        // Disable every hologram in the pool.

        for (int i = 0; i < hologramPool.Count; i++)
        {
            if (hologramPool[i] != null)
            {
                hologramPool[i].SetActive(false);
            }
        }

        // Disable and clear path line.
        if (pathLineRenderer != null)
        {
            pathLineRenderer.positionCount = 0;
            pathLineRenderer.enabled = false;
        }
    }

    public void OnBoardRotationFinished()
    {
        isBoardRotating = false;

        if (!showHologram)
        {
            return;
        }

        if (hiddenForBomb)
        {
            return;
        }

        if (selectedEnemy == null || selectedMoveBrain == null)
        {
            return;
        }

        if (selectedEnemy.IsDead())
        {
            ClearSelection();
            return;
        }

        // Recalculate destination using the rotated board.
        RefreshHologram();

        if (isShowing)
        {
            StartEffectsCoroutine();
        }
    }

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
    }

    private void CreateHologramPool()
    {
        if (hologramPrefab == null)
        {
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
            ClearSelection();
            return;
        }

        cachedEnemySpriteRenderer =
            selectedEnemy.GetComponentInChildren<SpriteRenderer>();

        if (cachedEnemySpriteRenderer == null)
        {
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

    // While the tracked enemy walks, its ghost would sit on the tile it is
    // walking to, so hide it for the walk only. The enemy stays tracked.
    private void OnAnyUnitMovementStarted(UnitMoveBrain movingUnit)
    {
        if (movingUnit != null && movingUnit == selectedMoveBrain)
            HideHologram();
    }

    // Any unit finished moving, so the tracked enemy's next move may have
    // changed: show the new prediction. This includes the enemy itself,
    // so the ghost comes back showing where it goes next.
    private void OnAnyUnitMovementFinished(UnitMoveBrain movingUnit)
    {
        if (selectedEnemy == null || selectedMoveBrain == null)
            return;

        Refresh();
    }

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

        // Special retreat prediction
        if (bossBrain != null && bossBrain.IsRetreating())
        {
            if (TryGetRetreatPrediction(
                bossBrain,
                out Vector2Int retreatTile))
            {
                ShowHologramAt(gridManager, retreatTile);
            }
            else
            {
                HideHologram();
            }

            return;
        }

        // Shared movement prediction for all teams
        if (selectedMoveBrain.TryGetPredictedMoveTile(
            out Vector2Int predictedTile,
            true))
        {
            ShowHologramAt(gridManager, predictedTile);
            return;
        }

        HideHologram();
    }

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

    private void SetHologramAlpha(float alpha)
    {
        if (hologramSpriteRenderer == null)
            return;

        Color color = hologramSpriteRenderer.color;
        color.a = Mathf.Clamp01(alpha);

        hologramSpriteRenderer.color = color;
    }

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

    private void ClearSelection()
    {
        selectedEnemy = null;
        selectedMoveBrain = null;
        cachedEnemySpriteRenderer = null;
        wasRetreating = false;

        HideHologram();
    }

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
