
using UnityEngine;

public class BarrelBehav : MonoBehaviour
{
    [Header("Spawn Enemy")]
    [SerializeField] private GameObject enemyPrefab;

    [SerializeField, Range(0f, 1f)]
    private float spawnChance = 0.5f;

    [Header("Spawn Position")]
    [SerializeField] private Vector3 spawnOffset = Vector3.zero;

    private void OnEnable()
    {
        HealthManager.OnDie += HandleUnitDeath;
    }

    private void OnDisable()
    {
        HealthManager.OnDie -= HandleUnitDeath;
    }

    private void HandleUnitDeath(HealthManager deadUnit)
    {
        // Only react when this barrel dies.
        if (deadUnit.gameObject != gameObject)
            return;

        SpawnEnemy();
    }

    private void SpawnEnemy()
    {
        if (enemyPrefab == null)
        {
            Debug.LogWarning(
                "Barrel has no enemy prefab assigned!",
                this
            );
            return;
        }

        // 50/50 chance by default.
        if (Random.value > spawnChance)
            return;

        Vector3 spawnPosition = transform.position + spawnOffset;

        Instantiate(
            enemyPrefab,
            spawnPosition,
            Quaternion.identity
        );
    }
}
