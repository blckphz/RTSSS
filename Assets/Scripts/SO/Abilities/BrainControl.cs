using UnityEngine;

// Takes over an enemy for a few rounds.
//
// While controlled, the unit is on the caster's side: the player can
// select it, move it and use its abilities, it does not take an enemy
// turn, and the other enemies treat it as a target. When the control
// runs out it goes back to its own team.
//
// For winning the fight the unit still counts as an enemy, so brain
// control can never finish an encounter on its own.
[CreateAssetMenu(
    fileName = "BrainControl",
    menuName = "Combat/Abilities/Brain Control"
)]
public class BrainControl : AbilitySO
{
    [Header("Brain Control")]

    [Tooltip(
        "How many rounds the target fights for the caster. " +
        "1 = until the end of the round it was cast in.")]
    [SerializeField, Min(1)]
    private int controlRounds = 2;

    [Tooltip("Bosses (Is Boss on UnitData) can only be controlled when ticked.")]
    [SerializeField]
    private bool canControlBosses = false;

    [Tooltip(
        "Only units at or below this percent of their max health can " +
        "be controlled. 100 = any health.")]
    [SerializeField, Range(1f, 100f)]
    private float maxTargetHealthPercent = 100f;

    [Tooltip(
        "End the control at the end of the round when the controlled " +
        "unit is the last enemy left, so the fight cannot stall.")]
    [SerializeField]
    private bool releaseWhenLastEnemy = true;

    [Header("Controlled Indicator")]

    [Tooltip("Optional. Shown on the target for as long as it is controlled.")]
    [SerializeField]
    private GameObject controlledIndicatorPrefab;

    [SerializeField]
    private Vector3 indicatorOffset = new Vector3(0f, 1f, 0f);

    // ============================================================
    // DURATION
    // ============================================================

    // The base value plus the user's "control_rounds" stat, so a ring
    // can make the control last longer.
    public int GetEffectiveControlRounds(GameObject user)
    {
        int bonus = Mathf.RoundToInt(
            GetUserStat(user, StatKeys.ControlRounds));

        return Mathf.Max(1, controlRounds + bonus);
    }

    // ============================================================
    // WHO CAN BE CONTROLLED
    // ============================================================

    public bool CanControl(GameObject target)
    {
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (targetUnit == null || targetUnit.IsDead())
            return false;

        HealthManager health = targetUnit.GetHealthManager();

        if (health == null)
            return false;

        // Never the hero: the fight is lost without one.
        if (health.IsPlayerCharacter())
            return false;

        // Already under someone's control.
        if (health.HasTemporaryTeam())
            return false;

        // Units that never act (eggs, totems) have nothing to control.
        if (targetUnit.GetComponent<ISkipsEnemyTurn>() != null)
            return false;

        if (!canControlBosses)
        {
            UnitData targetData =
                FindComponent<UnitData>(targetUnit.gameObject);

            if (targetData != null && targetData.IsBoss())
                return false;
        }

        if (maxTargetHealthPercent < 100f)
        {
            int maxHealth = Mathf.Max(1, health.GetMaxHealth());

            float healthPercent =
                health.GetHealth() * 100f / maxHealth;

            if (healthPercent > maxTargetHealthPercent)
                return false;
        }

        return true;
    }

    public override bool CanTargetObject(GameObject user, GameObject target)
    {
        return base.CanTargetObject(user, target) && CanControl(target);
    }

    public override bool CanHit(
        GridManager gridManager,
        GameObject user,
        GameObject target)
    {
        return CanTargetObject(user, target) &&
               base.CanHit(gridManager, user, target);
    }

    // ============================================================
    // USE
    // ============================================================

    public override bool Use(GameObject user, GameObject target)
    {
        if (!base.Use(user, target))
            return false;

        if (!CanTargetObject(user, target))
            return false;

        AttackUnit userUnit = FindComponent<AttackUnit>(user);
        AttackUnit targetUnit = FindComponent<AttackUnit>(target);

        if (userUnit == null || targetUnit == null)
            return false;

        // The target joins the caster's side. For the player that is
        // "Ally": controllable, but not the hero.
        bool casterIsEnemy = userUnit.GetTeam() == Team.Enemy;

        Team controllingTeam = casterIsEnemy
            ? Team.Enemy
            : Team.Player;

        BrainControlled control = BrainControlled.Apply(
            targetUnit,
            controllingTeam,
            GetEffectiveControlRounds(user),
            releaseWhenLastEnemy,
            casterIsEnemy);

        if (control == null)
            return false;

        if (controlledIndicatorPrefab != null)
        {
            GameObject indicator = Instantiate(
                controlledIndicatorPrefab,
                targetUnit.transform.position + indicatorOffset,
                Quaternion.identity,
                targetUnit.transform);

            control.SetIndicator(indicator);
        }

        return true;
    }

    // ============================================================
    // ABILITY HOOKS
    // ============================================================

    // Units that cannot be controlled are not valid targets at all.
    // Everything else follows the normal rule.
    public override bool TryOverrideTargetValidity(
        AttackUnit user,
        GameObject target,
        Team userTeam,
        Team targetTeam,
        out bool isValid)
    {
        isValid = false;

        return !CanControl(target);
    }

    public override bool TryGetCustomStatLine(AttackUnit user, out string line)
    {
        GameObject userObject = user != null ? user.gameObject : null;

        int rounds = GetEffectiveControlRounds(userObject);

        line =
            $"Range: {GetEffectiveRange(userObject)} | " +
            $"Control: {rounds} {(rounds == 1 ? "round" : "rounds")}";

        return true;
    }

    public override void AppendTooltipLines(
        System.Text.StringBuilder builder,
        AttackUnit user)
    {
        if (!canControlBosses)
            builder.AppendLine("Does not work on bosses");

        if (maxTargetHealthPercent < 100f)
        {
            builder.AppendLine(
                $"Target must be at {maxTargetHealthPercent:0}% health or less");
        }
    }
}
