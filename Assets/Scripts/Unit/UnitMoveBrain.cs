using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class UnitMoveBrain : MonoBehaviour
{
    public static bool IsAnyUnitMoving { get; private set; }

    private static int movingUnitCount;

    public static event Action<Vector3> OnWalkParticleTile;
    public static event Action<UnitMoveBrain> OnMovementActionsChanged;
    public static event Action<UnitMoveBrain> OnMovementStarted;
    public static event Action<UnitMoveBrain> OnMovementFinished;

    [Header("References")]
    [SerializeField] private AttackUnit attackUnit;
    [SerializeField] private UnitTilePin tilePin;
    [SerializeField] private AnimationController animationController;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveDuration = 0.02f;

    private int stepsRemaining;

    [Header("Facing")]
    [SerializeField] private Vector2Int facingDirection = Vector2Int.up;

    [Header("Explosion Knockback")]
    [SerializeField, Min(0)] private int defaultKnockbackDistance = 1;
    [SerializeField, Min(0f)] private float knockbackStepDuration = 0.08f;
    [SerializeField, Min(0f)] private float knockbackArcHeight = 0.5f;

    [SerializeField, Range(1, 64)]
    private int knockbackDirectionCount = 16;

    private bool isBeingKnockedBack;

    [Header("AI Targeting")]
    [SerializeField] private int attackRange = 1;
    [SerializeField] private bool preferLowHealthEnemies = true;
    [SerializeField] private bool preferCloserEnemies = true;

    [Header("AI Attack Position")]
    [SerializeField] private bool preferCloserAttackPosition = true;
    [SerializeField] private bool preferMoreOpenPositions = true;
    [SerializeField] private bool preferSidePositions = true;

    private bool isMoving;
    private int movementSequence;
    private Coroutine movementCoroutine;

    private bool hasActiveGridMove;
    private Vector2Int activeMoveFrom;
    private GridManager activeMoveGrid;

    private readonly List<Vector2Int> reachableCells =
        new List<Vector2Int>(64);

    private readonly List<Vector2Int> candidatePath =
        new List<Vector2Int>(32);

    private readonly List<Vector2Int> bestPath =
        new List<Vector2Int>(32);

    private readonly Dictionary<Vector2Int, int> reachableDistances =
        new Dictionary<Vector2Int, int>(128);

    private readonly List<Vector2Int> knockbackPath =
        new List<Vector2Int>(64);

    private void Awake()
    {
        EnsureComponents();
        ResetMovement();
        NormalizeFacingDirection();
    }

    private void OnEnable()
    {
        EnsureComponents();
        ResetMovement();
        NormalizeFacingDirection();
    }

    private void OnDisable()
    {
        movementSequence++;

        StopActiveCoroutine();
        CancelActiveGridMove();

        isBeingKnockedBack = false;

        if (isMoving)
            SetMovingState(false);

        StopWalkAnimation();
    }

    private void EnsureComponents()
    {
        if (attackUnit == null)
            attackUnit = GetComponent<AttackUnit>();

        if (tilePin == null)
            tilePin = GetComponent<UnitTilePin>();

        if (animationController == null)
            animationController = GetComponent<AnimationController>();
    }

    private void NormalizeFacingDirection()
    {
        if (facingDirection == Vector2Int.zero)
        {
            facingDirection = Vector2Int.up;
            return;
        }

        if (Mathf.Abs(facingDirection.x) >= Mathf.Abs(facingDirection.y))
        {
            facingDirection = facingDirection.x >= 0
                ? Vector2Int.right
                : Vector2Int.left;
        }
        else
        {
            facingDirection = facingDirection.y >= 0
                ? Vector2Int.up
                : Vector2Int.down;
        }
    }

    public Vector2Int GetFacingDirection()
    {
        return facingDirection;
    }

    public void SetFacingDirection(Vector2Int direction)
    {
        if (direction == Vector2Int.zero)
            return;

        if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y))
        {
            facingDirection = direction.x > 0
                ? Vector2Int.right
                : Vector2Int.left;
        }
        else
        {
            facingDirection = direction.y > 0
                ? Vector2Int.up
                : Vector2Int.down;
        }
    }

    private void SetMovingState(bool moving)
    {
        if (moving)
        {
            if (isMoving)
                return;

            isMoving = true;

            movingUnitCount++;
            IsAnyUnitMoving = movingUnitCount > 0;

            OnMovementStarted?.Invoke(this);
        }
        else
        {
            if (!isMoving)
                return;

            isMoving = false;

            activeMovePath.Clear();
            activeMoveStepIndex = 0;
            activeMoveLastIndex = 0;

            movingUnitCount = Mathf.Max(0, movingUnitCount - 1);
            IsAnyUnitMoving = movingUnitCount > 0;

            OnMovementFinished?.Invoke(this);
        }
    }

    public static bool AreAnyUnitsMoving()
    {
        return IsAnyUnitMoving;
    }

    public static int GetMovingUnitCount()
    {
        return movingUnitCount;
    }

    public bool IsMoving()
    {
        return isMoving;
    }

    // The tiles of the walk in progress, so the walk-path line can
    // show where the unit is going instead of following the mouse.

    private readonly List<Vector2Int> activeMovePath =
        new List<Vector2Int>(32);

    // Index in activeMovePath of the tile being walked to.
    private int activeMoveStepIndex;

    // Index in activeMovePath of the final tile of this walk.
    private int activeMoveLastIndex;

    // Fills result with the tiles still ahead of the unit, ending
    // with its destination. False when it is not walking a path.
    public bool TryGetRemainingMovePath(List<Vector2Int> result)
    {
        if (result == null)
            return false;

        result.Clear();

        if (!isMoving ||
            activeMovePath.Count < 2 ||
            activeMoveStepIndex < 1 ||
            activeMoveLastIndex >= activeMovePath.Count)
        {
            return false;
        }

        for (int i = activeMoveStepIndex; i <= activeMoveLastIndex; i++)
            result.Add(activeMovePath[i]);

        return result.Count > 0;
    }

    public void AnimationEvent_Footstep()
    {
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayUnitFootstep();
    }

    public bool CanMoveThisTurn()
    {
        return !isMoving
            && !isBeingKnockedBack
            && stepsRemaining > 0
            && CanMove();
    }

    public int GetStepsRemaining()
    {
        return stepsRemaining;
    }

    public int GetMoveRange()
    {
        if (attackUnit == null)
            return 0;

        return Mathf.Max(0, attackUnit.GetEffectiveMoveRange());
    }

    private void ConsumeSteps(int steps)
    {
        if (steps <= 0)
            return;

        stepsRemaining = Mathf.Max(0, stepsRemaining - steps);

        OnMovementActionsChanged?.Invoke(this);
    }

    public void ResetMovement()
    {
        stepsRemaining = GetMoveRange();

        OnMovementActionsChanged?.Invoke(this);
    }

    // The move range changed mid-turn (a transform): keep the steps
    // already walked and give the rest from the new range.
    public void OnMoveRangeChanged(int previousMoveRange)
    {
        int walked = Mathf.Max(0, previousMoveRange - stepsRemaining);

        stepsRemaining = Mathf.Max(0, GetMoveRange() - walked);

        OnMovementActionsChanged?.Invoke(this);
    }

    public bool HasConsumedMovement()
    {
        return stepsRemaining < GetMoveRange();
    }

    public bool HasUsedAllMovement()
    {
        return stepsRemaining <= 0;
    }

    public int GetMoveActionsRemaining()
    {
        return stepsRemaining;
    }

    public int GetMoveActionsPerTurn()
    {
        return GetMoveRange();
    }

    public AttackUnit GetAttackUnit()
    {
        return attackUnit;
    }

    private bool CanMove()
    {
        return attackUnit != null &&
               !attackUnit.IsDead() &&
               !StatusEffectManager.PreventsMoving(attackUnit);
    }

    private void StopActiveCoroutine()
    {
        if (movementCoroutine == null)
            return;

        StopCoroutine(movementCoroutine);
        movementCoroutine = null;
    }

    private void BeginGridMove(
        GridManager gridManager,
        Vector2Int fromTile)
    {
        hasActiveGridMove = true;
        activeMoveGrid = gridManager;
        activeMoveFrom = fromTile;
    }

    private void FinishGridMove(
        GridManager gridManager,
        Vector2Int destination)
    {
        gridManager.FinishMoveUnit(gameObject, destination);

        hasActiveGridMove = false;
        activeMoveGrid = null;
    }

    private void CancelActiveGridMove()
    {
        if (!hasActiveGridMove)
            return;

        GridManager gridManager = activeMoveGrid;

        if (gridManager != null)
        {
            transform.position =
                gridManager.GridToWorldPosition(activeMoveFrom);

            gridManager.FinishMoveUnit(gameObject, activeMoveFrom);

            if (tilePin != null)
                tilePin.SetTile(activeMoveFrom);

            if (attackUnit != null)
                attackUnit.SetLogicalGridPosition(activeMoveFrom);
        }

        hasActiveGridMove = false;
        activeMoveGrid = null;
    }

    public void StopMovement()
    {
        movementSequence++;

        StopActiveCoroutine();
        CancelActiveGridMove();

        isBeingKnockedBack = false;

        StopWalkAnimation();

        if (isMoving)
            SetMovingState(false);
    }

    private GridManager cachedGridManager;

    public GridManager GetGridManager()
    {
        if (UnitMoveBrainManager.Instance != null)
        {
            GridManager managerGrid =
                UnitMoveBrainManager.Instance.GetGridManager();

            if (managerGrid != null)
                return managerGrid;
        }

        // Searched once, not on every call (this runs every frame for
        // previews).
        if (cachedGridManager == null)
            cachedGridManager = FindFirstObjectByType<GridManager>();

        return cachedGridManager;
    }

    public CharacterSO GetCharacterData()
    {
        return attackUnit != null
            ? attackUnit.GetCharacterData()
            : null;
    }

    public bool CanWalkDiagonally()
    {
        CharacterSO characterData = GetCharacterData();

        return characterData != null &&
               characterData.canwalkdiagonally;
    }

    public bool CanAttackAfterMoving(AbilitySO ability)
    {
        return ability != null && GetMoveRange() > 0;
    }

    public bool TryGetCurrentTile(out Vector2Int tile)
    {
        tile = Vector2Int.zero;

        GridManager gridManager = GetGridManager();

        if (gridManager == null)
            return false;

        if (tilePin != null && tilePin.HasTile())
        {
            tile = tilePin.GetTile();

            return gridManager.IsInsideGrid(tile);
        }

        // The unit's own logical tile (right for big units too); the
        // sprite position only as a last resort.
        if (attackUnit != null && attackUnit.HasLogicalGridPosition())
        {
            tile = attackUnit.GetLogicalGridPosition();

            return gridManager.IsInsideGrid(tile);
        }

        tile = gridManager.WorldToGridPosition(transform.position);

        return gridManager.IsInsideGrid(tile);
    }

    public Vector2Int GetCurrentTile()
    {
        TryGetCurrentTile(out Vector2Int tile);

        return tile;
    }

    public bool TryGetPredictedMoveTile(out Vector2Int predictedTile)
    {
        return TryGetPredictedMoveTile(out predictedTile, false);
    }

    public bool TryGetPredictedMoveTile(
        out Vector2Int predictedTile,
        bool ignoreMovementSteps)
    {
        predictedTile = GetCurrentTile();

        if (!CanUseAIMovement() || isMoving || isBeingKnockedBack)
            return false;

        int movementBudget = ignoreMovementSteps
            ? GetMoveRange()
            : stepsRemaining;

        // A unit with its own walk (the lobster retreating) previews that.
        ICustomMovePreview customPreview = GetComponent<ICustomMovePreview>();

        if (customPreview != null && customPreview.OverridesMovePreview())
            return customPreview.TryGetPredictedMoveTile(movementBudget, out predictedTile);

        return TryChooseAIMoveTile(movementBudget, out predictedTile);
    }

    // The enemy's AI choice of where to walk this turn. Used both for
    // the real move and for the preview, so they always agree.
    private GameObject aiTargetObject;

    private bool TryChooseAIMoveTile(int movementBudget, out Vector2Int bestPosition)
    {
        bestPosition = GetCurrentTile();
        aiTargetObject = null;

        UnitMoveBrainManager manager = UnitMoveBrainManager.Instance;
        GridManager gridManager = GetGridManager();

        if (manager == null || gridManager == null)
            return false;

        bool diagonal = CanWalkDiagonally();

        AttackUnit target = manager.FindBestTarget(
            attackUnit,
            preferCloserEnemies,
            preferLowHealthEnemies,
            attackRange,
            diagonal
        );

        if (target == null)
            return false;

        aiTargetObject = target.gameObject;

        Vector2Int currentPosition = bestPosition;
        Vector2Int targetPosition = target.GetLogicalGridPosition();

        // Edge to edge: a 3x3 boss next to the hero is in reach (before,
        // centre to centre said 2 tiles, so it never stopped walking).
        int currentDistance = manager.GetFootprintDistance(
            currentPosition,
            gameObject,
            targetPosition,
            aiTargetObject,
            diagonal
        );

        PrepareBarrelPlan(gridManager);

        if (currentDistance <= attackRange &&
            !ShouldRepositionForBarrels(gridManager, currentPosition))
            return false;

        if (movementBudget <= 0)
            return false;

        reachableDistances.Clear();

        manager.GetReachableCellDistances(
            currentPosition,
            movementBudget,
            diagonal,
            reachableDistances,
            gameObject
        );

        float bestScore = float.MaxValue;

        foreach (KeyValuePair<Vector2Int, int> entry in reachableDistances)
        {
            float score = CalculateAIMovementScore(
                manager,
                entry.Key,
                targetPosition,
                entry.Value
            );

            if (score < bestScore)
            {
                bestScore = score;
                bestPosition = entry.Key;
            }
        }

        return bestPosition != currentPosition;
    }

    private float CalculateAIMovementScore(
        UnitMoveBrainManager manager,
        Vector2Int candidate,
        Vector2Int targetPosition,
        int stepsToCandidate)
    {
        // Smart enemies (an ability with "AI Shoots Explosive Barrels"):
        // never end the move inside a barrel's blast, and prefer a tile
        // to shoot a barrel from when that blast would hit the player.
        if (avoidBarrelBlasts)
        {
            GridManager grid = GetGridManager();

            if (BarrelTactics.IsTileInAnyBlast(grid, candidate, GetBodySize()))
                return 500000f - stepsToCandidate;

            if (barrelPlanAbility != null &&
                BarrelTactics.IsFiringSpot(
                    barrelPlanAbility,
                    attackUnit,
                    grid,
                    candidate,
                    worthyBarrels))
            {
                return -200000f - stepsToCandidate;
            }
        }

        int distanceToTarget = manager.GetFootprintDistance(
            candidate,
            gameObject,
            targetPosition,
            aiTargetObject,
            CanWalkDiagonally()
        );

        if (distanceToTarget <= attackRange)
        {
            return -100000f
                + (attackRange - distanceToTarget) * 100f
                - stepsToCandidate;
        }

        return distanceToTarget * 1000f - stepsToCandidate;
    }

    // ------------------------------------------------------------
    // Barrel plan (smart enemies)
    // ------------------------------------------------------------

    private readonly List<ExplosiveBarrel> worthyBarrels = new List<ExplosiveBarrel>();
    private AbilitySO barrelPlanAbility;
    private bool avoidBarrelBlasts;

    private void PrepareBarrelPlan(GridManager grid)
    {
        worthyBarrels.Clear();
        barrelPlanAbility = null;
        avoidBarrelBlasts = false;

        if (attackUnit == null ||
            grid == null ||
            attackUnit.GetTeam() != Team.Enemy ||
            ExplosiveBarrel.Armed.Count == 0)
        {
            return;
        }

        // Ready now or next round (it moves this turn, shoots next).
        AbilitySO ability = BarrelTactics.GetBarrelAbility(attackUnit, false);

        if (ability == null)
            return;

        avoidBarrelBlasts = true;

        BarrelTactics.GetWorthyBarrels(attackUnit, grid, worthyBarrels);

        if (worthyBarrels.Count > 0)
            barrelPlanAbility = ability;
    }

    // Even when the target is already in reach: step out of a blast, or
    // walk to a tile a worthwhile barrel can be shot from.
    private bool ShouldRepositionForBarrels(GridManager grid, Vector2Int current)
    {
        if (!avoidBarrelBlasts)
            return false;

        if (BarrelTactics.IsTileInAnyBlast(grid, current, GetBodySize()))
            return true;

        return barrelPlanAbility != null &&
               !BarrelTactics.IsFiringSpot(
                   barrelPlanAbility,
                   attackUnit,
                   grid,
                   current,
                   worthyBarrels);
    }

    private int GetBodySize()
    {
        CharacterSO character = GetCharacterData();

        return character != null
            ? Mathf.Max(1, character.GetFootprintSize())
            : 1;
    }

    public bool TryMoveTo(Vector2Int destination)
    {
        if (!CanMoveThisTurn())
            return false;

        UnitMoveBrainManager manager = UnitMoveBrainManager.Instance;
        GridManager gridManager = GetGridManager();

        if (manager == null || gridManager == null)
            return false;

        Vector2Int start = GetCurrentTile();

        if (start == destination)
            return false;

        if (!gridManager.IsInsideGrid(destination))
            return false;

        if (!gridManager.CanMoveToCell(gameObject, destination))
            return false;

        candidatePath.Clear();

        bool foundPath = manager.FindPath(
            start,
            destination,
            CanWalkDiagonally(),
            candidatePath,
            gameObject
        );

        if (!foundPath || candidatePath.Count < 2)
            return false;

        int steps = Mathf.Min(
            stepsRemaining,
            candidatePath.Count - 1
        );

        if (steps <= 0)
            return false;

        List<Vector2Int> path =
            new List<Vector2Int>(candidatePath);

        movementCoroutine = StartCoroutine(
            ExecuteMoveRoutine(path, steps)
        );

        return true;
    }

    public void TryMoveTowardsEnemy()
    {
        if (!CanMoveThisTurn())
            return;

        StartCoroutine(MoveTowardsEnemy());
    }

    public IEnumerator MoveTowardsEnemy()
    {
        if (!CanMoveThisTurn())
            yield break;

        UnitMoveBrainManager manager = UnitMoveBrainManager.Instance;

        if (manager == null || GetGridManager() == null)
            yield break;

        Vector2Int currentPosition = GetCurrentTile();

        if (!TryChooseAIMoveTile(stepsRemaining, out Vector2Int bestPosition))
            yield break;

        bestPath.Clear();

        bool foundBestPath = manager.FindPath(
            currentPosition,
            bestPosition,
            CanWalkDiagonally(),
            bestPath,
            gameObject
        );

        if (!foundBestPath || bestPath.Count < 2)
            yield break;

        int availableSteps = Mathf.Min(
            stepsRemaining,
            bestPath.Count - 1
        );

        if (availableSteps <= 0)
            yield break;

        List<Vector2Int> pathToExecute =
            new List<Vector2Int>(bestPath);

        movementCoroutine = StartCoroutine(
            ExecuteMoveRoutine(pathToExecute, availableSteps)
        );

        while (isMoving || movementCoroutine != null)
            yield return null;
    }

    // Eases a walk: the first tile speeds up, the last one slows into
    // place, and tiles in between keep a steady pace with no stop.
    private static float EaseStep(float t, int step, int lastStep)
    {
        if (lastStep <= 1)
            return t * t * (3f - 2f * t);
        if (step <= 1)
            return 2f * t * t - t * t * t;
        if (step >= lastStep)
        {
            float r = 1f - t;
            return 1f - (2f * r * r - r * r * r);
        }
        return t;
    }

    private IEnumerator ExecuteMoveRoutine(
     List<Vector2Int> path,
     int steps)
    {
        if (path == null || path.Count < 2 || steps <= 0)
        {
            movementCoroutine = null;
            yield break;
        }

        GridManager gridManager = GetGridManager();

        if (gridManager == null)
        {
            movementCoroutine = null;
            yield break;
        }

        SetMovingState(true);

        movementSequence++;

        int currentMovementSequence = movementSequence;

        int actualSteps = Mathf.Min(
            steps,
            path.Count - 1
        );

        CharacterSO characterData = GetCharacterData();

        bool isFlying =
            characterData != null &&
            characterData.unitType == UnitType.Flying;

        float duration = Mathf.Max(0f, moveDuration);

        Vector2Int originalTile = path[0];
        Vector2Int finalTile = path[actualSteps];

        activeMovePath.Clear();
        activeMovePath.AddRange(path);
        activeMoveStepIndex = 1;
        activeMoveLastIndex = actualSteps;

        if (isFlying)
        {
            UnitMoveBrainManager manager =
                UnitMoveBrainManager.Instance;

            // Never finish a flight on an occupied enemy tile.
            while (actualSteps > 0 &&
                   !manager.CanLandAt(gameObject, finalTile))
            {
                actualSteps--;

                finalTile = path[actualSteps];
            }

            if (actualSteps <= 0)
            {
                StopWalkAnimation();
                SetMovingState(false);
                movementCoroutine = null;
                yield break;
            }

            activeMoveLastIndex = actualSteps;

            // Register only the final landing tile.
            if (!gridManager.StartMoveUnit(
                gameObject,
                originalTile,
                finalTile))
            {
                StopWalkAnimation();
                SetMovingState(false);
                movementCoroutine = null;
                yield break;
            }

            BeginGridMove(gridManager, originalTile);

            for (int i = 1; i <= actualSteps; i++)
            {
                if (currentMovementSequence != movementSequence)
                    break;

                activeMoveStepIndex = i;

                Vector2Int fromTile = path[i - 1];
                Vector2Int toTile = path[i];

                Vector2Int direction = toTile - fromTile;

                SetFacingDirection(direction);

                if (animationController != null)
                    animationController.SetMovementDirection(direction);

                Vector3 startPosition =
                    gridManager.GridToWorldPosition(fromTile);

                Vector3 endPosition =
                    gridManager.GridToWorldPosition(toTile);

                float elapsed = 0f;

                while (
                    elapsed < duration &&
                    currentMovementSequence == movementSequence
                )
                {
                    elapsed += Time.deltaTime;

                    float t = duration <= 0f
                        ? 1f
                        : Mathf.Clamp01(elapsed / duration);

                    transform.position = Vector3.LerpUnclamped(
                        startPosition,
                        endPosition,
                        EaseStep(t, i, actualSteps)
                    );

                    yield return null;
                }

                if (currentMovementSequence != movementSequence)
                    break;

                transform.position = endPosition;

                ConsumeSteps(1);

                OnWalkParticleTile?.Invoke(endPosition);
            }

            if (currentMovementSequence == movementSequence)
            {
                transform.position =
                    gridManager.GridToWorldPosition(finalTile);

                FinishGridMove(gridManager, finalTile);

                if (tilePin != null)
                    tilePin.SetTile(finalTile);

                if (attackUnit != null)
                    attackUnit.SetLogicalGridPosition(finalTile);
            }
        }
        else
        {
            // Original ground movement behavior.
            for (int i = 1; i <= actualSteps; i++)
            {
                if (currentMovementSequence != movementSequence)
                    break;

                activeMoveStepIndex = i;

                Vector2Int fromTile = path[i - 1];
                Vector2Int toTile = path[i];

                Vector2Int direction = toTile - fromTile;

                SetFacingDirection(direction);

                if (animationController != null)
                    animationController.SetMovementDirection(direction);

                bool started = gridManager.StartMoveUnit(
                    gameObject,
                    fromTile,
                    toTile
                );

                if (!started)
                    break;

                BeginGridMove(gridManager, fromTile);

                Vector3 startPosition =
                    gridManager.GridToWorldPosition(fromTile);

                Vector3 endPosition =
                    gridManager.GridToWorldPosition(toTile);

                float elapsed = 0f;

                while (
                    elapsed < duration &&
                    currentMovementSequence == movementSequence
                )
                {
                    elapsed += Time.deltaTime;

                    float t = duration <= 0f
                        ? 1f
                        : Mathf.Clamp01(elapsed / duration);

                    transform.position = Vector3.LerpUnclamped(
                        startPosition,
                        endPosition,
                        EaseStep(t, i, actualSteps)
                    );

                    yield return null;
                }

                if (currentMovementSequence != movementSequence)
                    break;

                transform.position = endPosition;

                FinishGridMove(gridManager, toTile);

                if (tilePin != null)
                    tilePin.SetTile(toTile);

                if (attackUnit != null)
                    attackUnit.SetLogicalGridPosition(toTile);

                ConsumeSteps(1);

                OnWalkParticleTile?.Invoke(endPosition);
            }
        }

        StopWalkAnimation();
        SetMovingState(false);
        movementCoroutine = null;
    }

    private Vector2 GetQuantizedKnockbackDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f)
            return Vector2.zero;

        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        int directionCount = Mathf.Max(1, knockbackDirectionCount);

        float angleStep = 360f / directionCount;

        float snappedAngle =
            Mathf.Round(angle / angleStep) * angleStep;

        float radians = snappedAngle * Mathf.Deg2Rad;

        return new Vector2(
            Mathf.Cos(radians),
            Mathf.Sin(radians)
        ).normalized;
    }

    private void BuildKnockbackPath(
        Vector2Int startTile,
        Vector2 direction,
        int distance,
        List<Vector2Int> result)
    {
        result.Clear();

        if (distance <= 0 || direction.sqrMagnitude < 0.0001f)
            return;

        direction.Normalize();

        // The destination is calculated using actual geometric
        // distance. A diagonal direction cannot gain extra range.
        Vector2 exactDestination =
            (Vector2)startTile + direction * distance;

        Vector2Int destination = new Vector2Int(
            Mathf.RoundToInt(exactDestination.x),
            Mathf.RoundToInt(exactDestination.y)
        );

        int x = startTile.x;
        int y = startTile.y;

        int dx = Mathf.Abs(destination.x - startTile.x);
        int dy = Mathf.Abs(destination.y - startTile.y);

        int sx = startTile.x < destination.x ? 1 : -1;
        int sy = startTile.y < destination.y ? 1 : -1;

        int error = dx - dy;

        while (x != destination.x || y != destination.y)
        {
            int doubledError = 2 * error;

            int nextX = x;
            int nextY = y;

            if (doubledError > -dy)
            {
                error -= dy;
                nextX += sx;
            }

            if (doubledError < dx)
            {
                error += dx;
                nextY += sy;
            }

            // Check the actual distance from the starting tile.
            Vector2 offset = new Vector2(
                nextX - startTile.x,
                nextY - startTile.y
            );

            if (offset.magnitude > distance + 0.0001f)
                break;

            x = nextX;
            y = nextY;

            result.Add(new Vector2Int(x, y));
        }
    }

    // Tiles the last ApplyKnockback call really moved this unit
    // (0 when it did not move). Read right after calling it.
    public int LastKnockbackTileCount { get; private set; }

    public void ApplyKnockback(
        Vector2Int explosionCenter,
        int distance = -1,
        float stepDuration = -1f)
    {
        LastKnockbackTileCount = 0;

        if (attackUnit != null && attackUnit.IsDead())
            return;

        if (isBeingKnockedBack)
            return;

        distance = distance < 0
            ? defaultKnockbackDistance
            : distance;

        stepDuration = stepDuration < 0f
            ? knockbackStepDuration
            : stepDuration;

        if (distance <= 0)
            return;

        GridManager gridManager = GetGridManager();

        if (gridManager == null)
        {
            return;
        }

        Vector2Int currentTile = GetCurrentTile();

        Vector2 rawDirection = new Vector2(
            currentTile.x - explosionCenter.x,
            currentTile.y - explosionCenter.y
        );

        if (rawDirection.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Vector2 direction =
            GetQuantizedKnockbackDirection(rawDirection);

        knockbackPath.Clear();

        BuildKnockbackPath(
            currentTile,
            direction,
            distance,
            knockbackPath
        );

        // Only the tiles it can really reach (before, the planned
        // distance was reported even when a wall stopped it at once).
        int reachable = CountKnockbackTiles(gridManager, knockbackPath);

        if (reachable <= 0)
            return;

        if (reachable < knockbackPath.Count)
            knockbackPath.RemoveRange(reachable, knockbackPath.Count - reachable);

        StopMovement();

        isBeingKnockedBack = true;

        LastKnockbackTileCount = knockbackPath.Count;

        List<Vector2Int> path =
            new List<Vector2Int>(knockbackPath);

        movementCoroutine = StartCoroutine(
            KnockbackRoutine(path, stepDuration)
        );
    }

    private IEnumerator KnockbackRoutine(
        List<Vector2Int> path,
        float stepDuration)
    {
        GridManager gridManager = GetGridManager();

        if (gridManager == null)
        {
            isBeingKnockedBack = false;
            movementCoroutine = null;
            yield break;
        }

        SetMovingState(true);

        float duration = Mathf.Max(0.01f, stepDuration);

        for (int i = 0; i < path.Count; i++)
        {
            if (attackUnit != null && attackUnit.IsDead())
                break;

            Vector2Int fromTile = GetCurrentTile();
            Vector2Int toTile = path[i];

            if (!gridManager.IsInsideGrid(toTile))
                break;

            if (!gridManager.CanMoveToCell(gameObject, toTile))
                break;

            if (!gridManager.StartMoveUnit(gameObject, fromTile, toTile))
                break;

            BeginGridMove(gridManager, fromTile);

            Vector3 startPosition =
                gridManager.GridToWorldPosition(fromTile);

            Vector3 endPosition =
                gridManager.GridToWorldPosition(toTile);

            Vector2Int tileDirection = toTile - fromTile;

            float elapsed = 0f;
            bool interruptedByDeath = false;

            while (elapsed < duration)
            {
                if (attackUnit != null && attackUnit.IsDead())
                {
                    interruptedByDeath = true;
                    break;
                }

                elapsed += Time.deltaTime;

                float t = Mathf.Clamp01(elapsed / duration);

                Vector3 position = Vector3.Lerp(
                    startPosition,
                    endPosition,
                    t
                );

                position.y +=
                    4f * knockbackArcHeight * t * (1f - t);

                transform.position = position;

                yield return null;
            }

            if (interruptedByDeath)
            {
                transform.position = startPosition;

                FinishGridMove(gridManager, fromTile);

                break;
            }

            transform.position = endPosition;

            FinishGridMove(gridManager, toTile);

            if (tilePin != null)
                tilePin.SetTile(toTile);

            if (attackUnit != null)
                attackUnit.SetLogicalGridPosition(toTile);

            SetFacingDirection(tileDirection);

            if (animationController != null)
                animationController.SetMovementDirection(tileDirection);

            yield return null;
        }

        StopWalkAnimation();

        SetMovingState(false);

        isBeingKnockedBack = false;

        movementCoroutine = null;
    }

    private void UpdateWalkAnimation(Vector2Int direction)
    {
        if (animationController != null)
            animationController.SetMovementDirection(direction);
    }

    private void StopWalkAnimation()
    {
        if (animationController != null)
            animationController.PlayIdle();
    }

    public bool GetPreviewPath(
        Vector2Int destination,
        List<Vector2Int> result)
    {
        if (result == null)
            return false;

        result.Clear();

        UnitMoveBrainManager manager =
            UnitMoveBrainManager.Instance;

        if (manager == null)
            return false;

        Vector2Int start = GetCurrentTile();

        return manager.FindPath(
            start,
            destination,
            CanWalkDiagonally(),
            result,
            gameObject
        );
    }

    public void GetReachableCells(List<Vector2Int> result)
    {
        if (result == null)
            return;

        result.Clear();

        UnitMoveBrainManager manager =
            UnitMoveBrainManager.Instance;

        if (manager == null || GetGridManager() == null)
            return;

        manager.GetReachableCells(
            GetCurrentTile(),
            stepsRemaining,
            CanWalkDiagonally(),
            result,
            gameObject
        );
    }

    public bool CanUseAIMovement()
    {
        return attackUnit != null
            && !attackUnit.IsDead()
            && attackUnit.GetTeam() != Team.Player;
    }

    public bool TryGetKnockbackLandingTile(
        Vector2Int explosionCenter,
        int distance,
        out Vector2Int landingTile)
    {
        landingTile = GetCurrentTile();

        if (distance <= 0)
            return false;

        GridManager gridManager = GetGridManager();

        if (gridManager == null)
            return false;

        Vector2Int currentTile = GetCurrentTile();

        Vector2 rawDirection = new Vector2(
            currentTile.x - explosionCenter.x,
            currentTile.y - explosionCenter.y
        );

        if (rawDirection.sqrMagnitude < 0.0001f)
            return false;

        Vector2 direction =
            GetQuantizedKnockbackDirection(rawDirection);

        // Reused list: this runs for previews while aiming.
        List<Vector2Int> predictionPath = knockbackPredictionPath;

        BuildKnockbackPath(
            currentTile,
            direction,
            distance,
            predictionPath
        );

        int reachable = CountKnockbackTiles(gridManager, predictionPath);

        if (reachable > 0)
            landingTile = predictionPath[reachable - 1];

        return landingTile != currentTile;
    }

    private readonly List<Vector2Int> knockbackPredictionPath = new List<Vector2Int>(64);

    // How many tiles of the knockback path can be entered, in order.
    private int CountKnockbackTiles(GridManager gridManager, List<Vector2Int> path)
    {
        int count = 0;

        for (int i = 0; i < path.Count; i++)
        {
            Vector2Int nextTile = path[i];

            if (!gridManager.IsInsideGrid(nextTile))
                break;

            if (!gridManager.CanMoveToCell(gameObject, nextTile))
                break;

            count++;
        }

        return count;
    }
}
