using System.Collections.Generic;
using UnityEngine;

public interface IGridHighlight
{
    void SetPlacementTile(
        Vector2Int position
    );

    void ClearPlacementTile();

    void ShowAbilityRange(
        Vector2Int centerPosition,
        int range
    );

    void ShowAbilityCells(
        Vector2Int origin,
        List<Vector2Int> positions
    );

    void ShowAbilityCell(
        Vector2Int position
    );

    void ClearAbilityRange();

    void ShowAttackCell(
        Vector2Int position
    );

    void ShowAttackCells(
        List<Vector2Int> positions
    );

    void ShowAttackRange(
        Vector2Int centerPosition,
        int range
    );

    void ClearAttackCells();
}