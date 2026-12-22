using UnityEngine;
using UnityEngine.UI;

// The "Tutorial" toggle in the main menu. Shows and saves
// GameSettings.TutorialEnabled (on = the first fight of world 1 runs
// the tutorial).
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
        toggle.SetIsOnWithoutNotify(GameSettings.TutorialEnabled);
        toggle.onValueChanged.AddListener(HandleChanged);
    }

    private void OnDisable()
    {
        toggle.onValueChanged.RemoveListener(HandleChanged);
    }

    private void HandleChanged(bool on)
    {
        GameSettings.TutorialEnabled = on;
        GameSettings.Save();
    }
}