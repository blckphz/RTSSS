using UnityEngine;

public class CharEquipmentManager : MonoBehaviour
{
    [Header("Turret")]
    [SerializeField] private CharacterSO turretCharacter;

    [Header("Ability Replacement")]
    [SerializeField] private AbilitySO replacementAbility;

    // Connect this method to your UI Button.
    public void ChangeFirstAbility()
    {
        if (turretCharacter == null)
        {
            return;
        }

        if (replacementAbility == null)
        {
            return;
        }

        turretCharacter.ReplaceAbility(0, replacementAbility);
    }
}
