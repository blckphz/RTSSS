using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class BoardViewController : MonoBehaviour
{
    public static BoardViewController Instance { get; private set; }

    [Header("Board")]
    [SerializeField] private Transform boardTransform;

    [Header("Grid")]
    [SerializeField] private GridManager gridManager;
    [SerializeField] private int gridWidth = 11;
    [SerializeField] private int gridHeight = 11;
    [SerializeField] private float cellSize = 1f;

    [Header("Input")]
    [SerializeField] private InputActionReference rotateLeftAction;
    [SerializeField] private InputActionReference rotateRightAction;

    [Header("Rotation")]
    [SerializeField] private float rotationDuration = 0.3f;
    [SerializeField] private bool blockInputDuringRotation = true;
    [SerializeField] private bool rotateUnits = true;

    [Header("Movement / Round Rotation Lock")]
    [SerializeField] private bool preventRotationWhileUnitsMove = true;
    [SerializeField] private bool preventRotationDuringEnemyTurn = true;
    [SerializeField] private RoundManager roundManager;

    [Header("Start")]
    [SerializeField] private int startingRotation = 0;

    [Header("Rotation Selection")]
    [SerializeField] private bool deselectUnitWhenRotating = true;

    private int currentRotation;
    private bool isRotating;
    private Coroutine rotationCoroutine;
    private Vector3 rotationCenter;

    private bool restoreAbilityHighlightAfterRotation;

    private readonly List<Transform> externalUnits =
        new List<Transform>();

    private GameObject selectedUnitBeforeRotation;
    private bool restoreUnitRangeAfterRotation;

    private int activeMeleeCount = 0;

    public void RegisterMelee()
    {
        activeMeleeCount++;
    }

    public void UnregisterMelee()
    {
        activeMeleeCount = Mathf.Max(0, activeMeleeCount - 1);
    }

    public bool IsMeleeActive()
    {
        return activeMeleeCount > 0;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (boardTransform == null)
        {
            return;
        }

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        currentRotation = NormalizeRotation(startingRotation);

        CalculateGridCenter();
        FindExternalUnits();

        if (currentRotation != 0)
            RotateEverythingInstant(currentRotation);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void OnEnable()
    {
        if (rotateLeftAction != null)
        {
            rotateLeftAction.action.performed += OnRotateLeft;
            rotateLeftAction.action.Enable();
        }

        if (rotateRightAction != null)
        {
            rotateRightAction.action.performed += OnRotateRight;
            rotateRightAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (rotateLeftAction != null)
        {
            rotateLeftAction.action.performed -= OnRotateLeft;
            rotateLeftAction.action.Disable();
        }

        if (rotateRightAction != null)
        {
            rotateRightAction.action.performed -= OnRotateRight;
            rotateRightAction.action.Disable();
        }
    }

    private bool IsRotationBlocked()
    {
        if (EscManager.isPaused)
            return true;

        if (ArrowProjectile.IsAnyProjectileAlive)
            return true;

        // Block rotation while any melee exists
        if (IsMeleeActive())
            return true;

        if (preventRotationWhileUnitsMove &&
            UnitMoveBrain.IsAnyUnitMoving)
            return true;

        if (preventRotationDuringEnemyTurn &&
            roundManager != null &&
            roundManager.IsEnemyTurn())
            return true;

        return false;
    }

    private void OnRotateLeft(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        if (blockInputDuringRotation && isRotating)
            return;

        if (IsRotationBlocked())
            return;

        RotateLeft();
    }

    private void OnRotateRight(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        if (blockInputDuringRotation && isRotating)
            return;

        if (IsRotationBlocked())
            return;

        RotateRight();
    }

    public void RotateLeft()
    {
        RotateTo(currentRotation + 90);
    }

    public void RotateRight()
    {
        RotateTo(currentRotation - 90);
    }

    public void RotateTo(int targetRotation)
    {
        if (boardTransform == null)
            return;

        if (IsRotationBlocked())
            return;

        if (blockInputDuringRotation && isRotating)
            return;

        targetRotation = NormalizeRotation(targetRotation);

        if (targetRotation == currentRotation)
            return;

        CaptureSelectionStateBeforeRotation();

        if (deselectUnitWhenRotating)
            HideHighlightVisualsBeforeRotation();

        if (rotationCoroutine != null)
            StopCoroutine(rotationCoroutine);

        rotationCoroutine =
            StartCoroutine(RotateBoardCoroutine(targetRotation));
    }

    private void SetEnemyHologramRotationState(bool rotating)
    {
        HologramManager hologramManager =
            FindFirstObjectByType<HologramManager>();

        if (hologramManager == null)
        {
            return;
        }

        if (rotating)
        {
            hologramManager.OnBoardRotationStarted();
        }
        else
        {
            hologramManager.OnBoardRotationFinished();
        }
    }

    private void CaptureSelectionStateBeforeRotation()
    {
        restoreAbilityHighlightAfterRotation = false;
        restoreUnitRangeAfterRotation = false;
        selectedUnitBeforeRotation = null;

        HoverInfoTrigger selection = UIManager.CurrentSelection;

        if (selection == null)
            return;

        AttackUnit attackUnit = selection.GetAttackUnit();

        bool isValidCharacter =
            attackUnit != null &&
            !attackUnit.IsDead() &&
            selection.GetCharacterData() != null;

        if (!isValidCharacter)
        {
            return;
        }

        selectedUnitBeforeRotation = selection.gameObject;
        restoreUnitRangeAfterRotation = true;

        CanvasInfoManager canvasInfoManager =
            FindFirstObjectByType<CanvasInfoManager>();

        if (canvasInfoManager == null)
            return;

        if (!canvasInfoManager.HasSelectedAbility())
            return;

        AbilitySO ability =
            canvasInfoManager.GetSelectedAbility();

        if (ability == null)
            return;

        restoreAbilityHighlightAfterRotation = true;
    }

    private void HideHighlightVisualsBeforeRotation()
    {
        GridHighlightManager highlightManager =
            FindFirstObjectByType<GridHighlightManager>();

        if (highlightManager == null)
            return;

        highlightManager.ClearVisualsForBoardRotation();
    }

    private IEnumerator RotateBoardCoroutine(int targetRotation)
    {
        isRotating = true;

        SetEnemyHologramRotationState(true);

        CalculateGridCenter();
        FindExternalUnits();

        float totalAngle =
            Mathf.DeltaAngle(currentRotation, targetRotation);

        float elapsed = 0f;

        while (elapsed < rotationDuration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(elapsed / rotationDuration);

            float smoothProgress =
                Mathf.SmoothStep(0f, 1f, progress);

            float currentAngle =
                totalAngle * smoothProgress;

            float previousProgress =
                Mathf.Clamp01(
                    (elapsed - Time.deltaTime) / rotationDuration
                );

            float previousSmoothProgress =
                Mathf.SmoothStep(0f, 1f, previousProgress);

            float previousAngle =
                totalAngle * previousSmoothProgress;

            float frameAngle =
                currentAngle - previousAngle;

            boardTransform.RotateAround(
                rotationCenter,
                Vector3.forward,
                frameAngle
            );

            if (rotateUnits)
                RotateExternalUnits(frameAngle);

            yield return null;
        }

        float finalCorrection =
            Mathf.DeltaAngle(
                boardTransform.eulerAngles.z,
                targetRotation
            );

        if (Mathf.Abs(finalCorrection) > 0.001f)
        {
            boardTransform.RotateAround(
                rotationCenter,
                Vector3.forward,
                finalCorrection
            );

            if (rotateUnits)
                RotateExternalUnits(finalCorrection);
        }

        currentRotation = targetRotation;

        isRotating = false;
        rotationCoroutine = null;

        yield return null;
        yield return new WaitForEndOfFrame();

        // 2D colliders: the board's hit boxes must match the new rotation.
        Physics2D.SyncTransforms();

        yield return StartCoroutine(
            RefreshHighlightsAfterRotation()
        );

        if (restoreUnitRangeAfterRotation)
        {
            yield return StartCoroutine(
                RestoreSelectedUnitRangeAfterRotation()
            );
        }

        if (restoreAbilityHighlightAfterRotation)
        {
            yield return null;
            yield return new WaitForEndOfFrame();

            RestoreAbilityHighlightAfterRotation();
        }

        restoreAbilityHighlightAfterRotation = false;
        restoreUnitRangeAfterRotation = false;
        selectedUnitBeforeRotation = null;

        SetEnemyHologramRotationState(false);
    }

    private IEnumerator RefreshHighlightsAfterRotation()
    {
        GridHighlightManager highlightManager =
            FindFirstObjectByType<GridHighlightManager>();

        if (highlightManager == null)
            yield break;

        yield return StartCoroutine(
            highlightManager.RefreshAfterBoardRotation()
        );

        yield return null;
        yield return new WaitForEndOfFrame();
    }

    private IEnumerator RestoreSelectedUnitRangeAfterRotation()
    {
        if (selectedUnitBeforeRotation == null)
        {
            yield break;
        }

        HoverInfoTrigger trigger =
            selectedUnitBeforeRotation.GetComponent<HoverInfoTrigger>();

        if (trigger == null ||
            trigger.GetAttackUnit() == null ||
            trigger.GetCharacterData() == null ||
            trigger.GetAttackUnit().IsDead())
        {
            yield break;
        }

        if (UIManager.CurrentSelection == null)
        {
            yield break;
        }

        GameObject currentSelectedObject =
            UIManager.CurrentSelection.gameObject;

        if (currentSelectedObject != selectedUnitBeforeRotation)
        {
            yield break;
        }

        GridHighlightBrain highlightBrain =
            FindFirstObjectByType<GridHighlightBrain>();

        if (highlightBrain != null)
        {
            highlightBrain.RefreshActiveHighlights();
        }

        yield return null;
        yield return new WaitForEndOfFrame();
    }

    private void RestoreAbilityHighlightAfterRotation()
    {
        GridHighlightManager highlightManager =
            FindFirstObjectByType<GridHighlightManager>();

        if (highlightManager == null)
            return;

        if (UIManager.CurrentSelection == null)
            return;

        CanvasInfoManager canvasInfoManager =
            FindFirstObjectByType<CanvasInfoManager>();

        if (canvasInfoManager == null ||
            !canvasInfoManager.HasSelectedAbility())
            return;

        AbilitySO ability =
            canvasInfoManager.GetSelectedAbility();

        if (ability == null)
            return;

        GameObject selectedUnit =
            UIManager.CurrentSelection.gameObject;

        if (selectedUnit == null)
            return;

        GridManager currentGridManager = gridManager;

        if (currentGridManager == null)
            currentGridManager =
                FindFirstObjectByType<GridManager>();

        if (currentGridManager == null)
            return;

        List<Vector2Int> abilityTiles =
            ability.GetRangeTiles(
                currentGridManager,
                selectedUnit
            );

        if (abilityTiles == null)
            return;

        highlightManager.SetCurrentAbility(ability);

        highlightManager.ShowAbilityTiles(
            abilityTiles,
            selectedUnit,
            false
        );
    }

    private void RotateExternalUnits(float angle)
    {
        for (int i = externalUnits.Count - 1; i >= 0; i--)
        {
            Transform unit = externalUnits[i];

            if (unit == null)
            {
                externalUnits.RemoveAt(i);
                continue;
            }

            if (unit.IsChildOf(boardTransform))
                continue;

            Vector3 offset =
                unit.position - rotationCenter;

            Quaternion rotation =
                Quaternion.AngleAxis(angle, Vector3.forward);

            offset = rotation * offset;

            unit.position = rotationCenter + offset;
        }
    }

    private void FindExternalUnits()
    {
        externalUnits.Clear();

        if (!rotateUnits)
            return;

        AttackUnit[] units =
            FindObjectsByType<AttackUnit>(
                FindObjectsSortMode.None
            );

        for (int i = 0; i < units.Length; i++)
        {
            if (units[i] == null)
                continue;

            Transform unit = units[i].transform;

            if (unit.IsChildOf(boardTransform))
                continue;

            externalUnits.Add(unit);
        }
    }

    private void RotateEverythingInstant(int rotation)
    {
        if (rotation == 0)
            return;

        CalculateGridCenter();

        float angle = Mathf.DeltaAngle(0f, rotation);

        boardTransform.RotateAround(
            rotationCenter,
            Vector3.forward,
            angle
        );

        if (rotateUnits)
        {
            FindExternalUnits();

            for (int i = 0; i < externalUnits.Count; i++)
            {
                Transform unit = externalUnits[i];

                if (unit == null)
                    continue;

                if (unit.IsChildOf(boardTransform))
                    continue;

                Vector3 offset =
                    unit.position - rotationCenter;

                offset =
                    Quaternion.AngleAxis(
                        angle,
                        Vector3.forward
                    ) * offset;

                unit.position = rotationCenter + offset;
            }
        }
    }

    private void CalculateGridCenter()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager != null)
        {
            Grid grid = gridManager.GetGrid();

            if (grid != null)
            {
                rotationCenter =
                    gridManager.GridToWorldPosition(Vector2Int.zero);

                return;
            }
        }

        float centerX =
            (gridWidth - 1) * cellSize * 0.5f;

        float centerY =
            (gridHeight - 1) * cellSize * 0.5f;

        Vector3 localCenter =
            new Vector3(centerX, centerY, 0f);

        rotationCenter =
            boardTransform.TransformPoint(localCenter);
    }

    private int NormalizeRotation(int rotation)
    {
        rotation %= 360;

        if (rotation < 0)
            rotation += 360;

        return rotation;
    }

    public int GetCurrentRotation()
    {
        return currentRotation;
    }

    public bool IsRotating()
    {
        return isRotating;
    }

    public Vector3 GetRotationCenter()
    {
        return rotationCenter;
    }

    public Transform GetBoardTransform()
    {
        return boardTransform;
    }

    public bool IsRotationCurrentlyBlocked()
    {
        return IsRotationBlocked();
    }
}
