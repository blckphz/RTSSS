
using System.Collections.Generic;
using UnityEngine;

public class ExplosionAttack : MonoBehaviour
{
    [Header("Explosion")]
    [SerializeField, Min(0)] private int radius = 3;
    [SerializeField, Min(0)] private int damage = 10;

    [Header("Explosion Shape")]
    [SerializeField]
    private AbilitySO.RangeShape explosionShape =
        AbilitySO.RangeShape.Diamond;

    [Header("Damage Falloff")]
    [SerializeField, Range(0f, 100f)]
    private float totalDamageFalloff = 80f;

    [Header("Friendly Fire")]
    [SerializeField] private bool allowFriendlyFire = false;

    [Header("Knockback")]
    [SerializeField] private bool applyKnockback = true;

    [SerializeField, Min(0f)]
    private float knockbackStepDuration = 0.08f;

    [Header("Player Knockback")]
    [SerializeField] private bool knockbackPlayerWithoutDamage = true;
    [SerializeField] private string playerTag = "Player";

    [Header("Behaviour")]
    [SerializeField] private bool explodeOnStart = true;
    [SerializeField] private bool destroyAfterExplosion = true;
    [SerializeField, Min(0f)] private float destroyDelay = 0.1f;
    [SerializeField, Min(0f)] private float explosionDelay = 0f;

    [Header("Tile Effects")]
    [SerializeField] private bool animateTiles = true;

    [Header("Flash")]
    [SerializeField] private bool flashExplosion = true;

    // ============================================================
    // EXPLOSION FEEDBACK
    // ============================================================

    [Header("Explosion Feedback")]
    [SerializeField, Min(0f)]
    private float screenShakeIntensity = 0.6f;

    [SerializeField, Min(0.01f)]
    private float screenShakeDuration = 0.2f;

    private GameObject owner;
    private AbilitySO sourceAbility;
    private bool exploded;
    private bool explosionScheduled;

    private GridManager gridManager;
    private GridHighlightManager highlightManager;

    private Animator cachedAnimator;
    private ParticleSystem cachedParticleSystem;

    // ============================================================
    // INITIALIZATION
    // ============================================================

    private void Awake()
    {
        cachedAnimator = GetComponent<Animator>();
        cachedParticleSystem = GetComponent<ParticleSystem>();
    }

    private void Start()
    {
        FindManagers();

        if (explodeOnStart && !exploded && !explosionScheduled)
            ScheduleExplosion();
    }

    public void Initialize(GameObject explosionOwner)
    {
        owner = explosionOwner;

        FindManagers();

        if (explodeOnStart && !exploded && !explosionScheduled)
            ScheduleExplosion();
    }

    public void SetOwner(GameObject explosionOwner)
    {
        owner = explosionOwner;
    }

    public void SetSourceAbility(AbilitySO ability)
    {
        sourceAbility = ability;
    }

    public void SetExplosionDelay(float delay)
    {
        explosionDelay = Mathf.Max(0f, delay);
    }

    public void SetExplosionRadius(int newRadius)
    {
        radius = Mathf.Max(0, newRadius);
    }

    public void SetExplosionDamage(int newDamage)
    {
        damage = Mathf.Max(0, newDamage);
    }

    public void SetExplosionShape(AbilitySO.RangeShape newShape)
    {
        explosionShape = newShape;
    }

    public void SetTotalDamageFalloff(float newFalloff)
    {
        totalDamageFalloff = Mathf.Clamp(newFalloff, 0f, 100f);
    }

    public void SetAllowFriendlyFire(bool enabled)
    {
        allowFriendlyFire = enabled;
    }

    public void SetApplyKnockback(bool enabled)
    {
        applyKnockback = enabled;
    }

    public void SetKnockbackStepDuration(float duration)
    {
        knockbackStepDuration = Mathf.Max(0f, duration);
    }

    public void SetKnockbackPlayerWithoutDamage(bool enabled)
    {
        knockbackPlayerWithoutDamage = enabled;
    }

    // ============================================================
    // SHARED EXPLOSION SHAPE CALCULATIONS
    // ============================================================

    public static int GetExplosionDistance(
        int x,
        int y,
        AbilitySO.RangeShape shape)
    {
        if (shape == AbilitySO.RangeShape.Circle)
        {
            return Mathf.RoundToInt(
                Mathf.Sqrt(x * x + y * y)
            );
        }

        return Mathf.Abs(x) + Mathf.Abs(y);
    }

    public static bool IsInsideExplosionShape(
        int x,
        int y,
        int effectiveRadius,
        AbilitySO.RangeShape shape)
    {
        effectiveRadius = Mathf.Max(0, effectiveRadius);

        int distance = GetExplosionDistance(x, y, shape);

        switch (shape)
        {
            case AbilitySO.RangeShape.Diamond:
                return Mathf.Abs(x) + Mathf.Abs(y) <= effectiveRadius;

            case AbilitySO.RangeShape.Circle:
                return (x * x + y * y) <=
                       effectiveRadius * effectiveRadius;

            case AbilitySO.RangeShape.Box:
                return Mathf.Abs(x) <= effectiveRadius &&
                       Mathf.Abs(y) <= effectiveRadius;

            case AbilitySO.RangeShape.FourDirections:
                return (x == 0 || y == 0) &&
                       distance <= effectiveRadius;

            case AbilitySO.RangeShape.Diagonal:
                return Mathf.Abs(x) == Mathf.Abs(y) &&
                       distance <= effectiveRadius;

            case AbilitySO.RangeShape.FourdirectionsAndDiragonal:
                return (x == 0 || y == 0 ||
                        Mathf.Abs(x) == Mathf.Abs(y)) &&
                       distance <= effectiveRadius;

            case AbilitySO.RangeShape.Shotgun:
                return Mathf.Abs(x) + Mathf.Abs(y) <= effectiveRadius;

            default:
                return distance <= effectiveRadius;
        }
    }

    private int GetExplosionDistance(int x, int y)
    {
        return GetExplosionDistance(x, y, explosionShape);
    }

    private bool IsInsideExplosionShape(int x, int y, int distance)
    {
        return IsInsideExplosionShape(
            x,
            y,
            radius,
            explosionShape
        );
    }

    // ============================================================
    // BOSS CHECK
    // ============================================================

    private bool IsBoss(GameObject target)
    {
        if (target == null)
            return false;

        UnitData unitData = target.GetComponent<UnitData>();

        if (unitData == null)
            unitData = target.GetComponentInParent<UnitData>();

        if (unitData == null)
            unitData = target.GetComponentInChildren<UnitData>();

        return unitData != null && unitData.IsBoss();
    }

    // ============================================================
    // OWNER UNIT DATA
    // ============================================================

    private UnitData GetOwnerUnitData()
    {
        if (owner == null)
            return null;

        UnitData unitData =
            owner.GetComponent<UnitData>();

        if (unitData == null)
            unitData = owner.GetComponentInParent<UnitData>();

        if (unitData == null)
            unitData = owner.GetComponentInChildren<UnitData>();

        return unitData;
    }

    // ============================================================
    // UPGRADE CHECK
    // ============================================================

    private bool IsKnockbackUnlocked()
    {
        if (!applyKnockback || owner == null)
            return false;

        UnitData unitData = GetOwnerUnitData();

        if (unitData == null)
        {
            Debug.LogWarning(
                "[ExplosionAttack] Cannot check knockback upgrade: " +
                "owner has no UnitData component.",
                owner
            );

            return false;
        }

        bool unlocked = unitData.HasExplosionKnockbackUpgrade();

        Debug.Log(
            $"[ExplosionAttack] Knockback upgrade unlocked: {unlocked}",
            owner
        );

        return unlocked;
    }

    // ============================================================
    // SCHEDULE EXPLOSION
    // ============================================================

    private void ScheduleExplosion()
    {
        if (explosionScheduled || exploded)
            return;

        explosionScheduled = true;

        if (explosionDelay > 0f)
            Invoke(nameof(Explode), explosionDelay);
        else
            Explode();
    }

    // ============================================================
    // FIND MANAGERS
    // ============================================================

    private void FindManagers()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (highlightManager == null)
            highlightManager = FindFirstObjectByType<GridHighlightManager>();

        if (gridManager == null)
            Debug.LogError("[ExplosionAttack] No GridManager found.", this);
    }

    // ============================================================
    // EXPLODE
    // ============================================================

    public void Explode()
    {
        if (exploded)
            return;

        exploded = true;
        explosionScheduled = false;

        FindManagers();

        // -------------------------------------------------
        // SCREEN SHAKE
        // -------------------------------------------------

        ScreenShaker.ShakeScreen(
            screenShakeIntensity,
            screenShakeDuration
        );

        // -------------------------------------------------
        // EXPLOSION SOUND
        // -------------------------------------------------

        if (AudioFXManager.Instance != null)
        {
            AudioFXManager.Instance.PlayExplosion();
        }

        if (gridManager == null)
        {
            DestroyExplosion();
            return;
        }

        Vector2Int center =
            gridManager.WorldToGridPosition(transform.position);

        HealthManager ownerHealth = owner != null
            ? owner.GetComponent<HealthManager>()
            : null;

        bool hasOwnerTeam = ownerHealth != null;

        Team ownerTeam = hasOwnerTeam
            ? ownerHealth.GetTeam()
            : (Team)(-1);

        bool knockbackUnlocked = IsKnockbackUnlocked();

        if (flashExplosion)
            PlayExplosionFlash();

        if (knockbackUnlocked)
            KnockbackPlayer(center);

        HashSet<GameObject> damagedEnemies =
            new HashSet<GameObject>();

        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                int distance = GetExplosionDistance(x, y);

                if (!IsInsideExplosionShape(x, y, distance))
                    continue;

                Vector2Int position =
                    center + new Vector2Int(x, y);

                if (!gridManager.IsInsideGrid(position))
                    continue;

                int tileDamage = CalculateDamageAtDistance(distance);

                AttackTile(
                    position,
                    hasOwnerTeam,
                    ownerTeam,
                    tileDamage,
                    center,
                    knockbackUnlocked,
                    damagedEnemies
                );

                if (animateTiles && highlightManager != null)
                    highlightManager.FlashExplosionTile(position);
            }
        }

        if (destroyAfterExplosion)
            Destroy(gameObject, destroyDelay);
    }

    // ============================================================
    // PLAYER KNOCKBACK
    // ============================================================

    private void KnockbackPlayer(Vector2Int explosionCenter)
    {
        HealthManager[] healthManagers =
            FindObjectsByType<HealthManager>(
                FindObjectsSortMode.None
            );

        foreach (HealthManager health in healthManagers)
        {
            if (health == null ||
                !health.gameObject.activeInHierarchy ||
                !health.IsPlayerCharacter() ||
                health.IsDead())
            {
                continue;
            }

            GameObject player = health.gameObject;

            Vector2Int playerTile =
                gridManager.WorldToGridPosition(
                    player.transform.position
                );

            int dx = playerTile.x - explosionCenter.x;
            int dy = playerTile.y - explosionCenter.y;

            int tileDistance = GetExplosionDistance(dx, dy);

            if (!IsInsideExplosionShape(dx, dy, tileDistance))
                continue;

            if (!gridManager.IsInsideGrid(playerTile))
                continue;

            UnitMoveBrain moveBrain =
                player.GetComponent<UnitMoveBrain>();

            if (moveBrain == null)
                moveBrain = player.GetComponentInParent<UnitMoveBrain>();

            if (moveBrain == null)
                moveBrain = player.GetComponentInChildren<UnitMoveBrain>();

            if (moveBrain == null)
                continue;

            int knockbackDistance =
                CalculateKnockbackDistance(tileDistance, player);

            if (knockbackDistance <= 0)
                continue;

            moveBrain.ApplyKnockback(
                explosionCenter,
                knockbackDistance,
                knockbackStepDuration
            );

            int tilesJumped = moveBrain.LastKnockbackTileCount;

            if (tilesJumped > 0)
            {
                RunStats.Add(RunStats.HeroTilesJumped, tilesJumped);
                RunStats.Add(RunStats.HeroJumps);
            }
        }
    }

    // ============================================================
    // DAMAGE FALLOFF
    // ============================================================

    private int CalculateDamageAtDistance(int distance)
    {
        if (radius <= 0)
            return damage;

        float normalizedDistance =
            Mathf.Clamp01((float)distance / radius);

        float multiplier =
            1f - normalizedDistance * (totalDamageFalloff / 100f);

        return Mathf.RoundToInt(
            damage * Mathf.Clamp01(multiplier)
        );
    }

    // ============================================================
    // DYNAMIC KNOCKBACK DISTANCE
    // ============================================================

    private int CalculateKnockbackDistance(
        int distanceFromCenter,
        GameObject target = null)
    {
        if (IsBoss(target))
            return 1;

        if (radius <= 0)
            return 1;

        if (distanceFromCenter > radius)
            return 0;

        float normalizedDistance =
            Mathf.Clamp01((float)distanceFromCenter / radius);

        int knockbackDistance = Mathf.RoundToInt(
            Mathf.Lerp(
                radius,
                1f,
                normalizedDistance
            )
        );

        return Mathf.Max(1, knockbackDistance);
    }

    // ============================================================
    // ATTACK TILE
    // ============================================================

    private void AttackTile(
        Vector2Int position,
        bool hasOwnerTeam,
        Team ownerTeam,
        int tileDamage,
        Vector2Int explosionCenter,
        bool knockbackUnlocked,
        HashSet<GameObject> damagedEnemies)
    {
        GameObject target = gridManager.GetUnitAt(position);

        if (target == null)
            return;

        HealthManager targetHealth =
            target.GetComponent<HealthManager>();

        bool isPlayer =
            target.CompareTag(playerTag) ||
            (targetHealth != null &&
             targetHealth.IsPlayerCharacter());

        if (targetHealth != null && targetHealth.IsDead())
            return;

        if (!isPlayer && targetHealth == null)
            return;

        if (isPlayer && knockbackPlayerWithoutDamage)
            return;

        if (!isPlayer &&
            !allowFriendlyFire &&
            hasOwnerTeam &&
            targetHealth != null &&
            ownerTeam == targetHealth.GetTeam())
        {
            return;
        }

        if (damagedEnemies.Contains(target))
            return;

        damagedEnemies.Add(target);

        int distanceFromCenter =
            GetExplosionDistance(
                position.x - explosionCenter.x,
                position.y - explosionCenter.y
            );

        int knockbackDistance =
            CalculateKnockbackDistance(distanceFromCenter, target);

        if (knockbackUnlocked &&
            !isPlayer &&
            knockbackDistance > 0)
        {
            UnitMoveBrain moveBrain =
                target.GetComponent<UnitMoveBrain>();

            if (moveBrain == null)
                moveBrain = target.GetComponentInParent<UnitMoveBrain>();

            if (moveBrain == null)
                moveBrain = target.GetComponentInChildren<UnitMoveBrain>();

            if (moveBrain != null)
            {
                moveBrain.ApplyKnockback(
                    explosionCenter,
                    knockbackDistance,
                    knockbackStepDuration
                );

                int tilesPushed = moveBrain.LastKnockbackTileCount;

                if (tilesPushed > 0)
                {
                    RunStats.Add(RunStats.EnemiesKnockedBack);
                    RunStats.Add(RunStats.EnemyTilesPushed, tilesPushed);
                }
            }
        }

        // ========================================================
        // DAMAGE AND CRITICAL-HIT CALCULATION
        // ========================================================

        if (targetHealth != null && tileDamage > 0)
        {
            bool isCritical = false;
            int finalDamage = tileDamage;

            if (sourceAbility != null)
            {
                finalDamage = sourceAbility.CalculateDamage(
                    owner,
                    tileDamage,
                    out isCritical
                );
            }

            // Get the damage type from the ability that created
            // this explosion.
            AbilitySO.DamageType damageType = sourceAbility != null
                ? sourceAbility.GetDamageType()
                : AbilitySO.DamageType.Special;

            Debug.Log(
                $"[PASSIVE DEBUG] ExplosionAttack is sending " +
                $"{finalDamage} damage of type {damageType} " +
                $"to {target.name}",
                target
            );

            // IMPORTANT: Use the typed TakeDamage overload so
            // the target's passive resistances can be applied.
            targetHealth.TakeDamage(finalDamage, damageType, owner);

            if (isCritical)
            {
                Debug.Log(
                    $"[ExplosionAttack] CRITICAL HIT on {target.name}! " +
                    $"Damage: {finalDamage}",
                    target
                );
            }

            // Only enemies can be stunned by this artifact.
            if (!isPlayer)
            {
                UnitData ownerData = GetOwnerUnitData();

                if (ownerData != null &&
                    ownerData.HasBombStunUpgrade())
                {
                    float baseStunChance =
                        ownerData.GetBombStunChance();

                    float ringStunBonus =
                        ownerData.GetBonusBombStunChance();

                    // Both values use the 0-1 range.
                    float stunChance = Mathf.Clamp01(
                        baseStunChance + ringStunBonus
                    );

                    int stunDuration =
                        ownerData.GetBombStunDuration();

                    Debug.Log(
                        $"[ExplosionAttack] Bomb stun chance: " +
                        $"{stunChance * 100f}% " +
                        $"(Base: {baseStunChance * 100f}% + " +
                        $"Ring: {ringStunBonus * 100f}%)"
                    );

                    if (Random.value < stunChance)
                    {
                        ConditionManager.ApplyStun(
                            target,
                            stunDuration
                        );

                        RunStats.Add(RunStats.BombStuns);

                        Debug.Log(
                            $"[ExplosionAttack] {target.name} " +
                            $"was stunned by the bomb!"
                        );
                    }
                }
            }
        }
    }

    // ============================================================
    // VISUALS
    // ============================================================

    private void PlayExplosionFlash()
    {
        if (cachedAnimator != null)
            cachedAnimator.Play(0, 0, 0f);

        if (cachedParticleSystem != null)
        {
            cachedParticleSystem.Stop(true);
            cachedParticleSystem.Play(true);
        }
    }

    // ============================================================
    // ANIMATION EVENT
    // ============================================================

    public void AnimationEvent_DisableExplosion()
    {
        if (destroyAfterExplosion)
            Destroy(gameObject, destroyDelay);
    }

    // ============================================================
    // DESTROY
    // ============================================================

    private void DestroyExplosion()
    {
        if (destroyAfterExplosion)
            Destroy(gameObject, destroyDelay);
    }

    // ============================================================
    // PLAYER KNOCKBACK PREVIEW
    // ============================================================

    public bool TryGetPlayerKnockbackLandingTile(
        GameObject explosionOwner,
        GameObject player,
        Vector2Int explosionCenter,
        int effectiveRadius,
        out Vector2Int landingTile)
    {
        landingTile = Vector2Int.zero;

        if (!applyKnockback ||
            explosionOwner == null ||
            player == null)
        {
            return false;
        }

        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager == null)
            return false;

        UnitData ownerData =
            explosionOwner.GetComponent<UnitData>();

        if (ownerData == null)
            ownerData = explosionOwner.GetComponentInParent<UnitData>();

        if (ownerData == null)
            ownerData = explosionOwner.GetComponentInChildren<UnitData>();

        if (ownerData == null ||
            !ownerData.HasExplosionKnockbackUpgrade())
        {
            return false;
        }

        HealthManager health =
            player.GetComponent<HealthManager>();

        if (health == null ||
            !health.IsPlayerCharacter() ||
            health.IsDead())
        {
            return false;
        }

        Vector2Int playerTile =
            gridManager.WorldToGridPosition(player.transform.position);

        if (!gridManager.IsInsideGrid(playerTile))
            return false;

        int dx = playerTile.x - explosionCenter.x;
        int dy = playerTile.y - explosionCenter.y;

        int tileDistance =
            GetExplosionDistance(dx, dy);

        if (!IsInsideExplosionShape(
            dx,
            dy,
            effectiveRadius,
            explosionShape))
        {
            return false;
        }

        int knockbackDistance =
            CalculateKnockbackDistanceForPreview(
                tileDistance,
                effectiveRadius,
                player
            );

        if (knockbackDistance <= 0)
            return false;

        UnitMoveBrain moveBrain =
            player.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
            moveBrain = player.GetComponentInParent<UnitMoveBrain>();

        if (moveBrain == null)
            moveBrain = player.GetComponentInChildren<UnitMoveBrain>();

        if (moveBrain == null)
            return false;

        return moveBrain.TryGetKnockbackLandingTile(
            explosionCenter,
            knockbackDistance,
            out landingTile
        );
    }

    private int CalculateKnockbackDistanceForPreview(
        int distanceFromCenter,
        int effectiveRadius,
        GameObject target)
    {
        if (IsBoss(target))
            return 1;

        if (effectiveRadius <= 0)
            return 1;

        if (distanceFromCenter > effectiveRadius)
            return 0;

        float normalizedDistance =
            Mathf.Clamp01(
                (float)distanceFromCenter / effectiveRadius
            );

        return Mathf.Max(
            1,
            Mathf.RoundToInt(
                Mathf.Lerp(
                    effectiveRadius,
                    1f,
                    normalizedDistance
                )
            )
        );
    }

    // ============================================================
    // GETTERS
    // ============================================================

    public int GetRadius() => radius;

    public int GetDamage() => damage;

    public AbilitySO.RangeShape GetExplosionShape()
        => explosionShape;

    public float GetTotalDamageFalloff()
        => totalDamageFalloff;

    public GameObject GetOwner() => owner;

    public bool GetAllowFriendlyFire()
        => allowFriendlyFire;

    // True when this explosion can knock back at all. The owner still
    // needs the knockback upgrade.
    public bool AppliesKnockback() => applyKnockback;

    public bool HasExploded() => exploded;
}
