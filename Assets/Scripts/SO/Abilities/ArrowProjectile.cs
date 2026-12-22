using System.Collections.Generic;
using UnityEngine;

public class ArrowProjectile : MonoBehaviour
{
    // Co-op: the other player can't attack while this is in flight.
    private void OnEnable() => AttackWindow.Hold(this);
    private void OnDisable() => AttackWindow.Release(this);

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

    // The shooter's upgrades (Pierce Momentum), found once per arrow.
    private UnitData ownerData;
    private AbilitySO ability;

    private Vector2 direction;

    private float speed;
    private int damage;
    private int maxTargets;

    private int targetsHit;

    private bool initialized;

    // Unique ID belonging to this specific arrow.
    private long attackId;

    private readonly HashSet<GameObject> hitTargets =
        new HashSet<GameObject>();

    private void Update()
    {
        if (!initialized)
            return;

        float step = speed * Time.deltaTime;

        Move();
        travelled += step;

        // The hits were decided when the arrow was fired; it lands them
        // as it reaches each one.
        if (ApplyReachedHits())
            return;

        if (travelled >= range)
        {
            Destroy(gameObject);
            return;
        }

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

        ownerData = owner != null
            ? owner.GetComponent<UnitData>() ?? owner.GetComponentInParent<UnitData>()
            : null;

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

        // Register this arrow's attack.
        CombatAttackId.Register(attackId);

        initialized = true;

        PlanHits();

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

    // ------------------------------------------------------------
    // Hits are planned at fire time: the same on both co-op PCs, and
    // independent of the frame rate. The flying arrow only shows them.

    private readonly List<GameObject> plannedTargets = new List<GameObject>();
    private readonly List<float> plannedDistances = new List<float>();
    private int nextPlanned;

    // The planned list ends because the arrow ran out of pierce (it then
    // stops at the last target) rather than out of range.
    private bool stopsAtLastTarget;

    private float travelled;
    private float range;

    // This arrow's own dice for crits and on-hit effects, drawn once
    // when it is fired. Other attacks rolling while it flies can't
    // change its results.
    private uint diceState;

    private readonly Dictionary<GameObject, float> nearestHit = new Dictionary<GameObject, float>();
    private readonly List<GameObject> candidates = new List<GameObject>();

    private void PlanHits()
    {
        plannedTargets.Clear();
        plannedDistances.Clear();
        nearestHit.Clear();
        candidates.Clear();

        nextPlanned = 0;
        travelled = 0f;
        stopsAtLastTarget = false;
        range = speed * lifetime;

        diceState = (uint)GameRandom.Range(1, int.MaxValue);

        // Units moved by script this frame: the cast sees where they are now.
        Physics2D.SyncTransforms();

        foreach (RaycastHit2D sweep in Physics2D.CircleCastAll(
                     transform.position,
                     collisionRadius,
                     direction,
                     range))
        {
            Collider2D hit = sweep.collider;

            if (hit == null || !hit.gameObject.activeInHierarchy)
                continue;

            AttackUnit targetUnit = hit.GetComponentInParent<AttackUnit>();

            if (targetUnit == null)
                continue;

            GameObject targetObject = targetUnit.gameObject;

            // Ignore the owner.
            if (targetObject == owner)
                continue;

            // Units with a dedicated AttackHitbox are only hit there.
            // Units without one (the heroes, turrets, pets) are hit on
            // any of their own colliders.
            Collider2D attackHitbox = GetAttackHitbox(targetObject);

            if (attackHitbox != null && hit != attackHitbox)
                continue;

            HealthManager health = targetObject.GetComponent<HealthManager>();

            if (health == null || health.IsDead())
                continue;

            // Check team and ability targeting restrictions.
            if (!CanDamage(targetObject))
                continue;

            if (nearestHit.TryGetValue(targetObject, out float known))
            {
                if (sweep.distance < known)
                    nearestHit[targetObject] = sweep.distance;

                continue;
            }

            nearestHit.Add(targetObject, sweep.distance);
            candidates.Add(targetObject);
        }

        // Nearest first; ties by position so both PCs agree.
        candidates.Sort((a, b) =>
        {
            int byDistance = nearestHit[a].CompareTo(nearestHit[b]);

            if (byDistance != 0)
                return byDistance;

            Vector3 pa = a.transform.position;
            Vector3 pb = b.transform.position;

            int byX = pa.x.CompareTo(pb.x);
            return byX != 0 ? byX : pa.y.CompareTo(pb.y);
        });

        int limit = maxTargets;

        foreach (GameObject target in candidates)
        {
            plannedTargets.Add(target);
            plannedDistances.Add(nearestHit[target]);

            // Hit as many as it normally can: Pierce Momentum may carry it
            // through one more. The chance grows with every enemy this
            // arrow has hit, and is rolled again for each extra one.
            if (plannedTargets.Count >= limit && RollPierceMomentum(plannedTargets.Count))
            {
                limit++;
                PierceMomentumArtifact.RecordExtraPierce(ownerData);
            }

            if (plannedTargets.Count >= limit)
            {
                stopsAtLastTarget = true;
                break;
            }
        }

        maxTargets = limit;
    }

    // Lands every planned hit the arrow has reached. True when the arrow
    // is used up.
    private bool ApplyReachedHits()
    {
        while (nextPlanned < plannedTargets.Count &&
               travelled >= plannedDistances[nextPlanned])
        {
            GameObject target = plannedTargets[nextPlanned];
            nextPlanned++;

            if (target == null)
                continue;

            // Killed by something else on the way: the arrow passes.
            HealthManager health = target.GetComponent<HealthManager>();

            if (health == null || health.IsDead())
                continue;

            hitTargets.Add(target);
            targetsHit++;

            uint shared = GameRandom.State;
            GameRandom.State = diceState;

            DealDamage(target);

            diceState = GameRandom.State;
            GameRandom.State = shared;
        }

        if (stopsAtLastTarget && nextPlanned >= plannedTargets.Count)
        {
            Destroy(gameObject);
            return true;
        }

        return false;
    }

    private bool RollPierceMomentum(int enemiesHit)
    {
        float chance = PierceMomentumArtifact.GetChance(ownerData, enemiesHit);

        return chance > 0f && GameRandom.Range(0f, 100f) < chance;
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

        // On-hit status (the huntress's cripple), only on a unit that
        // survived the hit.
        if (ability is ArrowAttack arrowAttack && !health.IsDead())
            arrowAttack.TryApplyOnHitEffect(owner, target);
    }
}
