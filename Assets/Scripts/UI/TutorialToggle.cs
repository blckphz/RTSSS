using UnityEngine;
using UnityEngine.UI;

// Put this on any Toggle to make it the "tutorial on / off" switch.
//
// While a scene contains one of these, the automatic "Tutorial"
// checkbox in the corner of the main menu is not shown.
[RequireComponent(typeof(Toggle))]
public class TutorialToggle : MonoBehaviour
{
    private Toggle toggle;

    private void Awake()
    {
        toggle = GetComponent<Toggle>();
    }

    private void OnEnable()
    {
        if (toggle == null)
            return;

        toggle.SetIsOnWithoutNotify(GameSettings.TutorialEnabled);
        toggle.onValueChanged.AddListener(HandleToggled);

        GameSettings.Changed += HandleSettingsChanged;
    }

    private void OnDisable()
    {
        GameSettings.Changed -= HandleSettingsChanged;

        if (toggle != null)
            toggle.onValueChanged.RemoveListener(HandleToggled);
    }

    private void HandleToggled(bool value)
    {
        GameSettings.TutorialEnabled = value;
        GameSettings.Save();
    }

    private void HandleSettingsChanged()
    {
        if (toggle != null)
            toggle.SetIsOnWithoutNotify(GameSettings.TutorialEnabled);
    }
}
