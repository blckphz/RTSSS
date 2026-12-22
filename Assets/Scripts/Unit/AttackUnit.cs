using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AttackUnit : MonoBehaviour
{
    public static event Action<AttackUnit, AbilitySO> OnAbilityUsed;

    [Header("Character Data")]
    [SerializeField] private CharacterSO characterData;

    [Header("Unit Data")]
    [SerializeField] private UnitData unitData;

    [Header("Abilities")]
    [SerializeField] private List<AbilityData> abilities = new();

    [Header("References")]
    [SerializeField] private HealthManager healthManager;
    [SerializeField] private AnimationController animationController;
    [SerializeField] private UpgradeableCombatUnit upgradeableCombatUnit;
    [SerializeField] private DayNightManager dayNightManager;

    [Header("Attack Animation")]
    [SerializeField] private bool useDirectionalEnemyAttackAnimation;
    [SerializeField] private string attackAnimatorLayerName = "attackLayer";

    [Header("AI Targeting")]
    [SerializeField] private bool playerLocked;
    [SerializeField] private bool ignoreByEnemies;

    [Header("Day / Night Bonuses")]
    [SerializeField] private DayNightType dayNightType = DayNightType.NeutralType;

    [SerializeField] private int dayDamageBonus;
    [SerializeField] private int nightDamageBonus;
    [SerializeField] private int dayMoveRangeBonus;
    [SerializeField] private int nightMoveRangeBonus;

    [Header("Encounter Settings")]
    [SerializeField] private bool countsTowardVictory = true;

    private UpdateManager updateManager;
    private UnitMoveBrain moveBrain;
    private IAttackAnimation attackAnimation;
    private GridManager cachedGridManager;
    private UnitTilePin unitTilePin;

    private int attackAnimatorLayerIndex = -1;

    [SerializeField] private Vector2Int logicalGridPosition;
    private bool hasLogicalGridPosition;

    private AbilitySO animationEventAbility;
    private GameObject animationEventTarget;
    private Vector2Int animationEventTargetTile;

    private bool animationEventFired;
    private bool attackInProgress;
    private bool waitingForEggLanding;

    public enum DayNightType
    {
        DayType,
        NightType,
        NeutralType
    }

    // Every AttackUnit that exists, so CombatUtility doesn't have to
    // search the whole scene each time it needs the units.
    private static readonly List<AttackUnit> registry = new List<AttackUnit>();
    public static IReadOnlyList<AttackUnit> Registry => registry;

    private void OnDestroy()
    {
        registry.Remove(this);
    }

    // Killed or switched off in the middle of an attack: the attack can
    // never finish now, and whoever waits for it (the enemy turn) would
    // wait forever.
    private void OnDisable()
    {
        if (attackInProgress)
            ClearPendingAttack();
    }

    private void Awake()
    {
        if (!registry.Contains(this))
            registry.Add(this);

        CacheReferences();

        if (cachedGridManager != null)
        {
            logicalGridPosition =
                unitTilePin != null && unitTilePin.HasTile()
                    ? unitTilePin.GetTile()
                    : cachedGridManager.WorldToGridPosition(transform.position);

            hasLogicalGridPosition = true;
        }

        if (characterData != null)
            Initialize(characterData);
    }

    private void CacheReferences()
    {
        if (healthManager == null)
            healthManager = GetComponent<HealthManager>();

        if (moveBrain == null)
            moveBrain = GetComponent<UnitMoveBrain>();

        if (attackAnimation == null)
            attackAnimation = GetComponent<IAttackAnimation>();

        if (unitTilePin == null)
            unitTilePin = GetComponent<UnitTilePin>();

        if (animationController == null)
            animationController = GetComponent<AnimationController>();

        FindUpgradeableCombatUnit();
        FindUnitData();

        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        if (dayNightManager == null)
            dayNightManager = FindFirstObjectByType<DayNightManager>();

        EnsureGridManager();
        FindAttackAnimatorLayer();
    }

    private void FindUpgradeableCombatUnit()
    {
        if (upgradeableCombatUnit != null)
            return;

        upgradeableCombatUnit = GetComponent<UpgradeableCombatUnit>();

        if (upgradeableCombatUnit == null)
            upgradeableCombatUnit = GetComponentInParent<UpgradeableCombatUnit>();

        if (upgradeableCombatUnit == null)
            upgradeableCombatUnit = GetComponentInChildren<UpgradeableCombatUnit>();
    }

    private UpgradeableCombatUnit GetUpgradeableCombatUnit()
    {
        if (upgradeableCombatUnit == null)
            FindUpgradeableCombatUnit();

        return upgradeableCombatUnit;
    }

    private void FindUnitData()
    {
        if (unitData != null)
            return;

        unitData = GetComponent<UnitData>();

        if (unitData == null)
            unitData = GetComponentInParent<UnitData>();

        if (unitData == null)
            unitData = GetComponentInChildren<UnitData>();
    }

    private void FindAttackAnimatorLayer()
    {
        attackAnimatorLayerIndex = -1;

        if (animationController == null)
            return;

        Animator animator = animationController.GetAnimator();

        if (animator != null)
            attackAnimatorLayerIndex =
                animator.GetLayerIndex(attackAnimatorLayerName);
    }

    private DayNightManager GetDayNightManager()
    {
        if (dayNightManager == null)
            dayNightManager = DayNightManager.Instance;

        if (dayNightManager == null)
            dayNightManager = FindFirstObjectByType<DayNightManager>();

        return dayNightManager;
    }

    public bool IsPlayerLocked()
    {
        return playerLocked;
    }

    public void SetPlayerLocked(bool value)
    {
        playerLocked = value;
    }

    public bool IsIgnoredByEnemies()
    {
        return ignoreByEnemies;
    }

    public void SetIgnoreByEnemies(bool value)
    {
        ignoreByEnemies = value;
    }

    public void Initialize(CharacterSO data)
    {
        if (data == null)
            return;

        characterData = data;
        abilities.Clear();

        List<AbilitySO> characterAbilities = data.GetAbilities();

        if (characterAbilities != null)
        {
            for (int i = 0; i < characterAbilities.Count; i++)
            {
                AbilitySO abilitySO = characterAbilities[i];

                if (abilitySO != null)
                    abilities.Add(new AbilityData(abilitySO));
            }
        }

        FindUnitData();

        if (unitData != null)
            unitData.Initialize(data);

        RegisterWithUpdateManager();
    }

    // For a temporary form (UnitTransformState): uses another
    // CharacterSO and ability list without touching unit data, health
    // or upgrades. Returns the old ability list, cooldowns included, so
    // it can be put back the same way.
    public List<AbilityData> SwapForm(
        CharacterSO form,
        List<AbilityData> formAbilities)
    {
        List<AbilityData> previous = new List<AbilityData>(abilities);

        if (form == null)
            return previous;

        characterData = form;

        abilities.Clear();

        if (formAbilities != null)
            abilities.AddRange(formAbilities);

        return previous;
    }

    // Applies a CharacterSO to the whole unit (abilities, unit data,
    // max health and team), for units created at runtime from a
    // prefab plus a character.
    public static void ApplyCharacter(GameObject unit, CharacterSO character)
    {
        if (unit == null || character == null)
            return;

        UnitData unitData = unit.GetComponent<UnitData>();

        if (unitData == null)
            unitData = unit.AddComponent<UnitData>();

        unitData.Initialize(character);

        AttackUnit attackUnit = unit.GetComponent<AttackUnit>();

        if (attackUnit != null)
            attackUnit.Initialize(character);

        HealthManager health = unit.GetComponent<HealthManager>();

        if (health != null)
            health.Initialize(character);
    }

    private void RegisterWithUpdateManager()
    {
        FindUnitData();

        if (unitData == null)
            return;

        if (updateManager == null)
            updateManager = FindFirstObjectByType<UpdateManager>();

        if (updateManager != null)
            updateManager.SetCurrentUnit(unitData);
    }

    private AbilityData GetAbilityData(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return null;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data != null && data.GetAbilitySO() == abilitySO)
                return data;
        }

        return null;
    }

    public bool HasAbility(AbilitySO abilitySO)
    {
        return GetAbilityData(abilitySO) != null;
    }

    public int GetAbilityCooldown(AbilitySO abilitySO)
    {
        AbilityData data = GetAbilityData(abilitySO);
        return data != null ? data.GetCooldownRemaining() : -1;
    }

    public bool IsAbilityOnCooldown(AbilitySO abilitySO)
    {
        AbilityData data = GetAbilityData(abilitySO);
        return data != null && data.IsOnCooldown();
    }

    public int GetAbilityUsesRemaining(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return -1;

        if (abilitySO.GetUsesPerTurn() <= 0)
            return 0;

        AbilityData data = GetAbilityData(abilitySO);
        return data != null ? data.GetUsesRemaining() : -1;
    }

    public bool HasAbilityUsesRemaining(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return false;

        if (abilitySO.GetUsesPerTurn() <= 0)
            return true;

        AbilityData data = GetAbilityData(abilitySO);
        return data != null && data.GetUsesRemaining() > 0;
    }

    private bool ConsumeAbilityUse(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return false;

        AbilityData data = GetAbilityData(abilitySO);
        return data != null && data.ConsumeUse();
    }

    private bool CanUseAbilityAfterMovement(AbilitySO abilitySO)
    {
        return abilitySO != null &&
               (moveBrain == null ||
                !moveBrain.HasConsumedMovement() ||
                abilitySO.CanAttackWithThisAfterMove());
    }

    public bool IsAbilityReady(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return false;

        AbilityData data = GetAbilityData(abilitySO);

        if (data == null)
            return false;

        if (abilitySO.GetUsesPerTurn() > 0 &&
            data.GetUsesRemaining() <= 0)
            return false;

        return CanUseAbilityAfterMovement(abilitySO);
    }

    public void StartNewRound()
    {
        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data != null)
                data.ReduceCooldown();
        }
    }

    public void SetLogicalGridPosition(Vector2Int position)
    {
        logicalGridPosition = position;
        hasLogicalGridPosition = true;

        if (unitTilePin == null)
            unitTilePin = GetComponent<UnitTilePin>();

        if (unitTilePin != null)
            unitTilePin.SetTile(position);

        EnsureGridManager();
    }

    public Vector2Int GetLogicalGridPosition()
    {
        EnsureGridManager();

        if (unitTilePin != null && unitTilePin.HasTile())
        {
            logicalGridPosition = unitTilePin.GetTile();
            hasLogicalGridPosition = true;
            return logicalGridPosition;
        }

        if (cachedGridManager != null)
        {
            logicalGridPosition =
                cachedGridManager.WorldToGridPosition(transform.position);

            hasLogicalGridPosition = true;
        }

        return logicalGridPosition;
    }

    public bool HasLogicalGridPosition()
    {
        return hasLogicalGridPosition;
    }

    public bool HasMovedThisTurn()
    {
        return moveBrain != null && moveBrain.HasConsumedMovement();
    }

    public void SetHasMovedThisTurn(bool value)
    {
        // Preserved API.
    }

    private void PlayAbilityAttackStart(AbilitySO ability, GameObject target)
    {
        if (ability != null)
            ability.OnAttackStart(gameObject, target);
    }

    private void BeginEnemyAttack(
        AbilitySO ability,
        GameObject target,
        Vector2Int targetTile)
    {
        animationEventAbility = ability;
        animationEventTarget = target;
        animationEventTargetTile = targetTile;

        animationEventFired = false;
        attackInProgress = true;
        waitingForEggLanding = false;
    }

    public bool Attack(GameObject target, AbilitySO selectedAbility)
    {
        if (!CanAttack() || attackInProgress ||
            target == null || selectedAbility == null)
            return false;

        if (!IsAbilityReady(selectedAbility) ||
            !IsValidTarget(target, selectedAbility))
            return false;

        EnsureGridManager();

        if (cachedGridManager == null ||
            !selectedAbility.CanHit(cachedGridManager, gameObject, target))
            return false;

        Team team = GetTeam();

        if (team == Team.Player || team == Team.Ally)
        {
            attackInProgress = true;

            PlayAbilityAttackStart(selectedAbility, target);

            bool success = selectedAbility.Use(gameObject, target);

            if (!success)
            {
                ClearPendingAttack();
                return false;
            }

            CompleteAbilityUse(selectedAbility);

            TriggerAttackVisuals(
                selectedAbility,
                target,
                ResolveUnitTile(target));

            ClearPendingAttack();
            return true;
        }

        BeginEnemyAttack(selectedAbility, target, ResolveUnitTile(target));

        if (useDirectionalEnemyAttackAnimation)
        {
            if (animationController != null)
            {
                PlayAbilityAttackStart(selectedAbility, target);
                PlayEnemyAttackAnimation(target);
            }
            else
                ClearPendingAttack();
        }
        else if (attackAnimation != null)
        {
            PlayAbilityAttackStart(selectedAbility, target);
            attackAnimation.PlayAttackAnimation();
        }
        else
            ClearPendingAttack();

        return attackInProgress;
    }

    public bool PlayerAttack(GameObject target, AbilitySO selectedAbility)
    {
        if (!CombatUtility.IsPlayerTurnInputAllowed(this))
            return false;

        // Co-op: not while the other player's attack plays out.
        if (AttackWindow.BlocksPlayer(ownerPlayer))
            return false;

        AttackWindow.Begin(ownerPlayer);

        bool used = Attack(target, selectedAbility);

        if (!used)
            AttackWindow.Cancel(ownerPlayer);

        return used;
    }

    public bool AttackAtTile(Vector2Int targetTile, AbilitySO selectedAbility)
    {
        // The input lock is for the player's side only. Before, it also
        // refused every enemy, so an enemy could never aim at a tile.
        bool playerSide = GetTeam() == Team.Player || GetTeam() == Team.Ally;

        if ((playerSide && !CombatUtility.IsPlayerTurnInputAllowed(this)) ||
            !CanAttack() || attackInProgress || selectedAbility == null)
            return false;

        if (!IsAbilityReady(selectedAbility))
            return false;

        EnsureGridManager();

        if (cachedGridManager == null ||
            !cachedGridManager.IsInsideGrid(targetTile) ||
            !selectedAbility.CanHitTile(cachedGridManager, gameObject, targetTile) ||
            !CanAttackLockedTile(targetTile))
            return false;

        Team team = GetTeam();

        if (team == Team.Player || team == Team.Ally)
        {
            // Co-op: not while the other player's attack plays out.
            if (AttackWindow.BlocksPlayer(ownerPlayer))
                return false;

            AttackWindow.Begin(ownerPlayer);

            attackInProgress = true;

            PlayAbilityAttackStart(selectedAbility, null);

            bool success = selectedAbility.UseAtTile(
                gameObject,
                cachedGridManager,
                targetTile);

            if (!success)
            {
                AttackWindow.Cancel(ownerPlayer);
                ClearPendingAttack();
                return false;
            }

            CompleteAbilityUse(selectedAbility);
            TriggerAttackVisuals(selectedAbility, null, targetTile);

            ClearPendingAttack();
            return true;
        }

        BeginEnemyAttack(selectedAbility, null, targetTile);

        if (useDirectionalEnemyAttackAnimation && animationController != null)
        {
            PlayAbilityAttackStart(selectedAbility, null);

            Vector2Int attackerTile = ResolveUnitTile(gameObject);

            animationController.PlayEnemyAttack(attackerTile, targetTile);
        }
        else if (attackAnimation != null)
        {
            PlayAbilityAttackStart(selectedAbility, null);
            attackAnimation.PlayAttackAnimation();
        }
        else
            ClearPendingAttack();

        return attackInProgress;
    }

    private bool HasPlayerOnTile(Vector2Int targetTile)
    {
        List<AttackUnit> allUnits = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < allUnits.Count; i++)
        {
            AttackUnit unit = allUnits[i];

            if (unit == null || unit == this ||
                unit.GetTeam() != Team.Player)
                continue;

            if (unit.ResolveUnitTile(unit.gameObject) == targetTile)
                return true;
        }

        return false;
    }

    private bool CanAttackLockedTile(Vector2Int targetTile)
    {
        return !playerLocked || HasPlayerOnTile(targetTile);
    }

    private void CompleteAbilityUse(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return;

        if (abilitySO.GetUsesPerTurn() > 0)
            ConsumeAbilityUse(abilitySO);

        // The ability's own launch sound, if it has one.
        AudioClip launchClip = abilitySO.GetLaunchSFX();

        if (launchClip != null && AudioFXManager.Instance != null)
            AudioFXManager.Instance.Play(launchClip);

        // Screen shake settings come from the activated ability.
        if (abilitySO.ShouldShakeScreen())
        {
            ScreenShaker.ShakeScreen(
                abilitySO.GetScreenShakeIntensity(),
                abilitySO.GetScreenShakeDuration()
            );
        }

        OnAbilityUsed?.Invoke(this, abilitySO);
    }

    public void OnAttackAnimationEvent()
    {
        if (animationEventFired || !attackInProgress)
            return;

        animationEventFired = true;

        AbilitySO ability = animationEventAbility;
        GameObject target = animationEventTarget;
        Vector2Int targetTile = animationEventTargetTile;

        if (ability == null)
        {
            ClearPendingAttack();
            return;
        }

        bool success;

        if (target != null)
        {
            if (!IsValidTarget(target, ability))
            {
                ClearPendingAttack();
                return;
            }

            success = ability.Use(gameObject, target);
        }
        else
        {
            EnsureGridManager();

            if (cachedGridManager == null ||
                !CanAttackLockedTile(targetTile))
            {
                ClearPendingAttack();
                return;
            }

            success = ability.UseAtTile(gameObject, cachedGridManager, targetTile);
        }

        if (!success)
        {
            ClearPendingAttack();
            return;
        }

        // Some abilities (a thrown egg, a slow projectile) end when
        // their own object reports back, not when the animation ends.
        waitingForEggLanding =
            ability != null && ability.FinishesOnExternalSignal;

        CompleteAbilityUse(ability);
        TriggerAttackVisuals(ability, target, targetTile);

        animationEventAbility = null;
        animationEventTarget = null;
        animationEventTargetTile = Vector2Int.zero;
    }

    public void OnAttackAnimationFinished()
    {
        if (!attackInProgress || waitingForEggLanding)
            return;

        ClearPendingAttack();
    }

    public void OnEggLanded()
    {
        if (!attackInProgress || !waitingForEggLanding)
            return;

        waitingForEggLanding = false;
        OnAttackAnimationFinished();
    }

    // Longest an attack may take before it is given up on (a missing
    // animation event, a projectile that never reports back).
    private const float AttackTimeout = 10f;

    public IEnumerator WaitForCurrentAttackFinished()
    {
        float waited = 0f;

        while (attackInProgress)
        {
            waited += Time.unscaledDeltaTime;

            if (waited >= AttackTimeout)
            {
                Debug.LogWarning(
                    $"{name}: attack did not finish in {AttackTimeout} seconds, ending it so the turn can go on.",
                    this);

                ClearPendingAttack();
                yield break;
            }

            yield return null;
        }
    }

    private void TriggerAttackVisuals(
        AbilitySO abilitySO,
        GameObject target,
        Vector2Int targetTile)
    {
        // Reserved for additional attack visual effects.
    }

    public IEnumerator AttackRoutine(GameObject target, AbilitySO selectedAbility)
    {
        if (!Attack(target, selectedAbility))
            yield break;

        yield return StartCoroutine(WaitForCurrentAttackFinished());
    }

    private Vector2Int ResolveUnitTile(GameObject unit)
    {
        if (unit == null)
            return Vector2Int.zero;

        UnitTilePin pin = unit.GetComponent<UnitTilePin>();

        if (pin == null)
            pin = unit.GetComponentInParent<UnitTilePin>();

        if (pin != null && pin.HasTile())
            return pin.GetTile();

        EnsureGridManager();

        return cachedGridManager != null
            ? cachedGridManager.WorldToGridPosition(unit.transform.position)
            : Vector2Int.zero;
    }

    private void PlayEnemyAttackAnimation(GameObject target)
    {
        if (animationController == null || target == null)
            return;

        EnsureGridManager();

        if (cachedGridManager == null)
            return;

        Vector2Int attackerTile = ResolveUnitTile(gameObject);
        Vector2Int targetTile = ResolveUnitTile(target);

        animationController.PlayEnemyAttackDown(attackerTile, targetTile);
    }

    private IEnumerator WaitForEnemyAttackAnimation()
    {
        if (animationController == null)
            yield break;

        Animator animator = animationController.GetAnimator();

        if (animator == null)
            yield break;

        if (attackAnimatorLayerIndex < 0)
            FindAttackAnimatorLayer();

        if (attackAnimatorLayerIndex < 0)
            yield break;

        yield return null;

        const float timeout = 2f;
        float timer = 0f;

        while (timer < timeout)
        {
            AnimatorStateInfo stateInfo =
                animator.GetCurrentAnimatorStateInfo(attackAnimatorLayerIndex);

            if (IsEnemyAttackState(stateInfo))
                break;

            timer += Time.deltaTime;
            yield return null;
        }

        if (timer >= timeout)
            yield break;

        while (true)
        {
            AnimatorStateInfo stateInfo =
                animator.GetCurrentAnimatorStateInfo(attackAnimatorLayerIndex);

            if (!IsEnemyAttackState(stateInfo))
                yield break;

            if (stateInfo.normalizedTime >= 1f &&
                !animator.IsInTransition(attackAnimatorLayerIndex))
                yield break;

            yield return null;
        }
    }

    private bool IsEnemyAttackState(AnimatorStateInfo stateInfo)
    {
        return
            stateInfo.IsName(attackAnimatorLayerName + ".enemyattackdownup") ||
            stateInfo.IsName(attackAnimatorLayerName + ".enemyattackdowndown") ||
            stateInfo.IsName(attackAnimatorLayerName + ".enemyattackdownleft") ||
            stateInfo.IsName(attackAnimatorLayerName + ".enemyattackdownright") ||
            stateInfo.IsName("enemyattackdownup") ||
            stateInfo.IsName("enemyattackdowndown") ||
            stateInfo.IsName("enemyattackdownleft") ||
            stateInfo.IsName("enemyattackdownright");
    }

    public IEnumerator WaitForAttackAnimation()
    {
        Team team = GetTeam();

        if (team == Team.Player || team == Team.Ally)
            yield break;

        if (!useDirectionalEnemyAttackAnimation || animationController == null)
        {
            if (attackAnimation != null)
                yield return StartCoroutine(attackAnimation.WaitForAttackFinished());

            yield break;
        }

        yield return StartCoroutine(WaitForCurrentAttackFinished());
    }

    public bool UsesDirectionalEnemyAttackAnimation()
    {
        return useDirectionalEnemyAttackAnimation && animationController != null;
    }

    private HealthManager GetTargetHealth(GameObject target)
    {
        if (target == null)
            return null;

        HealthManager result = target.GetComponent<HealthManager>();

        if (result == null)
            result = target.GetComponentInParent<HealthManager>();

        if (result == null)
            result = target.GetComponentInChildren<HealthManager>();

        return result;
    }

    public bool IsValidTarget(GameObject target)
    {
        return IsValidTarget(target, null);
    }

    // With an ability, that ability's own rule counts too (an enemy
    // shooting an explosive barrel, which is on its own team).
    public bool IsValidTarget(GameObject target, AbilitySO selectedAbility)
    {
        if (target == null || target == gameObject || healthManager == null)
            return false;

        HealthManager targetHealth = GetTargetHealth(target);

        if (targetHealth == null || targetHealth.IsDead())
            return false;

        Team attackerTeam = healthManager.GetTeam();
        Team targetTeam = targetHealth.GetTeam();

        // Units on the Enemy team cannot target objects marked
        // Ignore By Enemies. This check is intentionally before
        // ability-specific overrides, so the protection is absolute.
        if (attackerTeam == Team.Enemy)
        {
            AttackUnit targetAttackUnit = target.GetComponent<AttackUnit>();

            if (targetAttackUnit == null)
                targetAttackUnit = target.GetComponentInParent<AttackUnit>();

            if (targetAttackUnit == null)
                targetAttackUnit = targetHealth.GetComponent<AttackUnit>();

            if (targetAttackUnit == null)
                targetAttackUnit = targetHealth.GetComponentInParent<AttackUnit>();

            if (targetAttackUnit != null && targetAttackUnit.IsIgnoredByEnemies())
                return false;
        }

        if (playerLocked && targetTeam != Team.Player)
            return false;

        // An ability can have its own targeting rule (charging a
        // friendly turret, healing an ally, ...). It answers here, so
        // this class does not need to know any ability by name.
        if (selectedAbility != null &&
            selectedAbility.TryOverrideTargetValidity(
                this,
                target,
                attackerTeam,
                targetTeam,
                out bool abilityAllowsTarget))
        {
            return abilityAllowsTarget;
        }

        // Player and Ally are one side: the turret must never shoot the
        // beacon (Ally) just because it is a different team.
        return !IsSameSide(attackerTeam, targetTeam);
    }

    private static bool IsPlayerSide(Team team) =>
        team == Team.Player || team == Team.Ally;

    private static bool IsSameSide(Team a, Team b) =>
        a == b || (IsPlayerSide(a) && IsPlayerSide(b));

    public bool CanAttack()
    {
        if (healthManager == null || healthManager.IsDead() || attackInProgress)
            return false;

        if (StatusEffectManager.PreventsActing(this))
            return false;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data != null && data.GetAbilitySO() != null)
                return true;
        }

        return false;
    }

    public bool IsDead()
    {
        return healthManager == null || healthManager.IsDead();
    }

    public GridManager GetGridManager()
    {
        EnsureGridManager();
        return cachedGridManager;
    }

    private void EnsureGridManager()
    {
        if (cachedGridManager == null)
            cachedGridManager = FindFirstObjectByType<GridManager>();
    }

    [ContextMenu("Snap To Grid")]
    public void SnapToGrid()
    {
        EnsureGridManager();

        if (cachedGridManager == null)
            return;

        Vector2Int gridPosition = GetLogicalGridPosition();

        if (!cachedGridManager.IsInsideGrid(gridPosition))
            return;

        transform.position = cachedGridManager.GridToWorldPosition(gridPosition);
    }

    public Vector2Int GetCurrentGridPosition()
    {
        return GetLogicalGridPosition();
    }

    public Vector2Int GetWorldDetectedGridPosition()
    {
        EnsureGridManager();

        return cachedGridManager != null
            ? cachedGridManager.WorldToGridPosition(transform.position)
            : Vector2Int.zero;
    }

    public int GetAttackRange()
    {
        int maxRange = 0;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data == null)
                continue;

            AbilitySO ability = data.GetAbilitySO();

            if (ability == null || !IsAbilityReady(ability))
                continue;

            maxRange = Mathf.Max(maxRange, GetEffectiveRange(ability));
        }

        return maxRange;
    }

    public int GetMaximumAttackRange()
    {
        int maxRange = 0;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data == null)
                continue;

            AbilitySO ability = data.GetAbilitySO();

            if (ability != null)
                maxRange = Mathf.Max(maxRange, GetEffectiveRange(ability));
        }

        return maxRange;
    }

    public int GetEffectiveDamage(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return 0;

        int damage = abilitySO.GetDamage();

        UpgradeableCombatUnit upgradeable = GetUpgradeableCombatUnit();

        if (upgradeable != null)
            damage += upgradeable.GetBonusDamage();

        damage += GetDayNightDamageBonus();

        // Rings, artifacts and status effects.
        damage += Mathf.RoundToInt(GetStat(StatKeys.Damage, abilitySO));

        return Mathf.Max(0, damage);
    }

    public int GetEffectiveRange(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return 0;

        int range = abilitySO.GetRange();

        UpgradeableCombatUnit upgradeable = GetUpgradeableCombatUnit();

        if (upgradeable != null)
            range += upgradeable.GetBonusRange();

        // Rings, artifacts and status effects.
        range += Mathf.RoundToInt(GetStat(StatKeys.Range, abilitySO));

        return Mathf.Max(1, range);
    }

    private int GetDayNightDamageBonus()
    {
        if (dayNightType == DayNightType.NeutralType)
            return 0;

        DayNightManager manager = GetDayNightManager();

        if (manager == null)
            return 0;

        if (manager.IsDay())
            return dayNightType == DayNightType.DayType ? dayDamageBonus : 0;

        return dayNightType == DayNightType.NightType ? nightDamageBonus : 0;
    }

    private int GetDayNightMoveRangeBonus()
    {
        if (dayNightType == DayNightType.NeutralType)
            return 0;

        DayNightManager manager = GetDayNightManager();

        if (manager == null)
            return 0;

        if (manager.IsDay())
            return dayNightType == DayNightType.DayType ? dayMoveRangeBonus : 0;

        return dayNightType == DayNightType.NightType ? nightMoveRangeBonus : 0;
    }

    public int GetEffectiveMoveRange()
    {
        if (characterData == null)
            return 0;

        int baseRange = Mathf.Max(0, characterData.moveRange);
        int statBonus = Mathf.RoundToInt(GetStat(StatKeys.MoveRange));

        int range = Mathf.Max(
            0,
            baseRange + GetDayNightMoveRangeBonus() + statBonus);

        // Crippled and the like: a share of the steps, rounded down,
        // but a unit that could move keeps at least one step.
        float multiplier = StatusEffectManager.GetMoveRangeMultiplier(this);

        if (range > 0 && multiplier < 1f)
            range = Mathf.Max(1, Mathf.FloorToInt(range * multiplier));

        return range;
    }

    public DayNightType GetDayNightType()
    {
        return dayNightType;
    }

    public int GetCurrentDayNightDamageBonus()
    {
        return GetDayNightDamageBonus();
    }

    public int GetCurrentDayNightMoveRangeBonus()
    {
        return GetDayNightMoveRangeBonus();
    }

    // The bonus this unit gets in its own time of day (day for a
    // DayType unit, night for a NightType unit), whether or not it
    // is that time right now. False for neutral units.
    public bool TryGetDayNightBonus(
        out bool isDayBonus,
        out int damageBonus,
        out int moveBonus)
    {
        isDayBonus = dayNightType == DayNightType.DayType;
        damageBonus = 0;
        moveBonus = 0;

        if (dayNightType == DayNightType.NeutralType)
            return false;

        damageBonus = isDayBonus ? dayDamageBonus : nightDamageBonus;
        moveBonus = isDayBonus ? dayMoveRangeBonus : nightMoveRangeBonus;

        return damageBonus != 0 || moveBonus != 0;
    }

    // True when it is this unit's time of day right now.
    public bool IsDayNightBonusActive()
    {
        if (dayNightType == DayNightType.NeutralType)
            return false;

        DayNightManager manager = GetDayNightManager();

        if (manager == null)
            return false;

        return dayNightType == DayNightType.DayType
            ? manager.IsDay()
            : manager.IsNight();
    }

    public List<AbilityData> GetRuntimeAbilities()
    {
        return abilities;
    }

    public List<AbilitySO> GetAbilities()
    {
        List<AbilitySO> result = new List<AbilitySO>(abilities.Count);

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilityData data = abilities[i];

            if (data == null)
                continue;

            AbilitySO ability = data.GetAbilitySO();

            if (ability != null)
                result.Add(ability);
        }

        return result;
    }

    public int GetAbilityCount()
    {
        return abilities.Count;
    }

    public void AddAbility(AbilitySO abilitySO)
    {
        if (abilitySO == null || HasAbility(abilitySO))
            return;

        abilities.Add(new AbilityData(abilitySO));
    }

    public void RemoveAbility(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return;

        AbilityData data = GetAbilityData(abilitySO);

        if (data != null)
            abilities.Remove(data);
    }

    public Team GetTeam()
    {
        return healthManager == null ? Team.Ally : healthManager.GetTeam();
    }

    // The side the unit really belongs to, also while it is brain
    // controlled. See HealthManager.GetHomeTeam.
    public Team GetHomeTeam()
    {
        if (healthManager == null)
            healthManager = GetComponent<HealthManager>();

        return healthManager == null
            ? Team.Ally
            : healthManager.GetHomeTeam();
    }

    public HealthManager GetHealthManager()
    {
        return healthManager;
    }

    public CharacterSO GetCharacterData()
    {
        return characterData;
    }

    public UnitData GetUnitData()
    {
        FindUnitData();
        return unitData;
    }

    // Set by StatusEffectManager the first time this unit receives a
    // status effect. Null for units that never had one.
    public StatusEffectManager StatusEffects { get; set; }

    // The bonus this unit currently has for a stat, from upgrades,
    // artifacts and status effects. Stat names are plain strings, see
    // StatKeys. Pass an ability to include bonuses for that ability only.
    // Local co-op: which player owns this unit (0 = player 1). Set when
    // the unit is placed from a card; summons take their maker's. Enemies
    // leave it at 0, it means nothing for them.
    private int ownerPlayer;

    public int GetOwnerPlayer() => ownerPlayer;

    public void SetOwnerPlayer(int player)
    {
        ownerPlayer = Mathf.Clamp(player, 0, UpdateManager.MaxPlayers - 1);
    }

    public float GetStat(string stat, AbilitySO ability = null)
    {
        FindUnitData();

        if (unitData != null)
            return unitData.GetStat(stat, ability);

        float total =
            StatusEffectManager.GetStatBonus(this, stat, ability) +
            GetStatSourceBonus(stat, ability);

        if (UpdateManager.Instance != null && characterData != null)
        {
            total += UpdateManager.Instance.GetStatUpgradeBonus(
                characterData,
                stat,
                ability,
                ownerPlayer);
        }

        return total;
    }

    // Components on this unit that add to their stats while some state
    // of their own is active (see IStatBonusSource).
    private IStatBonusSource[] statBonusSources;

    public float GetStatSourceBonus(string stat, AbilitySO ability = null)
    {
        if (statBonusSources == null)
        {
            statBonusSources =
                GetComponentsInChildren<IStatBonusSource>(true);
        }

        float total = 0f;

        for (int i = 0; i < statBonusSources.Length; i++)
        {
            IStatBonusSource source = statBonusSources[i];

            // Skip components that were destroyed in the meantime.
            if (source is UnityEngine.Object component && component == null)
                continue;

            total += source.GetStatBonus(stat, ability);
        }

        return total;
    }

    // Call after adding or removing an IStatBonusSource at runtime.
    public void RefreshStatBonusSources()
    {
        statBonusSources = null;
    }

    public UpgradeableCombatUnit GetUpgradeableCombatUnitReference()
    {
        return GetUpgradeableCombatUnit();
    }

    public bool IsAttackInProgress()
    {
        return attackInProgress;
    }

    private void ClearPendingAttack()
    {
        animationEventAbility = null;
        animationEventTarget = null;
        animationEventTargetTile = Vector2Int.zero;

        animationEventFired = false;
        waitingForEggLanding = false;
        attackInProgress = false;
    }

    public bool AddAbilityUse(AbilitySO abilitySO)
    {
        if (abilitySO == null)
            return false;

        AbilityData data = GetAbilityData(abilitySO);

        if (data == null)
            return false;

        data.AddUse();
        return true;
    }

    public bool CountsTowardVictory()
    {
        return countsTowardVictory;
    }
}