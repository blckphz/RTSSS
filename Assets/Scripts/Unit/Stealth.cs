// The one place that answers "can this unit see that unit?".
//
// Targeting and enemy movement all ask here, so a new way of hiding
// (a thief's cloak, fog, a spell) is added once instead of in every
// system that picks targets.
public static class Stealth
{
    public static bool IsHiddenFrom(AttackUnit viewer, AttackUnit target)
    {
        if (viewer == null || target == null || viewer == target)
            return false;

        Team viewerTeam = viewer.GetTeam();
        Team targetTeam = target.GetTeam();

        // Bushes hide player units from everyone who is not on the
        // player team.
        if (viewerTeam != Team.Player &&
            targetTeam == Team.Player &&
            BushBehav.IsHidden(target.gameObject))
        {
            return true;
        }

        // A status effect with "Hides Unit" hides it from other teams.
        if (viewerTeam != targetTeam &&
            StatusEffectManager.HidesUnit(target))
        {
            return true;
        }

        return false;
    }
}
