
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
            Debug.LogError("[CharEquipmentManager] Turret Character is missing!");
            return;
        }

        if (replacementAbility == null)
        {
            Debug.LogError("[CharEquipmentManager] Replacement Ability is missing!");
            return;
        }

        turretCharacter.ReplaceAbility(0, replacementAbility);

        Debug.Log(
            "[CharEquipmentManager] First ability changed to: " +
            replacementAbility.name
        );
    }
}
