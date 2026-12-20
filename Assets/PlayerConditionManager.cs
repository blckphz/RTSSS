
using UnityEngine;

public class PlayerConditionManager : MonoBehaviour
{
    private int damageBonus;
    private int movementBonus;
    private int remainingTurns;

    public void ApplyDrinkBuff(
        int damage,
        int movement,
        int duration)
    {
        damageBonus = damage;
        movementBonus = movement;
        remainingTurns = duration;

        Debug.Log(
            $"{name} received a drink buff. " +
            $"Damage: +{damageBonus}, " +
            $"Movement: +{movementBonus}"
        );
    }

    public int GetDamageBonus()
    {
        return damageBonus;
    }

    public int GetMovementBonus()
    {
        return movementBonus;
    }

    public void OnTurnEnded()
    {
        if (remainingTurns <= 0)
            return;

        remainingTurns--;

        if (remainingTurns <= 0)
        {
            RemoveDrinkBuff();
        }
    }

    public void RemoveDrinkBuff()
    {
        damageBonus = 0;
        movementBonus = 0;
        remainingTurns = 0;

        Debug.Log($"{name}'s drink buff expired.");
    }

    public bool HasDrinkBuff()
    {
        return remainingTurns > 0;
    }
}
