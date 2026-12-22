using System.Collections.Generic;
using UnityEngine;

public class ChainLightningProjectile : MonoBehaviour
{
    // Co-op: the other player can't attack while this is in flight.
    private void OnEnable() => AttackWindow.Hold(this);
    private void OnDisable() => AttackWindow.Release(this);

    [Header("Visual")]
    [SerializeField]
    private Transform spriteTransform;

    [Header("Target Point")]
    [Tooltip(
        "Name of the child transform used as the visual point " +
        "for the lightning projectile to travel toward."
    )]
    [SerializeField]
    private string targetPointName = "VisualTargetPoint";

    private GameObject user;
    private AbilitySO ability;

    private List<GameObject> chainTargets = new List<GameObject>();

    private float speed;
    private int damage;

    private float stunPercentage;
    private int stunDuration;

    private int turretCharges;

    private int currentTargetIndex;
    private GameObject currentTarget;

    private Vector3 startPosition;
    private Vector3 targetPosition;

    private float travelTime;
    private float elapsedTime;

    // Backwards-compatible overload.
    public void Initialize(
        GameObject user,
        List<GameObject> chainTargets,
        float speed,
        int damage,
        float stunPercentage,
        int stunDuration,
        int turretCharges)
    {
        Initialize(
            user,
            chainTargets,
            speed,
            damage,
            stunPercentage,
            stunDuration,
            turretCharges,
            null
        );
    }

    public void Initialize(
        GameObject user,
        List<GameObject> chainTargets,
        float speed,
        int damage,
        float stunPercentage,
        int stunDuration,
        int turretCharges,
        AbilitySO ability)
    {
        this.user = user;
        this.ability = ability;

        this.chainTargets = chainTargets != null
            ? new List<GameObject>(chainTargets)
            : new List<GameObject>();

        this.speed = speed;
        this.damage = damage;

        this.stunPercentage = stunPercentage;
        this.stunDuration = stunDuration;

        this.turretCharges = Mathf.Max(1, turretCharges);

        currentTargetIndex = 0;

        // Its own dice for crits and stuns, drawn now (see ArrowProjectile).
        diceState = (uint)GameRandom.Range(1, int.MaxValue);

        StartNextTarget();
    }

    private uint diceState;

    private void Update()
    {
        // A dead unit is only switched off, not destroyed: skip it
        // instead of flying on and "hitting" (and stunning) the corpse.
        if (currentTarget == null || !currentTarget.activeInHierarchy)
        {
            StartNextTarget();
            return;
        }

        elapsedTime += Time.deltaTime;

        float t = travelTime > 0f
            ? elapsedTime / travelTime
            : 1f;

        t = Mathf.Clamp01(t);

        transform.position = Vector3.Lerp(
            startPosition,
            targetPosition,
            t
        );

        if (t >= 1f)
        {
            HitTarget();
        }
    }

    private void StartNextTarget()
    {
        currentTarget = null;

        while (currentTargetIndex < chainTargets.Count)
        {
            GameObject candidate = chainTargets[currentTargetIndex];

            currentTargetIndex++;

            if (candidate == null)
                continue;

            if (!candidate.activeInHierarchy)
                continue;

            AttackUnit attackUnit =
                candidate.GetComponent<AttackUnit>();

            if (attackUnit != null && attackUnit.IsDead())
                continue;

            currentTarget = candidate;
            break;
        }

        if (currentTarget == null)
        {
            Destroy(gameObject);
            return;
        }

        startPosition = transform.position;

        Transform visualTarget = FindTargetPoint(currentTarget);

        targetPosition = visualTarget != null
            ? visualTarget.position
            : currentTarget.transform.position;

        float distance = Vector3.Distance(
            startPosition,
            targetPosition
        );

        travelTime = speed > 0f
            ? distance / speed
            : 0f;

        elapsedTime = 0f;
    }

    private Transform FindTargetPoint(GameObject target)
    {
        if (target == null)
            return null;

        Transform[] children =
            target.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];

            if (child == null)
                continue;

            if (child.name == targetPointName)
                return child;
        }

        return null;
    }

    private void HitTarget()
    {
        if (currentTarget == null)
        {
            StartNextTarget();
            return;
        }

        turretbehav turret =
            currentTarget.GetComponent<turretbehav>();

        if (turret != null)
        {
            turret.AddChainLightningCharges(turretCharges);

            Destroy(gameObject);
            return;
        }

        // Play launch SFX assigned to the ability.
        if (ability != null)
        {
            AudioClip launchClip = ability.GetLaunchSFX();

            if (launchClip != null &&
                AudioFXManager.Instance != null)
            {
                AudioFXManager.Instance.Play(launchClip);
            }
        }

        uint shared = GameRandom.State;
        GameRandom.State = diceState;

        DealDamage(currentTarget);

        TryApplyStun(currentTarget);

        diceState = GameRandom.State;
        GameRandom.State = shared;

        currentTarget = null;

        StartNextTarget();
    }

    private void DealDamage(GameObject target)
    {
        if (target == null)
            return;

        AttackUnit targetUnit =
            target.GetComponent<AttackUnit>();

        // Player targets cannot take Chain Lightning damage.
        if (targetUnit != null &&
            targetUnit.GetTeam() == Team.Player)
        {
            return;
        }

        HealthManager health =
            target.GetComponent<HealthManager>();

        if (health == null)
            return;

        bool isCritical = false;
        int finalDamage = damage;

        if (ability != null)
        {
            finalDamage = ability.CalculateDamage(
                user,
                damage,
                out isCritical
            );
        }

        AbilitySO.DamageType damageType =
            ability != null
                ? ability.GetDamageType()
                : AbilitySO.DamageType.Special;

        // NEW: Preserve the attack category for resistance passives.
        AbilitySO.AttackType? attackType =
            ability != null
                ? ability.GetAttackType()
                : (AbilitySO.AttackType?)null;

        // Pass damage type, attack type, and source.
        health.TakeDamage(
            finalDamage,
            damageType,
            attackType,
            user
        );
    }

    private void TryApplyStun(GameObject target)
    {
        if (target == null)
            return;

        if (stunPercentage <= 0f)
            return;

        if (stunDuration <= 0)
            return;

        AttackUnit targetUnit =
            target.GetComponent<AttackUnit>();

        if (targetUnit == null)
            return;

        // Player targets cannot be stunned.
        if (targetUnit.GetTeam() == Team.Player)
            return;

        if (targetUnit.IsDead())
            return;

        float roll = GameRandom.Range(0f, 100f);

        if (roll >= stunPercentage)
            return;

        bool applied = StatusEffectManager.ApplyStun(
            target,
            stunDuration
        );
    }
}
