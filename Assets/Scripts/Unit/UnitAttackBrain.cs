using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UnitAttackBrain : MonoBehaviour
{
    [Header("References")]
    [SerializeField]
    private AttackUnit attackUnit;

    [SerializeField]
    private AnimationController animationController;

    private void Awake()
    {
        if (attackUnit == null)
            attackUnit = GetComponent<AttackUnit>();

        if (animationController == null)
            animationController = GetComponent<AnimationController>();
    }

    public string GetPrimaryAbilityName()
    {
        if (attackUnit == null)
            return "Basic Attack";

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability != null &&
                attackUnit.IsAbilityReady(ability))
            {
                return ability.GetAbilityName();
            }
        }

        if (abilities.Count > 0 && abilities[0] != null)
            return abilities[0].GetAbilityName();

        return "Basic Attack";
    }

    public int GetPrimaryAbilityRange()
    {
        if (attackUnit == null)
            return 0;

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability != null &&
                attackUnit.IsAbilityReady(ability))
            {
                return attackUnit.GetEffectiveRange(ability);
            }
        }

        return attackUnit.GetMaximumAttackRange();
    }

    public bool CanAttackTarget(GameObject target)
    {
        if (attackUnit == null ||
            attackUnit.IsDead() ||
            !attackUnit.CanAttack() ||
            !attackUnit.IsValidTarget(target))
        {
            return false;
        }

        AttackUnit targetUnit =
            target.GetComponentInParent<AttackUnit>();

        if (targetUnit == null)
            return false;

        // Hidden units (bush, stealth effects) cannot be targeted.
        if (Stealth.IsHiddenFrom(attackUnit, targetUnit))
            return false;

        AbilitySO best = GetBestAbilityForTarget(target);

        return best != null;
    }

    public bool Attack(GameObject target)
    {
        if (attackUnit == null ||
            !CanAttackTarget(target))
        {
            return false;
        }

        AbilitySO ability = GetBestAbilityForTarget(target);

        if (ability == null)
            return false;

        return attackUnit.Attack(target, ability);
    }

    public bool UsePrimaryAbility(GameObject target)
    {
        return Attack(target);
    }

    public bool UseAbilityAtTile(
        AbilitySO ability,
        Vector2Int targetTile)
    {
        if (attackUnit == null ||
            ability == null ||
            attackUnit.IsDead())
        {
            return false;
        }

        GridManager gridManager = attackUnit.GetGridManager();

        if (gridManager == null)
            return false;

        if (!gridManager.IsInsideGrid(targetTile))
            return false;

        if (!attackUnit.IsAbilityReady(ability))
            return false;

        if (!ability.CanHitTile(
                gridManager,
                gameObject,
                targetTile))
        {
            return false;
        }

        // GetUnitAt knows big units: aiming at any tile of a 3x3 boss
        // hits the boss (before, only its centre tile counted and the
        // rest was treated as an empty tile).
        GameObject target = null;
        GameObject occupant = gridManager.GetUnitAt(targetTile);

        if (occupant != null)
        {
            AttackUnit occupantUnit = occupant.GetComponentInParent<AttackUnit>();

            if (occupantUnit != null &&
                occupantUnit != attackUnit &&
                CombatUtility.IsAlive(occupantUnit))
            {
                target = occupantUnit.gameObject;
            }
        }

        if (target != null)
        {
            if (!attackUnit.IsValidTarget(target, ability))
                return false;

            AttackUnit targetUnit =
                target.GetComponentInParent<AttackUnit>();

            if (Stealth.IsHiddenFrom(attackUnit, targetUnit))
                return false;

            return attackUnit.Attack(target, ability);
        }

        // Player-locked units cannot attack empty tiles.
        if (attackUnit.IsPlayerLocked())
            return false;

        return attackUnit.AttackAtTile(targetTile, ability);
    }

    private Vector2Int GetUnitTile(
        GridManager gridManager,
        GameObject unit)
    {
        if (unit == null)
            return Vector2Int.zero;

        UnitTilePin pin = unit.GetComponent<UnitTilePin>();

        if (pin != null && pin.HasTile())
            return pin.GetTile();

        return gridManager.WorldToGridPosition(
            unit.transform.position);
    }

    public AbilitySO GetBestAbilityForTarget(GameObject target)
    {
        if (attackUnit == null ||
            !attackUnit.IsValidTarget(target))
        {
            return null;
        }

        AttackUnit targetUnit =
            target.GetComponentInParent<AttackUnit>();

        if (targetUnit == null)
            return null;

        // Hidden units (bush, stealth effects) cannot be targeted.
        if (Stealth.IsHiddenFrom(attackUnit, targetUnit))
            return null;

        GridManager gridManager = attackUnit.GetGridManager();

        if (gridManager == null)
            return null;

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        AbilitySO bestAbility = null;

        int bestDamage = int.MinValue;
        int bestRange = int.MinValue;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null)
                continue;

            if (!attackUnit.IsAbilityReady(ability))
                continue;

            if (!ability.CanHit(
                    gridManager,
                    gameObject,
                    target))
            {
                continue;
            }

            int damage = attackUnit.GetEffectiveDamage(ability);
            int range = attackUnit.GetEffectiveRange(ability);

            if (bestAbility == null ||
                damage > bestDamage ||
                (damage == bestDamage && range > bestRange))
            {
                bestAbility = ability;
                bestDamage = damage;
                bestRange = range;
            }
        }

        return bestAbility;
    }

    public GameObject FindTargetForAbility(AbilitySO ability)
    {
        if (attackUnit == null ||
            ability == null ||
            !attackUnit.IsAbilityReady(ability))
        {
            return null;
        }

        GridManager gridManager = attackUnit.GetGridManager();

        if (gridManager == null)
            return null;

        List<AttackUnit> allUnits =
            CombatUtility.GetAllAliveUnits();

        GameObject bestTarget = null;
        int bestDistance = int.MaxValue;

        // Smart enemies: a barrel whose blast hits the player side is
        // shot before anyone else (the best one if there are several).
        GameObject bestBarrel = null;
        int bestBarrelScore = 0;

        bool isEnemy = attackUnit.GetTeam() == Team.Enemy;

        Vector2Int myPosition =
            GetUnitTile(gridManager, gameObject);

        for (int i = 0; i < allUnits.Count; i++)
        {
            AttackUnit otherUnit = allUnits[i];

            if (otherUnit == null || otherUnit == attackUnit)
                continue;

            GameObject target = otherUnit.gameObject;

            ExplosiveBarrel barrel = otherUnit.GetComponent<ExplosiveBarrel>();

            // Enemies never shoot a barrel just because it is close:
            // only on purpose, with a barrel-shooting ability.
            if (barrel != null && isEnemy)
            {
                // With the ability: barrels are on the enemy team, so only
                // the ability's barrel rule makes them a valid target.
                if (!ability.AIShootsExplosiveBarrels ||
                    !attackUnit.IsValidTarget(target, ability) ||
                    !ability.CanHit(gridManager, gameObject, target))
                {
                    continue;
                }

                int score = BarrelTactics.ScoreBarrel(attackUnit, barrel, gridManager);

                if (score > bestBarrelScore)
                {
                    bestBarrelScore = score;
                    bestBarrel = target;
                }

                continue;
            }

            // Includes playerLocked restriction.
            if (!attackUnit.IsValidTarget(target))
                continue;

            // Hidden units (bush, stealth effects) cannot be targeted.
            if (Stealth.IsHiddenFrom(attackUnit, otherUnit))
                continue;

            if (!ability.CanHit(
                    gridManager,
                    gameObject,
                    target))
            {
                continue;
            }

            Vector2Int targetPosition =
                GetUnitTile(gridManager, target);

            int distance = gridManager.GetDistance(
                myPosition,
                targetPosition);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = target;
            }
        }

        if (bestBarrel != null)
            return bestBarrel;

        return bestTarget;
    }

    public int UseAllAvailableAbilities()
    {
        if (attackUnit == null ||
            !attackUnit.CanAttack())
        {
            return 0;
        }

        GameObject target;

        AbilitySO ability = FindBestAvailableAbility(out target);

        if (ability == null || target == null)
            return 0;

        bool success = attackUnit.Attack(target, ability);

        return success ? 1 : 0;
    }

    public IEnumerator UseAllAvailableAbilitiesCoroutine()
    {
        if (attackUnit == null ||
            attackUnit.IsDead() ||
            !attackUnit.CanAttack())
        {
            SetAttackSequenceActive(false);
            yield break;
        }

        SetAttackSequenceActive(true);

        while (!attackUnit.IsDead())
        {
            GameObject target;

            AbilitySO ability =
                FindBestAvailableAbility(out target);

            if (ability == null || target == null)
                break;

            int usesBefore = attackUnit.GetAbilityUsesRemaining(ability);

            bool success = attackUnit.Attack(target, ability);

            if (!success)
                break;

            yield return StartCoroutine(
                attackUnit.WaitForAttackAnimation());

            // Safety: when the hit did not go through (the target moved
            // or died mid-swing), no use was spent and the same attack
            // would be picked again forever. Unlimited abilities are
            // used once per turn.
            bool stop =
                ability.GetUsesPerTurn() <= 0 ||
                attackUnit.GetAbilityUsesRemaining(ability) >= usesBefore;

            float useDuration = ability.GetUseDuration();

            if (useDuration > 0f)
                yield return new WaitForSeconds(useDuration);
            else
                yield return null;

            if (stop)
                break;
        }

        SetAttackSequenceActive(false);
    }

    private void SetAttackSequenceActive(bool active)
    {
        if (animationController == null)
            return;

        animationController.SetAttackSequenceActive(active);
    }

    private AbilitySO FindBestAvailableAbility(
        out GameObject bestTarget)
    {
        bestTarget = null;

        if (attackUnit == null)
            return null;

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        AbilitySO bestAbility = null;

        int bestDamage = int.MinValue;
        int bestRange = int.MinValue;

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null)
                continue;

            if (!attackUnit.IsAbilityReady(ability))
                continue;

            GameObject target = FindTargetForAbility(ability);

            if (target == null)
                continue;

            int damage = attackUnit.GetEffectiveDamage(ability);
            int range = attackUnit.GetEffectiveRange(ability);

            if (bestAbility == null ||
                damage > bestDamage ||
                (damage == bestDamage && range > bestRange))
            {
                bestAbility = ability;
                bestTarget = target;
                bestDamage = damage;
                bestRange = range;
            }
        }

        return bestAbility;
    }

    // Read only: the attack this unit would make right now from where it
    // stands, without making it. Used by the enemy intent icons.
    public AbilitySO PeekBestAttack(out GameObject target)
    {
        target = null;

        if (attackUnit == null ||
            attackUnit.IsDead() ||
            !attackUnit.CanAttack())
        {
            return null;
        }

        return FindBestAvailableAbility(out target);
    }
    public bool HasAbilityUsableAfterMovement()
    {
        if (attackUnit == null ||
            attackUnit.IsDead() ||
            !attackUnit.CanAttack())
        {
            return false;
        }

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null ||
                !attackUnit.IsAbilityReady(ability))
            {
                continue;
            }

            if (!ability.CanAttackWithThisAfterMove())
                continue;

            GameObject target = FindTargetForAbility(ability);

            if (target != null)
                return true;
        }

        return false;
    }

    public bool TryAttackAnyTargetInAbilityRange()
    {
        return UseAllAvailableAbilities() > 0;
    }

    public bool AttackAnyTargetInAbilityRange()
    {
        return TryAttackAnyTargetInAbilityRange();
    }

    public bool HasAnyTargetInAbilityRange()
    {
        if (attackUnit == null ||
            !attackUnit.CanAttack())
        {
            return false;
        }

        List<AbilitySO> abilities = attackUnit.GetAbilities();

        for (int i = 0; i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null ||
                !attackUnit.IsAbilityReady(ability))
            {
                continue;
            }

            GameObject target = FindTargetForAbility(ability);

            if (target != null)
                return true;
        }

        return false;
    }

    public int GetMaximumAttackRange()
    {
        if (attackUnit == null)
            return 0;

        return attackUnit.GetMaximumAttackRange();
    }

    public AttackUnit GetAttackUnit()
    {
        return attackUnit;
    }
}
