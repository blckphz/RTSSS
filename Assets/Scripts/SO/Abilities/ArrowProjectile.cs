using System.Collections.Generic;
using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Transform spriteTransform;

    [Header("Rotation")]
    [SerializeField] private float rotationOffset = 90f;
    [SerializeField] private bool rotateWhileFlying = false;
    [SerializeField] private float rotationSpeed = 360f;

    [Header("Piercing")]
    [SerializeField] private float collisionRadius = 0.15f;

    [Header("Lifetime")]
    [SerializeField] private float lifetime = 5f;

    [Header("Target Hitbox")]
    [SerializeField] private string attackHitboxName = "AttackHitbox";

    private static int activeProjectileCount = 0;

    public static bool IsAnyProjectileAlive =>
        activeProjectileCount > 0;

    public static int ActiveProjectileCount =>
        activeProjectileCount;

    private GameObject owner;
    private AbilitySO ability;

    private Vector2 direction;

    private float speed;
    private int damage;
    private int maxTargets;

    private int targetsHit;

    private float lifetimeTimer;

    private bool initialized;

    // Unique ID belonging to this specific arrow.
    private long attackId;

    private readonly HashSet<GameObject> hitTargets =
        new HashSet<GameObject>();

    private void Update()
    {
        if (!initialized)
            return;

        lifetimeTimer -= Time.deltaTime;

        if (lifetimeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        Vector2 previousPosition = transform.position;

        Move();
        CheckForTargets(previousPosition);

        if (rotateWhileFlying)
            RotateWhileFlying();
        else
            RefreshRotation();
    }

    private void OnDestroy()
    {
        if (initialized)
        {
            activeProjectileCount =
                Mathf.Max(0, activeProjectileCount - 1);

            // End this particular attack.
            CombatAttackId.Unregister(attackId);

            initialized = false;
        }
    }

    public void Initialize(
        GameObject owner,
        Vector3 direction,
        float speed,
        int damage,
        int maxTargets,
        AbilitySO ability,
        long attackId)
    {
        // Handle reinitialization safely.
        if (initialized)
        {
            CombatAttackId.Unregister(this.attackId);
        }
        else
        {
            activeProjectileCount++;
        }

        this.owner = owner;

        this.direction = new Vector2(
            direction.x,
            direction.y
        ).normalized;

        this.speed = Mathf.Max(0.01f, speed);
        this.damage = damage;
        this.maxTargets = Mathf.Max(1, maxTargets);
        this.ability = ability;

        this.attackId = attackId;

        targetsHit = 0;
        hitTargets.Clear();

        lifetimeTimer = lifetime;

        // Register this arrow's attack.
        CombatAttackId.Register(attackId);

        initialized = true;

        RefreshRotation();
    }

    private void Move()
    {
        Vector3 movement =
            (Vector3)(direction * speed * Time.deltaTime);

        transform.position += movement;
    }

    private void RotateWhileFlying()
    {
        Transform target =
            spriteTransform != null
                ? spriteTransform
                : transform;

        target.Rotate(
            0f,
            0f,
            rotationSpeed * Time.deltaTime
        );
    }

    private void RefreshRotation()
    {
        if (direction.sqrMagnitude <= 0.0001f)
            return;

        float angle =
            Mathf.Atan2(
                direction.y,
                direction.x
            ) * Mathf.Rad2Deg;

        float finalAngle = angle + rotationOffset;

        Quaternion rotation =
            Quaternion.Euler(0f, 0f, finalAngle);

        if (spriteTransform != null)
            spriteTransform.rotation = rotation;
        else
            transform.rotation = rotation;
    }

    private readonly List<Collider2D> frameHits = new List<Collider2D>();

    // Checks the whole path travelled this frame, not just where the
    // projectile ended up, so a fast projectile (or a slow frame) cannot
    // skip over a small hitbox.
    private void CheckForTargets(Vector2 previousPosition)
    {
        frameHits.Clear();

        Vector2 currentPosition = transform.position;
        Vector2 travel = currentPosition - previousPosition;

        if (travel.sqrMagnitude > 0.000001f)
        {
            foreach (RaycastHit2D sweep in Physics2D.CircleCastAll(
                         previousPosition,
                         collisionRadius,
                         travel.normalized,
                         travel.magnitude))
            {
                if (sweep.collider != null && !frameHits.Contains(sweep.collider))
                    frameHits.Add(sweep.collider);
            }
        }

        foreach (Collider2D overlap in Physics2D.OverlapCircleAll(
                     currentPosition,
                     collisionRadius))
        {
            if (overlap != null && !frameHits.Contains(overlap))
                frameHits.Add(overlap);
        }

        foreach (Collider2D hit in frameHits)
        {
            if (hit == null)
                continue;

            if (!hit.gameObject.activeInHierarchy)
                continue;

            AttackUnit targetUnit =
                hit.GetComponentInParent<AttackUnit>();

            if (targetUnit == null)
                continue;

            GameObject targetObject = targetUnit.gameObject;

            // Ignore the owner.
            if (targetObject == owner)
                continue;

            // Prevent hitting the same unit more than once.
            if (hitTargets.Contains(targetObject))
                continue;

            // Units with a dedicated AttackHitbox are only hit there.
            // Units without one (the heroes, turrets, pets) are hit on
            // any of their own colliders.
            Collider2D attackHitbox =
                GetAttackHitbox(targetObject);

            if (attackHitbox != null && hit != attackHitbox)
                continue;

            // Check whether the target is alive.
            HealthManager health =
                targetObject.GetComponent<HealthManager>();

            if (health == null || health.IsDead())
                continue;

            // Check team and ability targeting restrictions.
            if (!CanDamage(targetObject))
                continue;

            hitTargets.Add(targetObject);

            DealDamage(targetObject);

            targetsHit++;

            // Destroy projectile after reaching maximum targets.
            if (targetsHit >= maxTargets)
            {
                Destroy(gameObject);
                return;
            }
        }
    }

    private Collider2D GetAttackHitbox(GameObject target)
    {
        if (target == null)
            return null;

        Transform hitboxTransform = null;

        foreach (Transform child in
                 target.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == attackHitboxName)
            {
                hitboxTransform = child;
                break;
            }
        }

        if (hitboxTransform == null)
            return null;

        return hitboxTransform.GetComponent<Collider2D>();
    }

    private bool CanDamage(GameObject target)
    {
        if (owner == null || target == null)
            return false;

        AttackUnit ownerUnit =
            owner.GetComponent<AttackUnit>();

        AttackUnit targetUnit =
            target.GetComponent<AttackUnit>();

        // No friendly fire: abilities set to target "Any" (so they can
        // hit barrels) used to also hit the shooter's own team on the
        // way, e.g. a turret arrow flying through the hero. Explosive
        // barrels can still be shot by anyone the ability allows.
        if (ownerUnit != null &&
            targetUnit != null &&
            ownerUnit.GetTeam() == targetUnit.GetTeam() &&
            target.GetComponentInParent<ExplosiveBarrel>() == null)
        {
            return false;
        }

        if (ability != null)
        {
            return ability.CanTargetObject(
                owner,
                target
            );
        }

        if (ownerUnit == null || targetUnit == null)
            return false;

        return ownerUnit.GetTeam() != targetUnit.GetTeam();
    }

    private void DealDamage(GameObject target)
    {
        if (target == null)
            return;

        HealthManager health =
            target.GetComponent<HealthManager>();

        if (health == null)
            return;

        AbilitySO.DamageType damageType =
            ability != null
                ? ability.GetDamageType()
                : AbilitySO.DamageType.Special;

        AbilitySO.AttackType? attackType =
            ability != null
                ? ability.GetAttackType()
                : (AbilitySO.AttackType?)null;

        // Crit roll per target hit, like the chain lightning (arrows
        // showed a crit chance but never rolled it).
        int finalDamage = ability != null
            ? ability.CalculateDamage(owner, damage, out _)
            : damage;

        // Pass this arrow's unique attack ID.
        health.TakeDamage(
            finalDamage,
            damageType,
            attackType,
            owner,
            attackId
        );
    }
}
