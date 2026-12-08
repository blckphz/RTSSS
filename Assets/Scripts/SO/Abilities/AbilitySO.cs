
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public abstract class AbilitySO : ScriptableObject
{
    public enum RangeShape
    {
        Diamond,
        Box,
        FourDirections,
        Diagonal,
        FourdirectionsAndDiragonal,
        Shotgun,
        Circle
    }

    public enum Grounded
    {
        Normal,
        Grounded
    }

    public enum DamageType
    {
        Physical,
        Magical,
        Special
    }

    public enum TargetType
    {
        Enemy,
        Player,
        Neutral,
        Any
    }

    public enum AbilityTimeRestriction
    {
        AnyTime,
        DayOnly,
        NightOnly
    }

    public enum AbilitySlot
    {
        Ability1,
        Ability2,
        Ability3,
        Ability4
    }

    [Header("Ability")]
    [SerializeField] private string abilityName;
    [SerializeField] private Sprite abilityIcon;

    [TextArea]
    [SerializeField] private string description;

    [SerializeField] private DamageType damageType;

    public AudioClip launchSFX;

    [Header("Ability Slot")]
    [Tooltip(
        "Which slot this ability sits in. A ring for slot 2 applies " +
        "to whichever ability is in slot 2.")]
    [SerializeField] private AbilitySlot abilitySlot = AbilitySlot.Ability1;

    [Header("Day / Night Restriction")]
    [SerializeField]
    private AbilityTimeRestriction timeRestriction =
        AbilityTimeRestriction.AnyTime;

    public bool NeedEnemy;

    [Header("Combat")]
    [SerializeField] private int damage = 10;
    [SerializeField, Min(0)] private int cooldown = 0;

    [Header("Critical Hits")]
    [SerializeField, Range(0f, 100f)]
    private float criticalChance = 0f;

    [Tooltip("Extra critical damage in percent. 100 means double damage.")]
    [SerializeField, Min(0f)]
    private float criticalDamageBonus = 100f;

    [SerializeField] private bool canAttackWithThisAfterMove = false;
    [SerializeField, Min(0)] private int usesPerTurn = 1;
    [SerializeField, Min(0f)] private float useDuration = 0.25f;

    [Header("Screen Shake")]
    [SerializeField] private bool enableScreenShake = true;
    [SerializeField, Min(0f)] private float screenShakeIntensity = 1.5f;
    [SerializeField, Min(0f)] private float screenShakeDuration = 0.15f;

    [Header("Targeting")]
    [SerializeField] private TargetType targetType = TargetType.Enemy;
    [SerializeField] private Grounded groundtype = Grounded.Normal;

    [Header("Targeting Range")]
    [SerializeField, Min(1)] private int range = 1;
    [SerializeField, Min(0)] private int minDistance = 0;
    [SerializeField] private RangeShape rangeShape = RangeShape.Diamond;

    public string GetAbilityName() => abilityName;
    public Sprite GetAbilityIcon() => abilityIcon;
    public string GetDescription() => description;
    public int GetDamage() => damage;
    public int GetCooldown() => cooldown;
    public int GetUsesPerTurn() => usesPerTurn;
    public float GetUseDuration() => useDuration;
    public int GetRange() => range;
    public int GetMinDistance() => minDistance;
    public RangeShape GetRangeShape() => rangeShape;
    public TargetType GetTargetType() => targetType;
    public bool CanAttackWithThisAfterMove() => canAttackWithThisAfterMove;
    public bool NeedsEnemy() => NeedEnemy;

    public DamageType GetDamageType() => damageType;

    public bool ShouldShakeScreen() => enableScreenShake;
    public float GetScreenShakeIntensity() => screenShakeIntensity;
    public float GetScreenShakeDuration() => screenShakeDuration;

    public AbilitySlot GetAbilitySlot()
    {
        return abilitySlot;
    }

    public AbilityTimeRestriction GetTimeRestriction()
    {
        return timeRestriction;
    }

    // ============================================================
    // DAY / NIGHT RESTRICTION
    // ============================================================

    public bool CanUseDuringCurrentTime()
    {
        if (timeRestriction == AbilityTimeRestriction.AnyTime)
            return true;

        DayNightManager dayNightManager = FindDayNightManager();

        if (dayNightManager == null)
        {
            Debug.LogWarning(
                $"[{abilityName}] DayNightManager not found. " +
                "This restricted ability cannot be used."
            );

            return false;
        }

        switch (timeRestriction)
        {
            case AbilityTimeRestriction.DayOnly:
                return dayNightManager.IsDay();

            case AbilityTimeRestriction.NightOnly:
                return dayNightManager.IsNight();

            default:
                return true;
        }
    }

    // ============================================================
    // EFFECTIVE DAMAGE
    // ============================================================

    public virtual int GetEffectiveDamage(GameObject user)
    {
        if (user == null)
            return damage;

        AttackUnit attackUnit = FindComponent<AttackUnit>(user);

        if (attackUnit != null)
            return Mathf.Max(0, attackUnit.GetEffectiveDamage(this));

        UpgradeableCombatUnit upgradeable =
            FindComponent<UpgradeableCombatUnit>(user);

        int effectiveDamage = upgradeable != null
            ? upgradeable.GetEffectiveDamage(this)
            : damage;

        return Mathf.Max(0, effectiveDamage);
    }

    // ============================================================
    // CRITICAL HITS
    // ============================================================

    public float GetCriticalChance()
    {
        return Mathf.Clamp(criticalChance, 0f, 100f);
    }

    public float GetCriticalDamageBonus()
    {
        return Mathf.Max(0f, criticalDamageBonus);
    }

    // Crit values including the user's upgrades and status effects.
    public float GetCriticalChance(GameObject user)
    {
        return Mathf.Clamp(
            criticalChance + GetUserStat(user, StatKeys.CritChance),
            0f,
            100f);
    }

    public float GetCriticalDamageBonus(GameObject user)
    {
        return Mathf.Max(
            0f,
            criticalDamageBonus + GetUserStat(user, StatKeys.CritDamage));
    }

    // Bonus the user has for a stat when using this ability.
    protected float GetUserStat(GameObject user, string stat)
    {
        AttackUnit unit = FindComponent<AttackUnit>(user);

        return unit != null ? unit.GetStat(stat, this) : 0f;
    }

    public int CalculateDamage(
        GameObject user,
        int baseDamage,
        out bool isCritical)
    {
        isCritical = false;
        baseDamage = Mathf.Max(0, baseDamage);

        if (baseDamage <= 0)
            return 0;

        if (Random.Range(0f, 100f) >= GetCriticalChance(user))
            return baseDamage;

        isCritical = true;

        float multiplier = 1f + GetCriticalDamageBonus(user) / 100f;

        return Mathf.Max(
            0,
            Mathf.RoundToInt(baseDamage * multiplier)
        );
    }

    // ============================================================
    // EFFECTIVE RANGE
    // ============================================================

    public virtual int GetEffectiveRange(GameObject user)
    {
        if (user == null)
            return Mathf.Max(1, range);

        AttackUnit attackUnit = FindComponent<AttackUnit>(user);

        if (attackUnit != null)
            return attackUnit.GetEffectiveRange(this);

        UpgradeableCombatUnit upgradeable =
            FindComponent<UpgradeableCombatUnit>(user);

        int effectiveRange = upgradeable != null
            ? upgradeable.GetEffectiveRange(this)
            : range;

        return Mathf.Max(1, effectiveRange);
    }

    // ============================================================
    // ABILITY HOOKS
    //
    // The shared systems (AttackUnit, the grid highlight, the info
    // panel) ask the ability these questions instead of checking
    // "is this a ChainLightning / FrontAttack / ...". A new ability
    // class overrides the ones it needs and nothing else has to change.
    // ============================================================

    // Return true to decide yourself whether "target" may be attacked
    // with this ability (result goes in isValid). Return false to keep
    // the default rule: only units of another team.
    public virtual bool TryOverrideTargetValidity(
        AttackUnit user,
        GameObject target,
        Team userTeam,
        Team targetTeam,
        out bool isValid)
    {
        isValid = false;
        return false;
    }

    // Called the moment the attack animation starts, before the hit.
    // Use it for wind-up visuals and sounds.
    public virtual void OnAttackStart(GameObject user, GameObject target)
    {
    }

    // True when the attack only counts as finished after something the
    // ability spawned reports back (AttackUnit.OnEggLanded), instead of
    // when the attack animation ends.
    public virtual bool FinishesOnExternalSignal => false;

    // True when the ability is aimed in a direction with the mouse and
    // the preview should follow the cursor.
    public virtual bool IsDirectional => rangeShape == RangeShape.Shotgun;

    // True when clicking one of your own units with this ability
    // selected should use the ability on it instead of selecting it.
    public virtual bool CanTargetFriendlyUnits => false;

    // True when the range preview should use the healing colours.
    public virtual bool IsHealing => false;

    // Replace the "Damage | Range | Crit" line of the info panel.
    // Return false to keep the default line.
    public virtual bool TryGetCustomStatLine(AttackUnit user, out string line)
    {
        line = null;
        return false;
    }

    // Extra lines for the info panel (bounces, blast radius, ...).
    public virtual void AppendTooltipLines(
        System.Text.StringBuilder builder,
        AttackUnit user)
    {
    }

    // ============================================================
    // SHARED SCENE LOOKUPS
    //
    // Found once per scene and remembered, instead of searching the
    // scene every time an ability is checked or used.
    // ============================================================

    private static GridManager cachedGrid;
    private static DayNightManager cachedDayNightManager;

    protected static GridManager FindGrid()
    {
        if (cachedGrid == null)
            cachedGrid = FindFirstObjectByType<GridManager>();

        return cachedGrid;
    }

    protected static DayNightManager FindDayNightManager()
    {
        if (cachedDayNightManager == null)
        {
            cachedDayNightManager =
                FindFirstObjectByType<DayNightManager>();
        }

        return cachedDayNightManager;
    }

    // ============================================================
    // FIND COMPONENT
    // ============================================================

    // Looks on the object, then its parents, then its children.
    // Ability classes can use this instead of their own copy.
    protected static T FindComponent<T>(GameObject obj)
        where T : Component
    {
        if (obj == null)
            return null;

        T component = obj.GetComponent<T>();

        if (component == null)
            component = obj.GetComponentInParent<T>();

        if (component == null)
            component = obj.GetComponentInChildren<T>();

        return component;
    }

    // ============================================================
    // GRID / DIRECTION HELPERS
    // ============================================================

    protected Vector2Int GetUserGridPosition(
        GridManager gridManager,
        GameObject user)
    {
        if (gridManager == null || user == null)
            return Vector2Int.zero;

        AttackUnit unit = FindComponent<AttackUnit>(user);

        if (unit != null)
            return unit.GetLogicalGridPosition();

        return gridManager.WorldToGridPosition(user.transform.position);
    }

    protected Vector2Int GetFacingDirection(GameObject user)
    {
        if (user == null)
            return Vector2Int.up;

        UnitMoveBrain moveBrain = FindComponent<UnitMoveBrain>(user);

        if (moveBrain != null)
        {
            Vector2Int direction = moveBrain.GetFacingDirection();

            if (direction != Vector2Int.zero)
                return direction;
        }

        return Vector2Int.up;
    }

    protected Vector2Int GetMouseDirection(
        GridManager gridManager,
        GameObject user)
    {
        if (gridManager == null ||
            user == null ||
            Camera.main == null ||
            Mouse.current == null)
            return Vector2Int.up;

        Vector2 mouseScreenPosition = Mouse.current.position.ReadValue();

        Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(
            new Vector3(
                mouseScreenPosition.x,
                mouseScreenPosition.y,
                Mathf.Abs(Camera.main.transform.position.z)
            )
        );

        Vector2Int mouseTile =
            gridManager.WorldToGridPosition(mouseWorldPosition);

        Vector2Int userTile = GetUserGridPosition(gridManager, user);

        Vector2Int difference = mouseTile - userTile;

        if (difference == Vector2Int.zero)
            return Vector2Int.up;

        if (Mathf.Abs(difference.x) > Mathf.Abs(difference.y))
            return difference.x > 0 ? Vector2Int.right : Vector2Int.left;

        return difference.y > 0 ? Vector2Int.up : Vector2Int.down;
    }

    // ============================================================
    // MOVEMENT
    // ============================================================

    public bool CanUseAfterMovement(GameObject user)
    {
        if (user == null)
            return false;

        UnitMoveBrain moveBrain = FindComponent<UnitMoveBrain>(user);

        if (moveBrain == null)
            return true;

        if (moveBrain.CanMoveThisTurn())
            return true;

        return canAttackWithThisAfterMove;
    }

    // ============================================================
    // TEAM VALIDATION
    // ============================================================

    private bool IsEnemyTeam(Team userTeam, Team targetTeam)
    {
        if (userTeam == Team.Player || userTeam == Team.Ally)
            return targetTeam == Team.Enemy;

        if (userTeam == Team.Enemy)
            return targetTeam == Team.Player ||
                   targetTeam == Team.Ally;

        return false;
    }

    private bool IsNeutralTeam(Team targetTeam)
    {
        return targetTeam == Team.Neutral;
    }

    // ============================================================
    // RANGE TILES
    // ============================================================

    public virtual List<Vector2Int> GetRangeTiles(
        GridManager gridManager,
        GameObject user)
    {
        List<Vector2Int> tiles = new List<Vector2Int>();

        if (gridManager == null || user == null)
            return tiles;

        Vector2Int origin = GetUserGridPosition(gridManager, user);

        int abilityRange = Mathf.Max(1, GetEffectiveRange(user));
        int minimumDistance = Mathf.Clamp(minDistance, 0, abilityRange);

        switch (rangeShape)
        {
            case RangeShape.Diamond:
                for (int x = -abilityRange; x <= abilityRange; x++)
                {
                    for (int y = -abilityRange; y <= abilityRange; y++)
                    {
                        if (x == 0 && y == 0)
                            continue;

                        int distance = Mathf.Abs(x) + Mathf.Abs(y);

                        if (distance > abilityRange || distance < minimumDistance)
                            continue;

                        AddValidTile(gridManager, tiles, origin + new Vector2Int(x, y));
                    }
                }
                break;

            case RangeShape.Circle:
                for (int x = -abilityRange; x <= abilityRange; x++)
                {
                    for (int y = -abilityRange; y <= abilityRange; y++)
                    {
                        if (x == 0 && y == 0)
                            continue;

                        int distanceSquared = x * x + y * y;

                        if (distanceSquared > abilityRange * abilityRange)
                            continue;

                        if (distanceSquared < minimumDistance * minimumDistance)
                            continue;

                        AddValidTile(gridManager, tiles, origin + new Vector2Int(x, y));
                    }
                }
                break;

            case RangeShape.Box:
                for (int x = -abilityRange; x <= abilityRange; x++)
                {
                    for (int y = -abilityRange; y <= abilityRange; y++)
                    {
                        if (x == 0 && y == 0)
                            continue;

                        int distance = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));

                        if (distance > abilityRange || distance < minimumDistance)
                            continue;

                        AddValidTile(gridManager, tiles, origin + new Vector2Int(x, y));
                    }
                }
                break;

            case RangeShape.FourDirections:
                for (int i = 1; i <= abilityRange; i++)
                {
                    if (i < minimumDistance)
                        continue;

                    AddValidTile(gridManager, tiles, origin + Vector2Int.up * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.down * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.left * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.right * i);
                }
                break;

            case RangeShape.Diagonal:
                for (int i = 1; i <= abilityRange; i++)
                {
                    if (i < minimumDistance)
                        continue;

                    AddValidTile(gridManager, tiles, origin + new Vector2Int(i, i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(-i, i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(i, -i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(-i, -i));
                }
                break;

            case RangeShape.FourdirectionsAndDiragonal:
                for (int i = 1; i <= abilityRange; i++)
                {
                    if (i < minimumDistance)
                        continue;

                    AddValidTile(gridManager, tiles, origin + Vector2Int.up * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.down * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.left * i);
                    AddValidTile(gridManager, tiles, origin + Vector2Int.right * i);

                    AddValidTile(gridManager, tiles, origin + new Vector2Int(i, i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(-i, i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(i, -i));
                    AddValidTile(gridManager, tiles, origin + new Vector2Int(-i, -i));
                }
                break;

            case RangeShape.Shotgun:
                Vector2Int direction = GetMouseDirection(gridManager, user);

                for (int distance = 1; distance <= abilityRange; distance++)
                {
                    if (distance < minimumDistance)
                        continue;

                    int halfWidth = distance - 1;

                    for (int side = -halfWidth; side <= halfWidth; side++)
                    {
                        Vector2Int offset;

                        if (direction == Vector2Int.up || direction == Vector2Int.down)
                        {
                            offset = new Vector2Int(side, direction.y * distance);
                        }
                        else
                        {
                            offset = new Vector2Int(direction.x * distance, side);
                        }

                        AddValidTile(gridManager, tiles, origin + offset);
                    }
                }
                break;
        }

        return tiles;
    }

    // ============================================================
    // HITBOX
    // ============================================================

    public virtual List<Vector2Int> GetHitboxTiles(
        GridManager gridManager,
        GameObject user,
        GameObject target = null)
    {
        return GetRangeTiles(gridManager, user);
    }

    protected void AddValidTile(
        GridManager gridManager,
        List<Vector2Int> tiles,
        Vector2Int position)
    {
        if (gridManager == null || !gridManager.IsInsideGrid(position))
            return;

        if (!tiles.Contains(position))
            tiles.Add(position);
    }

    // ============================================================
    // CAN HIT OBJECT
    // ============================================================

    public virtual bool CanHit(
        GridManager gridManager,
        GameObject user,
        GameObject target)
    {
        if (!CanUseDuringCurrentTime())
            return false;

        if (gridManager == null || user == null || target == null)
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        if (NeedEnemy && !CanTargetObject(user, target))
            return false;

        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (targetUnit == null)
        {
            Vector2Int targetPosition =
                gridManager.WorldToGridPosition(target.transform.position);

            return CanHitTile(gridManager, user, targetPosition);
        }

        Vector2Int anchor = targetUnit.GetLogicalGridPosition();

        CharacterSO character = targetUnit.GetCharacterData();

        int footprintSize = character != null
            ? Mathf.Max(1, character.GetFootprintSize())
            : Mathf.Max(1, gridManager.GetUnitFootprintSize(targetUnit.gameObject));

        int minOffset = -(footprintSize / 2);

        for (int x = 0; x < footprintSize; x++)
        {
            for (int y = 0; y < footprintSize; y++)
            {
                Vector2Int occupiedTile = anchor + new Vector2Int(
                    minOffset + x,
                    minOffset + y
                );

                if (!gridManager.IsInsideGrid(occupiedTile))
                    continue;

                if (CanHitTile(gridManager, user, occupiedTile))
                    return true;
            }
        }

        return false;
    }

    // ============================================================
    // TARGET VALIDATION
    // ============================================================

    public virtual bool CanTargetObject(GameObject user, GameObject target)
    {
        if (user == null || target == null)
            return false;

        AttackUnit userUnit = FindComponent<AttackUnit>(user);
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (userUnit == null || targetUnit == null)
            return false;

        Team userTeam = userUnit.GetTeam();
        Team targetTeam = targetUnit.GetTeam();

        switch (targetType)
        {
            case TargetType.Enemy:
                return IsEnemyTeam(userTeam, targetTeam);

            case TargetType.Player:
                return targetTeam == Team.Player;

            case TargetType.Neutral:
                return IsNeutralTeam(targetTeam);

            case TargetType.Any:
                return true;

            default:
                return false;
        }
    }

    // ============================================================
    // CAN HIT TILE
    // ============================================================

    public virtual bool CanHitTile(
        GridManager gridManager,
        GameObject user,
        Vector2Int targetPosition)
    {
        if (!CanUseDuringCurrentTime())
            return false;

        if (gridManager == null || user == null)
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        if (!gridManager.IsInsideGrid(targetPosition))
            return false;

        List<Vector2Int> rangeTiles = GetRangeTiles(gridManager, user);

        return rangeTiles != null && rangeTiles.Contains(targetPosition);
    }

    // ============================================================
    // USE ON OBJECT
    // ============================================================

    public virtual bool Use(GameObject user, GameObject target)
    {
        if (!CanUseDuringCurrentTime())
            return false;

        if (user == null || target == null)
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        return true;
    }

    // ============================================================
    // USE ON TILE
    // ============================================================

    public virtual bool UseAtTile(
        GameObject user,
        GridManager gridManager,
        Vector2Int targetTile)
    {
        if (!CanUseDuringCurrentTime())
            return false;

        if (user == null || gridManager == null)
            return false;

        if (!CanUseAfterMovement(user))
            return false;

        return CanHitTile(gridManager, user, targetTile);
    }
}
