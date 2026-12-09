using System.Collections.Generic;
using UnityEngine;

// Sits on a unit for as long as it is brain controlled.
//
// It is added by the BrainControl ability, counts the rounds down and
// gives the unit back to its own team when they run out. You never put
// it on a prefab yourself.
public class BrainControlled : MonoBehaviour,
    IRoundEndListener,
    IconditionsPuller
{
    private HealthManager health;
    private int roundsLeft;
    private bool releaseWhenLastEnemy;
    private bool skipNextRoundEnd;
    private bool released;
    private GameObject indicator;

    public int RoundsLeft => roundsLeft;

    // ============================================================
    // APPLY
    // ============================================================

    // appliedDuringEnemyTurn: the round that is ending right now does
    // not count, otherwise an enemy's control would lose a round at once.
    public static BrainControlled Apply(
        AttackUnit target,
        Team controllingTeam,
        int rounds,
        bool releaseWhenLastEnemy,
        bool appliedDuringEnemyTurn)
    {
        if (target == null)
            return null;

        HealthManager targetHealth = target.GetHealthManager();

        if (targetHealth == null)
            return null;

        BrainControlled control =
            target.GetComponent<BrainControlled>();

        if (control == null)
            control = target.gameObject.AddComponent<BrainControlled>();

        control.health = targetHealth;
        control.roundsLeft = Mathf.Max(1, rounds);
        control.releaseWhenLastEnemy = releaseWhenLastEnemy;
        control.skipNextRoundEnd = appliedDuringEnemyTurn;
        control.released = false;

        targetHealth.SetTemporaryTeam(controllingTeam);

        RefreshBoard();

        return control;
    }

    // A visual that is removed again when the control ends.
    public void SetIndicator(GameObject newIndicator)
    {
        if (indicator != null)
            Destroy(indicator);

        indicator = newIndicator;
    }

    // ============================================================
    // COUNTDOWN
    // ============================================================

    // IRoundEndListener: called after the enemy turn.
    public void OnRoundEnd()
    {
        if (released)
            return;

        if (skipNextRoundEnd)
        {
            skipNextRoundEnd = false;
            return;
        }

        roundsLeft--;

        if (roundsLeft <= 0 ||
            (releaseWhenLastEnemy && IsLastEnemyLeft()))
        {
            Release();
        }
    }

    // True when this is a controlled enemy and no other enemy that
    // still fights for its own side is alive.
    private bool IsLastEnemyLeft()
    {
        if (health == null || health.GetHomeTeam() != Team.Enemy)
            return false;

        List<AttackUnit> units = CombatUtility.GetAllAliveUnits();

        for (int i = 0; i < units.Count; i++)
        {
            AttackUnit unit = units[i];

            if (unit == null || unit.gameObject == gameObject)
                continue;

            if (unit.GetTeam() == Team.Enemy &&
                unit.CountsTowardVictory())
            {
                return false;
            }
        }

        return true;
    }

    // ============================================================
    // RELEASE
    // ============================================================

    public void Release()
    {
        if (released)
            return;

        released = true;

        if (health != null)
            health.ClearTemporaryTeam();

        if (indicator != null)
            Destroy(indicator);

        Destroy(this);

        RefreshBoard();
    }

    private void OnDestroy()
    {
        if (released)
            return;

        released = true;

        if (health != null)
            health.ClearTemporaryTeam();

        if (indicator != null)
            Destroy(indicator);
    }

    // ============================================================
    // INFO PANEL
    // ============================================================

    public List<string> GetConditions()
    {
        List<string> conditions = new List<string>();

        if (!released)
            conditions.Add($"Brain Controlled ({roundsLeft})");

        return conditions;
    }

    // ============================================================
    // REFRESH
    //
    // The unit changed sides, so highlights and the info panel that
    // are on screen right now have to be redrawn.
    // ============================================================

    private static void RefreshBoard()
    {
        GridHighlightBrain highlightBrain =
            FindFirstObjectByType<GridHighlightBrain>();

        if (highlightBrain != null)
            highlightBrain.RefreshAfterUnitStateChanged();

        CanvasInfoManager infoManager =
            FindFirstObjectByType<CanvasInfoManager>();

        if (infoManager != null)
            infoManager.RefreshCurrentSelection();
    }
}
