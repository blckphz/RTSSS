using UnityEngine;

public class ExplosiveBarrel : MonoBehaviour
{
    [Header("Explosion Ability")]

    [SerializeField]
    private AbilitySO explosionAbility;

    [Header("Explosion")]

    [SerializeField]
    private GameObject explosionPrefab;

    private HealthManager healthManager;

    private GridManager gridManager;

    private int previousHealth;

    private bool hasExploded;

    private void Awake()
    {
        healthManager =
            GetComponent<HealthManager>();
    }

    private void Start()
    {
        gridManager =
            FindFirstObjectByType<GridManager>();

        if (healthManager != null)
        {
            previousHealth =
                healthManager.GetHealth();
        }
    }

    private void OnEnable()
    {
        HealthManager.OnHealthChanged +=
            HandleHealthChanged;
    }

    private void OnDisable()
    {
        HealthManager.OnHealthChanged -=
            HandleHealthChanged;
    }

    private void HandleHealthChanged(
        HealthManager changedHealth
    )
    {
        // Ignore other units.
        if (changedHealth != healthManager)
        {
            return;
        }

        int currentHealth =
            healthManager.GetHealth();

        if (
            currentHealth < previousHealth &&
            !hasExploded
        )
        {
            ActivateExplosion();
        }

        previousHealth =
            currentHealth;
    }

    private void ActivateExplosion()
    {
        if (hasExploded)
        {
            return;
        }

        hasExploded = true;

        if (explosionAbility == null)
        {
            return;
        }

        if (explosionPrefab == null)
        {
            return;
        }

        if (gridManager == null)
        {
            gridManager =
                FindFirstObjectByType<GridManager>();
        }

        if (gridManager == null)
        {
            return;
        }

        int explosionDamage =
            explosionAbility.GetEffectiveDamage(
                gameObject
            );

        int explosionRadius =
            explosionAbility.GetEffectiveRange(
                gameObject
            );

        AbilitySO.RangeShape explosionShape =
            explosionAbility.GetRangeShape();

        Vector2Int barrelTile =
            gridManager.WorldToGridPosition(
                transform.position
            );

        Vector3 explosionPosition =
            gridManager.GridToWorldPosition(
                barrelTile
            );

        // Keep the explosion on the
        // same Z level as the barrel.

        explosionPosition.z =
            transform.position.z;

        GameObject explosionObject =
            Instantiate(
                explosionPrefab,
                explosionPosition,
                Quaternion.identity
            );

        ExplosionAttack explosion =
            explosionObject.GetComponent<ExplosionAttack>();

        if (explosion == null)
        {
            Destroy(
                explosionObject
            );

            return;
        }

        explosion.SetOwner(
            gameObject
        );

        explosion.SetExplosionDamage(
            explosionDamage
        );

        explosion.SetExplosionRadius(
            explosionRadius
        );

        explosion.SetExplosionShape(
            explosionShape
        );

        // Crits and damage type come from the barrel's ability.
        explosion.SetSourceAbility(
            explosionAbility
        );

        explosion.Explode();
    }
}