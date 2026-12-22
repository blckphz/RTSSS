using UnityEngine;

public class trapbehav : MonoBehaviour
{
    private GameObject owner;
    private AbilitySO ability;

    private Vector2Int gridPosition;

    private int damage;

    private bool destroyAfterTrigger;

    private bool initialized;
    private bool triggered;

    private void Awake()
    {
        SetupTriggerCollider();

        // Cleared with the board when the level ends.
        EncounterLeftovers.Register(gameObject);
    }

    private void OnDestroy()
    {
        EncounterLeftovers.Unregister(gameObject);
        allTraps.Remove(this);
    }

    // Every placed trap, oldest first. Used for the trap limit.
    private static readonly System.Collections.Generic.List<trapbehav> allTraps =
        new System.Collections.Generic.List<trapbehav>();

    // A trap that already caught something no longer counts.
    private bool IsArmedTrapOf(GameObject user)
    {
        return this != null &&
               initialized &&
               !triggered &&
               owner == user;
    }

    public static int CountArmedTraps(GameObject user)
    {
        int count = 0;

        for (int i = allTraps.Count - 1; i >= 0; i--)
        {
            if (allTraps[i] == null)
            {
                allTraps.RemoveAt(i);
                continue;
            }

            if (allTraps[i].IsArmedTrapOf(user))
                count++;
        }

        return count;
    }

    public static bool RemoveOldestArmedTrap(GameObject user)
    {
        for (int i = 0; i < allTraps.Count; i++)
        {
            trapbehav trap = allTraps[i];

            if (trap == null || !trap.IsArmedTrapOf(user))
                continue;

            allTraps.RemoveAt(i);
            Destroy(trap.gameObject);
            return true;
        }

        return false;
    }

    private void SetupTriggerCollider()
    {
        BoxCollider2D trigger =
            GetComponent<BoxCollider2D>();

        if (trigger == null)
        {
            trigger =
                gameObject.AddComponent<BoxCollider2D>();
        }

        trigger.isTrigger = true;
    }

    public void Initialize(
        GameObject owner,
        AbilitySO ability,
        Vector2Int gridPosition,
        int damage,
        bool destroyAfterTrigger
    )
    {
        this.owner =
            owner;

        this.ability =
            ability;

        this.gridPosition =
            gridPosition;

        this.damage =
            Mathf.Max(0, damage);

        this.destroyAfterTrigger =
            destroyAfterTrigger;

        initialized = true;
        triggered = false;

        allTraps.Remove(this);
        allTraps.Add(this);

        SetupTriggerCollider();
    }

    private void OnTriggerEnter2D(
        Collider2D other
    )
    {
        if (other == null)
        {
            return;
        }

        AttackUnit targetUnit =
            other.GetComponentInParent<AttackUnit>();

        GameObject target =
            targetUnit != null
                ? targetUnit.gameObject
                : other.gameObject;

        TryTrigger(target);
    }

    public bool TryTrigger(
        GameObject target
    )
    {
        if (!initialized)
        {
            return false;
        }

        if (triggered)
        {
            return false;
        }

        if (target == null)
        {
            return false;
        }

        if (target == owner)
        {
            return false;
        }

        if (!target.activeInHierarchy)
        {
            return false;
        }

        AttackUnit targetUnit =
            target.GetComponent<AttackUnit>();

        if (targetUnit == null)
        {
            targetUnit =
                target.GetComponentInParent<AttackUnit>();
        }

        if (targetUnit == null)
        {
            return false;
        }

        HealthManager health =
            target.GetComponent<HealthManager>();

        if (health == null)
        {
            health =
                target.GetComponentInParent<HealthManager>();
        }

        if (health == null)
        {
            return false;
        }

        if (health.IsDead())
        {
            return false;
        }

        if (!CanDamage(targetUnit.gameObject))
        {
            return false;
        }

        Trigger(targetUnit.gameObject);

        return true;
    }

    private bool CanDamage(
        GameObject target
    )
    {
        if (
            owner == null ||
            target == null
        )
        {
            return false;
        }

        AttackUnit ownerUnit =
            owner.GetComponent<AttackUnit>();

        AttackUnit targetUnit =
            target.GetComponent<AttackUnit>();

        // Anyone not on the owner's team springs the trap. Before, the
        // ability's Target Type decided alone, and the Huntress trap is
        // set to "Neutral", so enemies walked over it without a thing
        // happening.
        if (ownerUnit != null &&
            targetUnit != null &&
            ownerUnit.GetTeam() != targetUnit.GetTeam())
        {
            return true;
        }

        if (ability != null)
        {
            return ability.CanTargetObject(
                owner,
                target
            );
        }

        return false;
    }

    // True when an armed trap already sits on this tile.
    public static bool HasArmedTrapAt(Vector2Int tile)
    {
        for (int i = 0; i < allTraps.Count; i++)
        {
            trapbehav trap = allTraps[i];

            if (trap != null &&
                trap.initialized &&
                !trap.triggered &&
                trap.gridPosition == tile)
            {
                return true;
            }
        }

        return false;
    }

    private void Trigger(
        GameObject target
    )
    {
        if (triggered)
        {
            return;
        }

        triggered = true;

        UnitMoveBrain moveBrain =
            target.GetComponent<UnitMoveBrain>();

        if (moveBrain == null)
        {
            moveBrain =
                target.GetComponentInParent<UnitMoveBrain>();
        }

        if (moveBrain != null)
        {
            moveBrain.StopMovement();
        }

        HealthManager health =
            target.GetComponent<HealthManager>();

        if (health == null)
        {
            health =
                target.GetComponentInParent<HealthManager>();
        }

        AbilitySO.DamageType damageType =
            ability != null
                ? ability.GetDamageType()
                : AbilitySO.DamageType.Special;

        AbilitySO.AttackType? attackType =
            ability != null
                ? ability.GetAttackType()
                : (AbilitySO.AttackType?)null;

        health.TakeDamage(
            damage,
            damageType,
            attackType,
            owner
        );

        if (destroyAfterTrigger)
        {
            Destroy(gameObject);
        }
    }

    public Vector2Int GetGridPosition()
    {
        return gridPosition;
    }

    public GameObject GetOwner()
    {
        return owner;
    }

    public AbilitySO GetAbility()
    {
        return ability;
    }

    public bool HasTriggered()
    {
        return triggered;
    }
}