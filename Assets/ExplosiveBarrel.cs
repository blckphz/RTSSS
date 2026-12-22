using System.Collections.Generic;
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

    // Who set the barrel off. For a chain of barrels, the one who set
    // off the first barrel. The hero is only hurt by a barrel when an
    // enemy set it off (a skeleton shooting it), never by their own.
    private GameObject instigator;

    public GameObject GetInstigator() => instigator;

    public bool HasExploded() => hasExploded;

    // Every barrel in the level that can still explode.
    private static readonly List<ExplosiveBarrel> armed = new List<ExplosiveBarrel>();

    public static IReadOnlyList<ExplosiveBarrel> Armed => armed;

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

        if (!hasExploded && !armed.Contains(this))
            armed.Add(this);
    }

    private void OnDisable()
    {
        HealthManager.OnHealthChanged -=
            HandleHealthChanged;

        armed.Remove(this);
    }

    // The tile the barrel stands on.
    public Vector2Int GetTile(GridManager grid)
    {
        AttackUnit unit = GetComponent<AttackUnit>();

        if (unit != null)
            return unit.GetLogicalGridPosition();

        return grid != null
            ? grid.WorldToGridPosition(transform.position)
            : Vector2Int.zero;
    }

    // Every tile the blast would cover, with the same radius and shape
    // as the real explosion.
    public void GetBlastTiles(GridManager grid, List<Vector2Int> result)
    {
        result.Clear();

        if (grid == null || explosionAbility == null)
            return;

        int radius = explosionAbility.GetEffectiveRange(gameObject);
        AbilitySO.RangeShape shape = explosionAbility.GetRangeShape();
        Vector2Int center = GetTile(grid);

        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                if (!ExplosionAttack.IsInsideExplosionShape(x, y, radius, shape))
                    continue;

                Vector2Int tile = center + new Vector2Int(x, y);

                if (grid.IsInsideGrid(tile))
                    result.Add(tile);
            }
        }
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
        armed.Remove(this);

        instigator = healthManager != null
            ? healthManager.LastDamageSource
            : null;

        // Set off by another barrel: the one who started the chain.
        ExplosiveBarrel sourceBarrel = instigator != null
            ? instigator.GetComponent<ExplosiveBarrel>()
            : null;

        if (sourceBarrel != null && sourceBarrel != this)
            instigator = sourceBarrel.GetInstigator();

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

        explosion.SetInstigator(
            instigator
        );

        explosion.Explode();
    }
}