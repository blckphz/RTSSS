using System.Collections.Generic;
using UnityEngine;

// Shows above every enemy what it would do if its turn started right now:
// attack (swords, and its target gets a marker), walk towards you (boot),
// or nothing in reach (eye). It is a forecast: it updates as the board
// changes, and enemies that act later in the turn are drawn fainter,
// because the ones before them can change the situation.
public class EnemyIntentIcons : MonoBehaviour
{
    private enum Intent
    {
        Attack,
        Advance,
        Idle
    }

    // Where the icon goes. Next to the health bar keeps it off the bar;
    // above the head is the old spot (it falls back to that when an
    // enemy has no health bar).
    public enum IconPlacement
    {
        LeftOfHealthBar,
        RightOfHealthBar,
        BelowHealthBar,
        AboveHead
    }

    [Header("Icons")]
    [SerializeField] private Sprite attackIcon;
    [SerializeField] private Sprite advanceIcon;
    [SerializeField] private Sprite idleIcon;
    [Tooltip("Drawn on every unit an enemy is going to attack.")]
    [SerializeField] private Sprite targetMarker;

    [Header("Look")]
    [SerializeField] private IconPlacement placement = IconPlacement.LeftOfHealthBar;
    [Tooltip("Gap between the health bar and the icon, in world units.")]
    [SerializeField] private float healthBarGap = 0.05f;
    [SerializeField] private float iconScale = 0.6f;
    [Tooltip("Overall opacity of the intent icons (1 = solid).")]
    [SerializeField, Range(0f, 1f)] private float iconOpacity = 0.75f;
    [Tooltip("How much the icons grow and shrink while breathing (0.1 = 10%).")]
    [SerializeField, Range(0f, 0.5f)] private float breathAmount = 0.1f;
    [Tooltip("Breaths per second.")]
    [SerializeField, Min(0f)] private float breathSpeed = 0.8f;
    [Tooltip("Extra fade at the bottom of each breath (0 = none).")]
    [SerializeField, Range(0f, 1f)] private float breathFade = 0.25f;
    [Tooltip("Gap between the top of the enemy's sprite and the icon.")]
    [SerializeField] private float iconHeadroom = 0.3f;
    [SerializeField] private float targetMarkerScale = 1f;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 500;
    [Tooltip("Opacity of the icon of the enemy that acts last. The first one is fully opaque.")]
    [SerializeField, Range(0f, 1f)] private float lastEnemyAlpha = 0.5f;
    [Tooltip("Attacks that need a move first are a bit less certain.")]
    [SerializeField, Range(0f, 1f)] private float afterMoveAlpha = 0.8f;
    [SerializeField] private float bobAmount = 0.04f;
    [SerializeField] private float bobSpeed = 2.5f;
    [SerializeField] private float targetPulseSpeed = 3f;
    [SerializeField] private float fadeSpeed = 8f;

    [Header("Update")]
    [Tooltip("Seconds between forecasts while it is your turn.")]
    [SerializeField, Min(0.05f)] private float refreshInterval = 0.2f;

    private struct Forecast
    {
        public AttackUnit enemy;
        public Intent intent;
        // Whatever it will hit: a unit, but also a barrel or the beacon.
        public GameObject target;
        public float alpha;
    }

    private readonly List<Forecast> forecasts = new List<Forecast>();
    private readonly List<SpriteRenderer> iconPool = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> markerPool = new List<SpriteRenderer>();
    private readonly Dictionary<GameObject, float> targetAlpha = new Dictionary<GameObject, float>();

    private EncounterManager encounterManager;
    private RoundManager roundManager;
    private float refreshTimer;
    private float visibility;

    private void Awake()
    {
        encounterManager = FindFirstObjectByType<EncounterManager>();
        roundManager = FindFirstObjectByType<RoundManager>();
    }

    private void LateUpdate()
    {
        bool show = IsPlayerTurn();

        visibility = Mathf.MoveTowards(visibility, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);

        if (show)
        {
            refreshTimer -= Time.unscaledDeltaTime;

            if (refreshTimer <= 0f)
            {
                refreshTimer = refreshInterval;
                Refresh();
            }
        }
        else
        {
            refreshTimer = 0f;
        }

        if (visibility <= 0f)
        {
            HideAll();
            return;
        }

        Draw();
    }

    private bool IsPlayerTurn()
    {
        if (encounterManager == null)
            encounterManager = FindFirstObjectByType<EncounterManager>();

        if (roundManager == null)
            roundManager = FindFirstObjectByType<RoundManager>();

        return encounterManager != null &&
               roundManager != null &&
               encounterManager.IsEncounterRunning() &&
               encounterManager.IsPreparing() &&
               !roundManager.IsRoundRunning() &&
               roundManager.IsSetupPhase();
    }

    // ------------------------------------------------------------
    // Forecast
    // ------------------------------------------------------------

    private void Refresh()
    {
        forecasts.Clear();
        mainSprites.Clear();

        List<AttackUnit> enemies = CombatUtility.GetUnitsByTeam(Team.Enemy);

        if (enemies == null)
            return;

        int acting = 0;

        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null && !enemies[i].IsDead() &&
                enemies[i].GetComponent<UnitAttackBrain>() != null &&
                HasAbility(enemies[i]))
            {
                acting++;
            }
        }

        int order = 0;

        for (int i = 0; i < enemies.Count; i++)
        {
            AttackUnit enemy = enemies[i];

            if (enemy == null || enemy.IsDead())
                continue;

            UnitAttackBrain brain = enemy.GetComponent<UnitAttackBrain>();

            // Barrels and other props have no abilities: no icon.
            if (brain == null || !HasAbility(enemy))
                continue;

            Forecast forecast = Predict(enemy, brain, out bool afterMove);

            float orderT = acting > 1 ? (float)order / (acting - 1) : 0f;
            forecast.alpha = Mathf.Lerp(1f, lastEnemyAlpha, orderT) *
                             (afterMove ? afterMoveAlpha : 1f);

            forecasts.Add(forecast);
            order++;
        }
    }

    private Forecast Predict(AttackUnit enemy, UnitAttackBrain brain, out bool afterMove)
    {
        afterMove = false;

        Forecast forecast = new Forecast { enemy = enemy, intent = Intent.Idle };

        if (!enemy.CanAttack())
            return forecast;

        // Enemies attack first from where they stand...
        if (brain.PeekBestAttack(out GameObject targetObject) != null && targetObject != null)
        {
            forecast.intent = Intent.Attack;
            AttackUnit targetUnit = targetObject.GetComponentInParent<AttackUnit>();
            forecast.target = targetUnit != null ? targetUnit.gameObject : targetObject;
            return forecast;
        }

        UnitMoveBrain moveBrain = enemy.GetComponent<UnitMoveBrain>();
        int moveRange = moveBrain != null ? moveBrain.GetMoveRange() : 0;

        if (moveRange <= 0)
            return forecast;

        forecast.intent = Intent.Advance;

        // ...then walk, and some can still attack after walking.
        AttackUnit reachable = FindTargetAfterMove(enemy, moveRange);

        if (reachable != null)
        {
            forecast.intent = Intent.Attack;
            forecast.target = reachable.gameObject;
            afterMove = true;
        }

        return forecast;
    }

    private static bool HasAbility(AttackUnit unit)
    {
        List<AbilitySO> abilities = unit.GetAbilities();

        if (abilities == null)
            return false;

        for (int i = 0; i < abilities.Count; i++)
        {
            if (abilities[i] != null)
                return true;
        }

        return false;
    }

    private static AttackUnit FindTargetAfterMove(AttackUnit enemy, int moveRange)
    {
        GridManager grid = enemy.GetGridManager();

        if (grid == null)
            return null;

        int bestReach = -1;

        foreach (AbilitySO ability in enemy.GetAbilities())
        {
            if (ability == null ||
                !ability.CanAttackWithThisAfterMove() ||
                !enemy.IsAbilityReady(ability))
            {
                continue;
            }

            bestReach = Mathf.Max(bestReach, enemy.GetEffectiveRange(ability));
        }

        if (bestReach < 0)
            return null;

        Vector2Int from = TileOf(grid, enemy);
        AttackUnit best = null;
        int bestDistance = int.MaxValue;

        foreach (AttackUnit unit in CombatUtility.GetAllAliveUnits())
        {
            if (unit == null || unit == enemy ||
                !enemy.IsValidTarget(unit.gameObject) ||
                Stealth.IsHiddenFrom(enemy, unit))
            {
                continue;
            }

            int distance = grid.GetDistance(from, TileOf(grid, unit));

            if (distance <= moveRange + bestReach && distance < bestDistance)
            {
                bestDistance = distance;
                best = unit;
            }
        }

        return best;
    }

    private static Vector2Int TileOf(GridManager grid, AttackUnit unit)
    {
        UnitTilePin pin = unit.GetComponent<UnitTilePin>();

        if (pin != null && pin.HasTile())
            return pin.GetTile();

        return grid.WorldToGridPosition(unit.transform.position);
    }

    // ------------------------------------------------------------
    // Drawing
    // ------------------------------------------------------------

    private void Draw()
    {
        float time = Time.unscaledTime;
        int icons = 0;

        targetAlpha.Clear();

        for (int i = 0; i < forecasts.Count; i++)
        {
            Forecast forecast = forecasts[i];

            if (forecast.enemy == null || forecast.enemy.IsDead())
                continue;

            Sprite sprite = forecast.intent == Intent.Attack ? attackIcon
                : forecast.intent == Intent.Advance ? advanceIcon
                : idleIcon;

            if (sprite == null)
                continue;

            SpriteRenderer icon = Get(iconPool, icons++, "Intent Icon");
            icon.sprite = sprite;
            // Slow breath: in and out, a little fainter when small. Each
            // enemy breathes a bit out of step with the others.
            float breath = 0.5f + 0.5f * Mathf.Sin((time * breathSpeed + i * 0.37f) * Mathf.PI * 2f);
            float breathAlpha = 1f - breathFade * (1f - breath);

            icon.color = new Color(1f, 1f, 1f, forecast.alpha * visibility * iconOpacity * breathAlpha);
            icon.transform.localScale = Vector3.one * iconScale * (1f + breathAmount * (breath - 0.5f) * 2f);
            icon.transform.position = IconPosition(forecast.enemy, icon) +
                Vector3.up * (Mathf.Sin(time * bobSpeed + i) * bobAmount);

            if (forecast.intent == Intent.Attack && !IsGone(forecast.target))
            {
                targetAlpha.TryGetValue(forecast.target, out float current);
                targetAlpha[forecast.target] = Mathf.Max(current, forecast.alpha);
            }
        }

        for (int i = icons; i < iconPool.Count; i++)
            iconPool[i].enabled = false;

        int markers = 0;

        if (targetMarker != null)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(time * targetPulseSpeed);

            foreach (KeyValuePair<GameObject, float> pair in targetAlpha)
            {
                if (pair.Key == null)
                    continue;

                SpriteRenderer marker = Get(markerPool, markers++, "Intent Target");
                marker.sprite = targetMarker;
                marker.color = new Color(1f, 1f, 1f, pair.Value * visibility);
                marker.transform.localScale = Vector3.one * targetMarkerScale * pulse;
                marker.transform.position = CentreOf(pair.Key.transform);
            }
        }

        for (int i = markers; i < markerPool.Count; i++)
            markerPool[i].enabled = false;
    }

    private void HideAll()
    {
        foreach (SpriteRenderer icon in iconPool)
            icon.enabled = false;

        foreach (SpriteRenderer marker in markerPool)
            marker.enabled = false;
    }

    private SpriteRenderer Get(List<SpriteRenderer> pool, int index, string name)
    {
        while (pool.Count <= index)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(transform, false);

            SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
            renderer.sortingLayerName = sortingLayerName;
            renderer.sortingOrder = sortingOrder;

            pool.Add(renderer);
        }

        SpriteRenderer result = pool[index];
        result.enabled = true;
        return result;
    }

    private readonly Vector3[] barCorners = new Vector3[4];

    private Vector3 IconPosition(AttackUnit unit, SpriteRenderer icon)
    {
        HealthManager health = placement != IconPlacement.AboveHead
            ? unit.GetHealthManager()
            : null;

        RectTransform bar = health != null ? health.GetHealthBarRect() : null;

        if (bar == null)
            return AboveHead(unit);

        // Corners: bottom-left, top-left, top-right, bottom-right. Worked
        // out from them, so it still fits when the board is turned.
        bar.GetWorldCorners(barCorners);

        Vector3 iconSize = icon.sprite != null
            ? icon.sprite.bounds.extents * iconScale
            : Vector3.zero;

        Vector3 from;
        Vector3 outwards;
        float halfIcon;

        switch (placement)
        {
            case IconPlacement.RightOfHealthBar:
                from = (barCorners[2] + barCorners[3]) * 0.5f;
                outwards = barCorners[3] - barCorners[0];
                halfIcon = iconSize.x;
                break;

            case IconPlacement.BelowHealthBar:
                from = (barCorners[0] + barCorners[3]) * 0.5f;
                outwards = barCorners[0] - barCorners[1];
                halfIcon = iconSize.y;
                break;

            default:
                from = (barCorners[0] + barCorners[1]) * 0.5f;
                outwards = barCorners[0] - barCorners[3];
                halfIcon = iconSize.x;
                break;
        }

        Vector3 position = from + outwards.normalized * (healthBarGap + halfIcon);
        position.z = unit.transform.position.z;
        return position;
    }

    private Vector3 AboveHead(AttackUnit unit)
    {
        SpriteRenderer body = MainSprite(unit);

        if (body == null)
            return unit.transform.position + Vector3.up * 1.2f;

        Bounds bounds = body.bounds;
        return new Vector3(bounds.center.x, bounds.max.y + iconHeadroom, unit.transform.position.z);
    }

    private static bool IsGone(GameObject target)
    {
        if (target == null || !target.activeInHierarchy)
            return true;

        HealthManager health = target.GetComponentInParent<HealthManager>();
        return health != null && health.IsDead();
    }

    private static Vector3 CentreOf(Component unit)
    {
        SpriteRenderer body = MainSprite(unit);

        return body != null
            ? new Vector3(body.bounds.center.x, body.bounds.center.y, unit.transform.position.z)
            : unit.transform.position;
    }

    // The biggest sprite of each enemy, so it isn't searched for again
    // every frame. Emptied on every Refresh.
    private static readonly Dictionary<Component, SpriteRenderer> mainSprites =
        new Dictionary<Component, SpriteRenderer>();

    private static SpriteRenderer MainSprite(Component unit)
    {
        SpriteRenderer own = unit.GetComponent<SpriteRenderer>();

        if (own != null && own.enabled)
            return own;

        if (mainSprites.TryGetValue(unit, out SpriteRenderer cached) &&
            cached != null && cached.enabled && cached.sprite != null)
            return cached;

        SpriteRenderer best = null;
        float bestArea = 0f;

        foreach (SpriteRenderer renderer in unit.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!renderer.enabled || renderer.sprite == null)
                continue;

            float area = renderer.bounds.size.x * renderer.bounds.size.y;

            if (area > bestArea)
            {
                bestArea = area;
                best = renderer;
            }
        }

        mainSprites[unit] = best;
        return best;
    }
}