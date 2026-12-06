using UnityEngine;

[CreateAssetMenu(
    fileName = "New Flight Passive",
    menuName = "Passives/Flight"
)]
public class FlightPassive : PassiveSO
{
    public override string GetTooltipDetails()
    {
        return "<color=#55BFFF>Flying Unit.</color>";
    }
}