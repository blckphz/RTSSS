using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "ArrowAttack",
    menuName = "Combat/Abilities/Arrow Attack"
)]
public class ArrowAttack : AbilitySO
{
    [Header("Projectile")]
    [SerializeField] private GameObject arrowPrefab;
    [SerializeField] private float arrowSpeed = 12f;
    [SerializeField] private int maxTargets = 99;

    [Header("On Hit Status")]
    [Tooltip("Optional. Put on each target hit, by chance (Crippled).")]
    [SerializeField] private StatusEffectSO onHitEffect;

    [SerializeField, Range(0f, 100f)] private float onHitChance = 0f;

    [SerializeField, Min(1)] private int onHitDuration = 1;

    [Header("Spawn Point")]
    [SerializeField]
    private string abilitySpawnPointName = "AbilitySpawnPoint";

    [Header("Target Point")]
    [SerializeField]
    private string targetPointName = "VisualTargetPoint";

    // Barrel targeting
    public override bool CanTargetObject(
        GameObject user,
        GameObject target)
    {
        if (user == null || target == null)
            return false;

        ExplosiveBarrel barrel =
            target.GetComponent<ExplosiveBarrel>();

        if (barrel == null)
            barrel = target.GetComponentInParent<ExplosiveBarrel>();

        if (barrel != null)
        {
            if (GetTargetType() != TargetType.Neutral &&
                GetTargetType() != TargetType.Any)
            {
                return false;
            }

            return FindComponent<AttackUnit>(user) != null;
        }

        return base.CanTargetObject(user, target);
    }

    // Barrels follow this ability's barrel rule (Target Type Neutral or
    // Any), whatever team they are on. Lets an enemy shoot a barrel,
    // which is on the enemy team too.
    public override bool TryOverrideTargetValidity(
        AttackUnit user,
        GameObject target,
        Team userTeam,
        Team targetTeam,
        out bool isValid)
    {
        isValid = false;

        if (target == null ||
            target.GetComponentInParent<ExplosiveBarrel>() == null)
        {
            return false;
        }

        isValid = user != null && CanTargetObject(user.gameObject, target);
        return true;
    }

    // Use
    public override bool Use(GameObject user, GameObject target)
    {
        if (user == null || target == null)
            return false;

        if (arrowPrefab == null)
        {
            return false;
        }

        if (!CanUseAfterMovement(user))
            return false;

        if (!CanTargetObject(user, target))
            return false;

        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        ExplosiveBarrel barrel =
            target.GetComponent<ExplosiveBarrel>();

        if (barrel == null)
            barrel = target.GetComponentInParent<ExplosiveBarrel>();

        if (targetUnit == null && barrel == null)
        {
            return false;
        }

        if (targetUnit != null && targetUnit.IsDead())
            return false;

        GameObject targetObject = targetUnit != null
            ? targetUnit.gameObject
            : barrel.gameObject;

        Transform spawnPoint = FindAbilitySpawnPoint(user);

        Vector3 spawnPosition = spawnPoint != null
            ? spawnPoint.position
            : user.transform.position;

        Vector2 direction;

        if (targetUnit != null)
        {
            direction = GetFootprintAttackDirection(
                user,
                targetUnit,
                spawnPosition
            );
        }
        else
        {
            direction = GetFallbackDirection(
                user,
                targetObject,
                spawnPosition
            );
        }

        if (direction.sqrMagnitude <= 0.0001f)
        {
            return false;
        }

        direction.Normalize();

        int effectiveDamage = GetEffectiveDamage(user);
        int effectiveMaxTargets = GetEffectiveMaxTargets(user);

        GameObject projectile = Instantiate(
            arrowPrefab,
            spawnPosition,
            Quaternion.identity
        );

        if (projectile == null)
            return false;

        ArrowProjectile arrow =
            projectile.GetComponent<ArrowProjectile>();

        if (arrow == null)
        {
            Destroy(projectile);
            return false;
        }

        // Create a unique ID for this particular arrow attack.
        long attackId = CombatAttackId.Create();

        arrow.Initialize(
            user,
            direction,
            arrowSpeed,
            effectiveDamage,
            effectiveMaxTargets,
            this,
            attackId
        );

        return true;
    }

    // Calculate direction using target footprint
    private Vector2 GetFootprintAttackDirection(
        GameObject user,
        AttackUnit targetUnit,
        Vector3 spawnPosition)
    {
        if (user == null || targetUnit == null)
            return Vector2.zero;

        GridManager gridManager = FindGrid();

        AttackUnit userUnit = FindComponent<AttackUnit>(user);

        if (gridManager == null || userUnit == null)
        {
            return GetFallbackDirection(
                user,
                targetUnit.gameObject,
                spawnPosition
            );
        }

        Vector2Int userGrid =
            userUnit.GetLogicalGridPosition();

        Vector2Int targetGrid =
            targetUnit.GetLogicalGridPosition();

        CharacterSO character =
            targetUnit.GetCharacterData();

        int footprintSize = character != null
            ? Mathf.Max(1, character.GetFootprintSize())
            : Mathf.Max(
                1,
                gridManager.GetUnitFootprintSize(targetUnit.gameObject)
            );

        int minOffset = -(footprintSize / 2);

        int minX = targetGrid.x + minOffset;
        int minY = targetGrid.y + minOffset;

        int maxX = minX + footprintSize - 1;
        int maxY = minY + footprintSize - 1;

        int closestX = Mathf.Clamp(
            userGrid.x,
            minX,
            maxX
        );

        int closestY = Mathf.Clamp(
            userGrid.y,
            minY,
            maxY
        );

        Vector2Int closestTargetTile =
            new Vector2Int(closestX, closestY);

        Vector2Int gridDifference =
            closestTargetTile - userGrid;

        if (gridDifference == Vector2Int.zero)
        {
            gridDifference = targetGrid - userGrid;
        }

        if (gridDifference == Vector2Int.zero)
        {
            return GetFallbackDirection(
                user,
                targetUnit.gameObject,
                spawnPosition
            );
        }

        Vector3 worldStart =
            gridManager.GridToWorldPosition(userGrid);

        Vector3 worldTarget =
            gridManager.GridToWorldPosition(
                userGrid + gridDifference
            );

        Vector3 worldDirection =
            worldTarget - worldStart;

        worldDirection.z = 0f;

        if (worldDirection.sqrMagnitude <= 0.0001f)
        {
            return GetFallbackDirection(
                user,
                targetUnit.gameObject,
                spawnPosition
            );
        }

        return ((Vector2)worldDirection).normalized;
    }

    // Fallback direction
    private Vector2 GetFallbackDirection(
        GameObject user,
        GameObject target,
        Vector3 spawnPosition)
    {
        if (user == null || target == null)
            return Vector2.zero;

        Transform targetPoint = FindTargetPoint(target);

        Vector3 targetPosition = targetPoint != null
            ? targetPoint.position
            : target.transform.position;

        Vector3 direction =
            targetPosition - spawnPosition;

        direction.z = 0f;

        if (direction.sqrMagnitude <= 0.0001f)
            return Vector2.zero;

        return ((Vector2)direction).normalized;
    }

    // Find spawn point
    private Transform FindAbilitySpawnPoint(GameObject user)
    {
        if (user == null)
            return null;

        Transform[] children =
            user.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child != null &&
                child.name == abilitySpawnPointName)
            {
                return child;
            }
        }

        return null;
    }

    // Find target point
    private Transform FindTargetPoint(GameObject target)
    {
        if (target == null)
            return null;

        Transform[] children =
            target.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child != null &&
                child.name == targetPointName)
            {
                return child;
            }
        }

        return null;
    }

    // Rolls the on-hit status for one target the arrow hit.
    public void TryApplyOnHitEffect(GameObject user, GameObject target)
    {
        if (onHitEffect == null || onHitChance <= 0f || target == null)
            return;

        if (GameRandom.Range(0f, 100f) >= onHitChance)
            return;

        StatusEffectManager.Apply(target, onHitEffect, onHitDuration, user);
    }

    // Get max targets
    public int GetMaxTargets()
    {
        return maxTargets;
    }

    public int GetEffectiveMaxTargets(GameObject user)
    {
        int pierce = Mathf.RoundToInt(
            GetUserStat(user, StatKeys.Pierce));

        return Mathf.Max(1, maxTargets + pierce);
    }

    // Ability hooks
    public override void AddBehaviours(
        List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        int effectiveMaxTargets = GetEffectiveMaxTargets(
            user != null ? user.gameObject : null);

        int pierces = effectiveMaxTargets - 1;

        string pierceText = effectiveMaxTargets >= 99
            ? "All targets"
            : pierces == 1 ? "1 target" : $"{pierces} targets";

        AbilityBehaviour pierce = AbilityBehaviour.Pierce()
            .AddStat("Pierces", pierceText);

        UnitData userData = user != null ? user.GetComponent<UnitData>() : null;

        if (PierceMomentumArtifact.IsUnlocked(userData))
        {
            pierce.AddStat("Momentum",
                $"+{PierceMomentumArtifact.GetChancePerHit(userData):0.#}% per enemy hit (max {PierceMomentumArtifact.GetMaxChance(userData):0.#}%)");
        }

        behaviours.Add(pierce);

        if (onHitEffect != null && onHitChance > 0f)
        {
            behaviours.Add(new AbilityBehaviour(
                    onHitEffect.GetEffectName(),
                    string.IsNullOrEmpty(onHitEffect.GetDescription())
                        ? AbilityBehaviour.Cripple().description
                        : onHitEffect.GetDescription())
                .AddStat("Chance", $"{onHitChance:0.#}%")
                .AddStat("Turns", onHitDuration));
        }
    }
}
