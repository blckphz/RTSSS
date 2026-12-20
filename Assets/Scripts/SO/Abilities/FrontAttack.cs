
using System.Collections.Generic;
using UnityEngine;

// A melee swing: hits a 3-wide strip in front of the user.
//
// The file is in four parts:
//   1. Unit helpers      - positions, footprints, range and damage
//   2. Aiming and range  - direction, range tiles, hitbox, CanHit
//   3. The hit           - Use, damage, friendly turret heal
//   4. Visuals           - wind-up effect, sprite rotation, hit effect
[CreateAssetMenu(fileName = "FrontAttack", menuName = "Combat/Abilities/FrontAttack")]
public class FrontAttack : AbilitySO
{


    [Header("Attack Start Effect")]
    [SerializeField] private GameObject attackStartPrefab;
    [SerializeField] private Vector3 attackStartOffset;
    [SerializeField] private float attackStartDuration = 2f;

    [Header("Melee Position")]
    [SerializeField] private int meleeForwardOffset = 0;

    [Header("Sprite Direction")]
    [SerializeField] private float rotationOffset = 90f;

    [Header("Melee Effect Rotation")]
    [SerializeField] private float upRotation = 0f;
    [SerializeField] private float rightRotation = -90f;
    [SerializeField] private float downRotation = 180f;
    [SerializeField] private float leftRotation = 90f;

    [Header("Debug")]
    [Tooltip("Writes hitbox, target checks and damage to the Console.")]
    [SerializeField] private bool enableAttackDebug = false;

    private const string AbilitySpawnPointName = "AbilitySpawnPoint";

    private void DebugLog(string message)
    {
        if (enableAttackDebug)
            Debug.Log($"[FrontAttack] {message}");
    }

    // ==================================================
    // 1. UNIT HELPERS
    // ==================================================

    private GameObject GetUnitRoot(GameObject obj)
    {
        AttackUnit unit = FindComponent<AttackUnit>(obj);

        return unit != null ? unit.gameObject : obj;
    }

    private Vector2Int GetLogicalPosition(GridManager grid, GameObject obj)
    {
        if (grid == null || obj == null)
            return Vector2Int.zero;

        return grid.GetUnitGridPosition(GetUnitRoot(obj));
    }

    private int GetFootprintSize(GameObject obj)
    {
        AttackUnit unit = FindComponent<AttackUnit>(obj);

        if (unit == null)
            return 1;

        CharacterSO character = unit.GetCharacterData();

        return character != null
            ? Mathf.Max(1, character.GetFootprintSize())
            : 1;
    }

    private int GetRuntimeRange(GameObject user)
    {
        AttackUnit unit = FindComponent<AttackUnit>(user);

        return unit != null
            ? Mathf.Max(1, unit.GetEffectiveRange(this))
            : Mathf.Max(1, GetEffectiveRange(user));
    }

    private int GetRuntimeDamage(GameObject user)
    {
        AttackUnit unit = FindComponent<AttackUnit>(user);

        int damage = unit != null
            ? unit.GetEffectiveDamage(this)
            : GetEffectiveDamage(user);

        return Mathf.Max(0, damage);
    }

    private List<Vector2Int> GetOccupiedTiles(
        GridManager grid,
        GameObject obj)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (grid == null || obj == null)
            return tiles;

        GameObject root = GetUnitRoot(obj);

        Vector2Int anchor = GetLogicalPosition(grid, root);
        int size = GetFootprintSize(root);

        Vector2Int minOffset = new Vector2Int(
            -(size / 2),
            -(size / 2)
        );

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                Vector2Int cell =
                    anchor + minOffset + new Vector2Int(x, y);

                if (!grid.IsInsideGrid(cell))
                    continue;

                if (grid.IsCellInUnitFootprint(root, anchor, cell))
                    tiles.Add(cell);
            }
        }

        return tiles;
    }

    private int GetClosestDistance(
        Vector2Int origin,
        List<Vector2Int> targetTiles)
    {
        int closest = int.MaxValue;

        foreach (Vector2Int tile in targetTiles)
        {
            int distance = Mathf.Max(
                Mathf.Abs(tile.x - origin.x),
                Mathf.Abs(tile.y - origin.y)
            );

            if (distance < closest)
                closest = distance;
        }

        return closest;
    }

    private bool TilesIntersect(
        List<Vector2Int> first,
        List<Vector2Int> second)
    {
        if (first == null || second == null)
            return false;

        foreach (Vector2Int tile in first)
        {
            if (second.Contains(tile))
                return true;
        }

        return false;
    }

    // ==================================================
    // 2. AIMING AND RANGE
    // ==================================================

    private Vector2Int GetAttackDirection(
        Vector2Int origin,
        Vector2Int target)
    {
        Vector2Int delta = target - origin;

        if (delta == Vector2Int.zero)
            return Vector2Int.zero;

        if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
        {
            return delta.x > 0
                ? Vector2Int.right
                : Vector2Int.left;
        }

        return delta.y > 0
            ? Vector2Int.up
            : Vector2Int.down;
    }

    // Towards the closest tile of the target. Without a target the
    // player aims with the mouse and every other unit swings the way
    // it is facing.
    private Vector2Int GetDirectionToTarget(
        GridManager grid,
        GameObject user,
        GameObject target)
    {
        if (grid == null || user == null)
            return Vector2Int.up;

        if (target != null)
        {
            List<Vector2Int> targetTiles =
                GetOccupiedTiles(grid, target);

            Vector2Int origin =
                GetLogicalPosition(grid, user);

            Vector2Int closestTile = Vector2Int.zero;
            int closestDistance = int.MaxValue;

            foreach (Vector2Int tile in targetTiles)
            {
                int distance =
                    Mathf.Abs(tile.x - origin.x) +
                    Mathf.Abs(tile.y - origin.y);

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestTile = tile;
                }
            }

            if (targetTiles.Count > 0)
                return GetAttackDirection(origin, closestTile);
        }

        return AimsWithMouse(user)
            ? GetMouseDirection(grid, user)
            : GetFacingDirection(user);
    }

    // Everything the swing could reach: a square around the user.
    public override List<Vector2Int> GetRangeTiles(
        GridManager gridManager,
        GameObject user)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (gridManager == null || user == null)
            return tiles;

        Vector2Int origin =
            GetLogicalPosition(gridManager, user);

        int range = GetRuntimeRange(user);

        int minDistance =
            Mathf.Clamp(GetMinDistance(), 0, range);

        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                if (x == 0 && y == 0)
                    continue;

                int distance = Mathf.Max(
                    Mathf.Abs(x),
                    Mathf.Abs(y)
                );

                if (distance < minDistance || distance > range)
                    continue;

                AddValidTile(
                    gridManager,
                    tiles,
                    origin + new Vector2Int(x, y)
                );
            }
        }

        return tiles;
    }

    // What one swing actually hits: a 3-wide strip in the aim direction.
    public override List<Vector2Int> GetHitboxTiles(
        GridManager gridManager,
        GameObject user,
        GameObject target = null)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (gridManager == null || user == null)
            return tiles;

        Vector2Int origin =
            GetLogicalPosition(gridManager, user);

        int range = GetRuntimeRange(user);

        Vector2Int direction =
            GetDirectionToTarget(gridManager, user, target);

        if (direction == Vector2Int.zero)
            direction = GetFacingDirection(user);

        if (direction == Vector2Int.zero)
            direction = Vector2Int.up;

        Vector2Int sideDirection =
            direction.x != 0
                ? Vector2Int.up
                : Vector2Int.right;

        Vector2Int hitboxOrigin =
            origin + direction * Mathf.Max(0, meleeForwardOffset);

        for (int distance = 1; distance <= range; distance++)
        {
            Vector2Int center =
                hitboxOrigin + direction * distance;

            AddValidTile(gridManager, tiles, center - sideDirection);
            AddValidTile(gridManager, tiles, center);
            AddValidTile(gridManager, tiles, center + sideDirection);
        }

        return tiles;
    }

    public override bool CanHit(
        GridManager gridManager,
        GameObject user,
        GameObject target)
    {
        if (gridManager == null || user == null || target == null)
            return false;

        GameObject userRoot = GetUnitRoot(user);
        GameObject targetRoot = GetUnitRoot(target);

        if (NeedsEnemy() &&
            !IsFriendlyTurretHealTarget(userRoot, targetRoot) &&
            !CanTargetObject(userRoot, targetRoot))
        {
            DebugLog($"Rejected {targetRoot.name}: wrong team.");
            return false;
        }

        HealthManager targetHealth =
            FindComponent<HealthManager>(targetRoot);

        if (targetHealth == null || targetHealth.IsDead())
        {
            DebugLog($"Rejected {targetRoot.name}: no health or dead.");
            return false;
        }

        List<Vector2Int> targetTiles =
            GetOccupiedTiles(gridManager, targetRoot);

        if (targetTiles.Count == 0)
        {
            DebugLog($"Rejected {targetRoot.name}: not on the grid.");
            return false;
        }

        Vector2Int userPosition =
            GetLogicalPosition(gridManager, userRoot);

        int range = GetRuntimeRange(userRoot);

        int minDistance =
            Mathf.Clamp(GetMinDistance(), 0, range);

        int closestDistance =
            GetClosestDistance(userPosition, targetTiles);

        if (closestDistance < minDistance ||
            closestDistance > range)
        {
            DebugLog(
                $"Rejected {targetRoot.name}: distance {closestDistance}, " +
                $"allowed {minDistance}-{range}."
            );

            return false;
        }

        List<Vector2Int> hitbox =
            GetHitboxTiles(gridManager, userRoot, targetRoot);

        if (!TilesIntersect(hitbox, targetTiles))
        {
            DebugLog($"Rejected {targetRoot.name}: outside the hitbox.");
            return false;
        }

        return true;
    }

    // ==================================================
    // 3. THE HIT
    // ==================================================

    // Called at the moment of impact.
    public override bool Use(GameObject user, GameObject target)
    {
        GameObject userRoot = GetUnitRoot(user);
        GameObject targetRoot = GetUnitRoot(target);

        if (userRoot == null)
            return false;

        GridManager gridManager =
            FindGrid();

        if (gridManager == null)
            return false;

        Vector2Int attackDirection =
            GetDirectionToTarget(gridManager, userRoot, targetRoot);

        if (attackDirection == Vector2Int.zero)
            attackDirection = GetFacingDirection(userRoot);

        List<Vector2Int> hitbox =
            GetHitboxTiles(gridManager, userRoot, targetRoot);

        if (hitbox.Count == 0)
            return false;

        // Damage and the critical roll happen once per swing, so every
        // unit that is hit takes the same damage.
        int baseDamage = GetRuntimeDamage(userRoot);

        int finalDamage = CalculateDamage(
            userRoot,
            baseDamage,
            out bool isCritical
        );

        HashSet<GameObject> candidates =
            CollectUnitsInHitbox(gridManager, hitbox, userRoot, targetRoot);

        bool hitSomething = false;

        foreach (GameObject candidate in candidates)
        {
            // A unit only counts when one of its own tiles is in the
            // hitbox (a unit that is mid-move can still be listed on
            // a tile it has already left).
            if (!TilesIntersect(
                    hitbox,
                    GetOccupiedTiles(gridManager, candidate)))
            {
                continue;
            }

            if (HitUnit(userRoot, candidate, finalDamage))
                hitSomething = true;
        }

        if (hitSomething && targetRoot != null)
        {
            PlayHitEffect(
                targetRoot,
                ConvertDirectionToWorldDirection(attackDirection)
            );
        }

        DebugLog(
            $"Swing finished. Units in hitbox: {candidates.Count}, " +
            $"hit something: {hitSomething}, damage: {finalDamage}" +
            (isCritical ? " (critical)" : "")
        );

        return hitSomething;
    }

    // Every unit with at least one tile inside the hitbox, each one once.
    private HashSet<GameObject> CollectUnitsInHitbox(
        GridManager gridManager,
        List<Vector2Int> hitbox,
        GameObject userRoot,
        GameObject targetRoot)
    {
        HashSet<GameObject> candidates =
            new HashSet<GameObject>();

        foreach (Vector2Int tile in hitbox)
        {
            GameObject occupant =
                gridManager.GetUnitAt(tile);

            if (occupant != null)
                candidates.Add(GetUnitRoot(occupant));
        }

        // Also catch units the grid lookup can miss (big units whose
        // anchor tile is outside the hitbox, units still moving).
        AttackUnit[] allUnits =
            Object.FindObjectsByType<AttackUnit>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        foreach (AttackUnit unit in allUnits)
        {
            if (unit == null ||
                !unit.gameObject.activeInHierarchy)
                continue;

            if (TilesIntersect(
                    hitbox,
                    GetOccupiedTiles(gridManager, unit.gameObject)))
            {
                candidates.Add(unit.gameObject);
            }
        }

        if (targetRoot != null &&
            TilesIntersect(
                hitbox,
                GetOccupiedTiles(gridManager, targetRoot)))
        {
            candidates.Add(targetRoot);
        }

        candidates.Remove(userRoot);
        candidates.Remove(null);

        return candidates;
    }

    // Returns true when the swing did something to this unit.
    private bool HitUnit(
        GameObject user,
        GameObject target,
        int finalDamage)
    {
        if (user == null || target == null)
            return false;

        HealthManager userHealth =
            FindComponent<HealthManager>(user);

        HealthManager targetHealth =
            FindComponent<HealthManager>(target);

        if (targetHealth == null || targetHealth.IsDead())
            return false;

        if (IsFriendlyTurretHealTarget(user, target))
        {
            HealFriendlyTurret(user, target, targetHealth, finalDamage);
            return true;
        }

        // Never damage a unit of your own team.
        if (userHealth != null &&
            targetHealth.GetTeam() == userHealth.GetTeam())
        {
            return false;
        }

        if (finalDamage <= 0)
            return false;

        targetHealth.TakeDamage(
    finalDamage,
    GetDamageType(),
    GetAttackType(),
    user
);

        // Charged turret melee defense.
        if (GetAttackType() == AttackType.Melee)
        {
            turretbehav turret =
                FindComponent<turretbehav>(target);

            if (turret != null)
                turret.TryStunAttacker(user);
        }

        DebugLog($"Damaged {target.name} for {finalDamage}.");

        return true;
    }

    // --------------------------------------------------
    // Friendly turret heal (engineer artifact)
    //
    // With the melee turret heal upgrade, swinging at your own turret
    // repairs it instead of doing nothing.
    // --------------------------------------------------

    private bool IsFriendlyTurretHealTarget(
        GameObject user,
        GameObject target)
    {
        if (user == null || target == null)
            return false;

        if (FindComponent<turretbehav>(target) == null)
            return false;

        UnitData userData = FindComponent<UnitData>(user);

        if (userData == null ||
            !userData.HasMeleeTurretHealUpgrade())
            return false;

        HealthManager userHealth =
            FindComponent<HealthManager>(user);

        HealthManager targetHealth =
            FindComponent<HealthManager>(target);

        if (userHealth == null ||
            targetHealth == null ||
            targetHealth.IsDead())
            return false;

        return userHealth.GetTeam() == targetHealth.GetTeam();
    }

    private void HealFriendlyTurret(
        GameObject user,
        GameObject target,
        HealthManager targetHealth,
        int meleeDamage)
    {
        UnitData userData = FindComponent<UnitData>(user);

        if (userData == null)
            return;

        // Part of the turret's max health plus part of the melee
        // damage (which already includes a critical hit).
        int healAmount =
            userData.GetMeleeTurretHealAmount(targetHealth.GetMaxHealth()) +
            userData.GetMeleeTurretDamageHealAmount(meleeDamage);

        int healthBefore = targetHealth.GetHealth();

        targetHealth.Heal(healAmount);

        // Only what was really restored, not overheal.
        int restored = targetHealth.GetHealth() - healthBefore;

        if (restored > 0)
        {
            RunStats.Add(RunStats.TurretHealthRestored, restored);
            RunStats.Add(RunStats.TurretHeals);
        }

        DebugLog($"Healed friendly turret {target.name} for {healAmount}.");
    }

    // ==================================================
    // 4. VISUALS
    // ==================================================

    private float GetMeleeRotation(Vector2Int direction)
    {
        if (direction == Vector2Int.right)
            return rightRotation;

        if (direction == Vector2Int.down)
            return downRotation;

        if (direction == Vector2Int.left)
            return leftRotation;

        return upRotation;
    }

    // The board can be rotated, so a direction on the grid is not
    // always the same direction on screen.
    private Vector2Int ConvertDirectionToWorldDirection(
        Vector2Int direction)
    {
        if (direction == Vector2Int.zero)
            return Vector2Int.zero;

        BoardViewController board =
            BoardViewController.Instance;

        if (board == null)
            return direction;

        Vector3 worldDirection =
            Quaternion.AngleAxis(
                board.GetCurrentRotation(),
                Vector3.forward
            ) * new Vector3(direction.x, direction.y, 0f);

        if (Mathf.Abs(worldDirection.y) >=
            Mathf.Abs(worldDirection.x))
        {
            return worldDirection.y >= 0f
                ? Vector2Int.up
                : Vector2Int.down;
        }

        return worldDirection.x >= 0f
            ? Vector2Int.right
            : Vector2Int.left;
    }

    // Turns the user towards the target and plays the wind-up effect.
    public void PlayAttackStart(GameObject user, GameObject target)
    {
        if (user == null)
            return;

        GameObject userRoot = GetUnitRoot(user);
        GameObject targetRoot = GetUnitRoot(target);

        if (userRoot == null)
            return;

        Vector2Int gridDirection =
            GetDirectionToTarget(FindGrid(), userRoot, targetRoot);

        if (gridDirection == Vector2Int.zero)
            gridDirection = GetFacingDirection(userRoot);

        Vector2Int worldDirection =
            ConvertDirectionToWorldDirection(gridDirection);

        if (worldDirection == Vector2Int.zero)
            worldDirection = Vector2Int.up;

        RotateTowardsDirection(userRoot, worldDirection);
        PlayAttackStartEffect(userRoot, worldDirection);
    }

    private void RotateTowardsDirection(
        GameObject user,
        Vector2Int direction)
    {
        if (user == null || direction == Vector2Int.zero)
            return;

        float angle =
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        Transform spriteTransform = user.transform;

        SpriteRenderer sprite =
            user.GetComponentInChildren<SpriteRenderer>();

        if (sprite != null)
            spriteTransform = sprite.transform;

        spriteTransform.rotation =
            Quaternion.Euler(0f, 0f, angle + rotationOffset);
    }

    private Transform FindAbilitySpawnPoint(GameObject user)
    {
        if (user == null)
            return null;

        Transform[] children =
            user.GetComponentsInChildren<Transform>(true);

        foreach (Transform child in children)
        {
            if (child.name == AbilitySpawnPointName)
                return child;
        }

        return null;
    }

    private void PlayAttackStartEffect(
        GameObject user,
        Vector2Int worldDirection)
    {
        if (attackStartPrefab == null || user == null)
            return;

        Vector3 position = user.transform.position;

        // The spawn point only says how far in front of the user the
        // effect sits; the direction comes from the swing.
        Transform spawnPoint = FindAbilitySpawnPoint(user);

        if (spawnPoint != null)
        {
            float forwardDistance =
                Vector3.Distance(
                    user.transform.position,
                    spawnPoint.position
                );

            Vector3 directionVector = new Vector3(
                worldDirection.x,
                worldDirection.y,
                0f
            );

            if (directionVector.sqrMagnitude > 0.001f)
            {
                position =
                    user.transform.position +
                    directionVector.normalized * forwardDistance;
            }
            else
            {
                position = spawnPoint.position;
            }
        }

        position += attackStartOffset;

        GameObject effect = Object.Instantiate(
            attackStartPrefab,
            position,
            Quaternion.Euler(0f, 0f, GetMeleeRotation(worldDirection))
        );

        if (effect != null)
            Object.Destroy(effect, attackStartDuration);
    }

    private void PlayHitEffect(
        GameObject target,
        Vector2Int direction)
    {
        if (hitEffectPrefab == null || target == null)
            return;

        GameObject effect = Object.Instantiate(
            hitEffectPrefab,
            target.transform.position + hitEffectOffset,
            Quaternion.Euler(0f, 0f, GetMeleeRotation(direction))
        );

        if (effect == null)
            return;

        ParticleSystem particles =
            effect.GetComponent<ParticleSystem>();

        if (particles != null)
        {
            particles.Stop(true);
            particles.Play(true);
        }
    }

    // ============================================================
    // ABILITY HOOKS
    // ============================================================

    public override bool IsDirectional => true;

    // Clicking a friendly turret heals it (with the upgrade).
    public override bool HealsFriendlyTurrets => true;

    public override void OnAttackStart(GameObject user, GameObject target)
    {
        PlayAttackStart(user, target);
    }

    // A melee hit on a unit of your own team is only allowed on a
    // turret, and only with the turret healing upgrade.
    public override bool TryOverrideTargetValidity(
        AttackUnit user,
        GameObject target,
        Team userTeam,
        Team targetTeam,
        out bool isValid)
    {
        isValid = false;

        if (targetTeam != userTeam)
            return false;

        if (FindComponent<turretbehav>(target) == null)
            return true;

        UnitData userData = user != null ? user.GetUnitData() : null;

        isValid = userData != null && userData.HasMeleeTurretHealUpgrade();
        return true;
    }

    // ============================================================
    // BEHAVIOURS
    //
    // Repair: with the engineer's turret heal artifact, shows how
    // much one hit heals your turret, normally and on a crit.
    // ============================================================

    public override void AddBehaviours(
        List<AbilityBehaviour> behaviours,
        AttackUnit user)
    {
        base.AddBehaviours(behaviours, user);

        UnitData userData = user != null ? user.GetUnitData() : null;

        if (userData == null || !userData.HasMeleeTurretHealUpgrade())
            return;

        GameObject userObject = user.gameObject;

        int damage = GetRuntimeDamage(userObject);

        int critDamage = Mathf.RoundToInt(
            damage * (1f + GetCriticalDamageBonus(userObject) / 100f));

        int turretMaxHealth = GetFriendlyTurretMaxHealth(user);

        float maxHealthPercent = userData.GetMeleeTurretHealPercentage();
        float damagePercent = userData.GetMeleeTurretDamageHealPercentage();

        // Same two parts as HealFriendlyTurret.
        int damagePart = userData.GetMeleeTurretDamageHealAmount(damage);
        int critDamagePart =
            userData.GetMeleeTurretDamageHealAmount(critDamage);

        AbilityBehaviour repair = AbilityBehaviour.Repair();

        if (turretMaxHealth >= 0)
        {
            int maxHealthPart =
                userData.GetMeleeTurretHealAmount(turretMaxHealth);

            repair.AddStat("Heal per hit", maxHealthPart + damagePart);
            repair.AddStat("Crit heal", maxHealthPart + critDamagePart);

            repair.AddStat("Max HP part",
                $"{maxHealthPart} ({maxHealthPercent:0.#}% of {turretMaxHealth})");
        }
        else
        {
            // No turret on the board yet: the max HP part is unknown.
            string maxHealthText =
                $" + {maxHealthPercent:0.#}% turret HP";

            repair.AddStat("Heal per hit", damagePart + maxHealthText);
            repair.AddStat("Crit heal", critDamagePart + maxHealthText);

            repair.AddStat("Max HP part",
                $"{maxHealthPercent:0.#}% of turret max HP");
        }

        repair.AddStat("Damage part",
            $"{damagePart} ({damagePercent:0.#}% of {damage})");

        repair.AddStat("Damage part on crit",
            $"{critDamagePart} ({damagePercent:0.#}% of {critDamage})");

        behaviours.Add(repair);
    }

    // Max HP of a turret on the user's team, or -1 when there is none.
    private static int GetFriendlyTurretMaxHealth(AttackUnit user)
    {
        List<AttackUnit> units = CombatUtility.GetAllUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null ||
                unit == user ||
                unit.GetTeam() != user.GetTeam() ||
                FindComponent<turretbehav>(unit.gameObject) == null)
            {
                continue;
            }

            HealthManager health = unit.GetHealthManager();

            if (health != null && !health.IsDead())
                return health.GetMaxHealth();
        }

        return -1;
    }
}
