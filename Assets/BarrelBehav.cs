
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
        if (deadUnit == null)
            return;

        // Only react when this barrel dies.
        if (deadUnit.gameObject != gameObject)
            return;

        // Capture the ID before the barrel is deactivated.
        long killingAttackId = deadUnit.LastDamageAttackId;

        SpawnEnemy(killingAttackId);
    }

    private void SpawnEnemy(long killingAttackId)
    {
        if (enemyPrefab == null)
        {
            Debug.LogWarning(
                "Barrel has no enemy prefab assigned!",
                this
            );
            return;
        }

        if (Random.value > spawnChance)
            return;

        Vector3 spawnPosition =
            transform.position + spawnOffset;

        GameObject spawnedEnemy = Instantiate(
            enemyPrefab,
            spawnPosition,
            Quaternion.identity
        );

        if (spawnedEnemy == null)
            return;

        // Protect the spawned enemy from the attack
        // that destroyed this barrel.
        HealthManager spawnedHealth =
            spawnedEnemy.GetComponent<HealthManager>();

        if (spawnedHealth != null)
        {
            spawnedHealth.SetProtectedAttackId(killingAttackId);
        }
        else
        {
            Debug.LogWarning(
                "Spawned enemy has no HealthManager component.",
                spawnedEnemy
            );
        }
    }
}
