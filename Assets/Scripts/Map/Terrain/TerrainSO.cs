using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// One kind of ground: Water, Mud, Lava...
//
// A square is this terrain when any tilemap has one of these tiles on
// it. Units touching it get the status effect while they stand there.
[CreateAssetMenu(
    fileName = "NewTerrain",
    menuName = "Terrain/Terrain"
)]
public class TerrainSO : ScriptableObject
{
    [Tooltip("The tile(s) from your palette that are this terrain.")]
    [SerializeField] private List<TileBase> tiles = new List<TileBase>();

    [Tooltip("Status a unit has while it touches this terrain (e.g. On Water).")]
    [SerializeField] private StatusEffectSO status;

    [Tooltip("Which teams get the status.")]
    [SerializeField] private bool affectsEnemies = true;
    [SerializeField] private bool affectsPlayers;
    [SerializeField] private bool affectsAllies;

    [Tooltip("Tick for water: the lobster and \"is in water\" checks use it.")]
    [SerializeField] private bool isWater;

    public StatusEffectSO GetStatus() => status;
    public bool IsWater() => isWater;

    public bool MatchesTile(TileBase tile)
    {
        return tile != null && tiles.Contains(tile);
    }

    public bool Affects(AttackUnit unit)
    {
        switch (unit.GetTeam())
        {
            case Team.Enemy: return affectsEnemies;
            case Team.Player: return affectsPlayers;
            case Team.Ally: return affectsAllies;
            default: return false;
        }
    }
}
