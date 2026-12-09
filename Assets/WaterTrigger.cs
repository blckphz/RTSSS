
using UnityEngine;
using UnityEngine.Tilemaps;

// This component does nothing. It used to search the scene for the
// lobster boss every frame and never used the result.
//
// It is still on an object in GameScene. Remove the component there,
// then this file can be deleted.
public class WaterTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Tilemap sandTilemap;
}
