using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class UnitSelectorManager : MonoBehaviour
{
    [Header("Input Actions")]
    [SerializeField] private InputActionReference upAction;
    [SerializeField] private InputActionReference downAction;
    [SerializeField] private InputActionReference leftAction;
    [SerializeField] private InputActionReference rightAction;

    [Header("Navigation")]
    [SerializeField, Min(0f)]
    private float directionWeight = 1000f;

    [SerializeField, Range(0f, 89f)]
    private float maximumNavigationAngle = 85f;

    [SerializeField]
    private bool preventSelectionWhileMoving = true;

    [SerializeField]
    private bool preventSelectionWhileRotating = true;

    private readonly List<HoverInfoTrigger> selectableObjects = new();

    private GridManager gridManager;

    private void OnEnable()
    {
        EnableAction(upAction);
        EnableAction(downAction);
        EnableAction(leftAction);
        EnableAction(rightAction);
    }

    private void OnDisable()
    {
        DisableAction(upAction);
        DisableAction(downAction);
        DisableAction(leftAction);
        DisableAction(rightAction);
    }

    private void Update()
    {
        Vector2Int direction;
        string inputName;

        if (WasPressed(upAction))
        {
            direction = Vector2Int.up;
            inputName = "UP";
        }
        else if (WasPressed(downAction))
        {
            direction = Vector2Int.down;
            inputName = "DOWN";
        }
        else if (WasPressed(leftAction))
        {
            direction = Vector2Int.left;
            inputName = "LEFT";
        }
        else if (WasPressed(rightAction))
        {
            direction = Vector2Int.right;
            inputName = "RIGHT";
        }
        else
        {
            return;
        }

        if (UIManager.CurrentSelection == null)
        {
            return;
        }

        // Paused: the arrow keys must not change the selection behind the menu.
        if (EscManager.isPaused)
            return;

        if (IsNavigationBlocked())
        {
            return;
        }

        SelectInDirection(direction, inputName);
    }

    private void EnableAction(InputActionReference action)
    {
        if (action != null && action.action != null)
            action.action.Enable();
    }

    private void DisableAction(InputActionReference action)
    {
        if (action != null && action.action != null)
            action.action.Disable();
    }

    private bool WasPressed(InputActionReference action)
    {
        return action != null &&
               action.action != null &&
               action.action.WasPressedThisFrame();
    }

    private bool IsNavigationBlocked()
    {
        if (preventSelectionWhileMoving)
        {
            if (UnitMoveBrain.IsAnyUnitMoving)
                return true;

            if (UnitMoveBrainManager.IsUnitMoving)
                return true;
        }

        if (preventSelectionWhileRotating &&
            BoardViewController.Instance != null &&
            BoardViewController.Instance.IsRotating())
            return true;

        return false;
    }

    private void SelectInDirection(
        Vector2Int inputDirection,
        string inputName)
    {
        HoverInfoTrigger currentTrigger = UIManager.CurrentSelection;

        if (currentTrigger == null)
            return;

        Vector2 currentPosition =
            GetSelectablePosition(currentTrigger);

        Vector2Int desiredDirection =
            RotateDirectionForBoard(inputDirection);

        // Every trigger registers itself; inactive ones are skipped below.
        IReadOnlyList<HoverInfoTrigger> allTriggers = HoverInfoTrigger.All;

        selectableObjects.Clear();

        for (int i = 0; i < allTriggers.Count; i++)
        {
            if (IsValidSelectable(allTriggers[i]))
                selectableObjects.Add(allTriggers[i]);
        }

        HoverInfoTrigger bestTarget = null;
        float bestScore = float.MaxValue;

        foreach (HoverInfoTrigger candidate in selectableObjects)
        {
            if (candidate == currentTrigger)
                continue;

            Vector2 candidatePosition =
                GetSelectablePosition(candidate);

            Vector2 difference =
                candidatePosition - currentPosition;

            if (difference.sqrMagnitude < 0.001f)
                continue;

            Vector2 normalizedDifference =
                difference.normalized;

            float dot = Vector2.Dot(
                normalizedDifference,
                (Vector2)desiredDirection
            );

            if (dot <= 0f)
            {
                continue;
            }

            float angle =
                Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) *
                Mathf.Rad2Deg;

            if (angle > maximumNavigationAngle)
            {
                continue;
            }

            float distance = difference.magnitude;

            float score =
                angle * directionWeight + distance;

            if (score < bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }

        if (bestTarget == null)
        {
            return;
        }

        UIManager.SelectObject(bestTarget);
    }

    private Vector2 GetSelectablePosition(HoverInfoTrigger trigger)
    {
        if (trigger == null)
            return Vector2.zero;

        AttackUnit unit = trigger.GetAttackUnit();

        // Characters use their logical grid position.
        if (unit != null)
        {
            Vector2Int gridPosition =
                unit.GetLogicalGridPosition();

            return gridPosition;
        }

        // Obstacles without AttackUnit use their world position.
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager != null)
        {
            Vector3 worldPosition =
                trigger.transform.position;

            Vector2Int gridPosition =
                gridManager.WorldToGridPosition(worldPosition);

            return gridPosition;
        }

        Vector3 position = trigger.transform.position;

        return new Vector2(position.x, position.y);
    }

    private Vector2Int RotateDirectionForBoard(Vector2Int direction)
    {
        if (BoardViewController.Instance == null)
            return direction;

        int rotation =
            BoardViewController.Instance.GetCurrentRotation();

        rotation = ((rotation % 360) + 360) % 360;

        switch (rotation)
        {
            case 90:
                return new Vector2Int(
                    direction.y,
                    -direction.x
                );

            case 180:
                return new Vector2Int(
                    -direction.x,
                    -direction.y
                );

            case 270:
                return new Vector2Int(
                    -direction.y,
                    direction.x
                );

            default:
                return direction;
        }
    }

    private bool IsValidSelectable(HoverInfoTrigger trigger)
    {
        if (trigger == null)
            return false;

        if (!trigger.gameObject.activeInHierarchy)
            return false;

        // Obstacles do not need AttackUnit or CharacterData.
        // Any active object with HoverInfoTrigger is selectable.
        return true;
    }
}
