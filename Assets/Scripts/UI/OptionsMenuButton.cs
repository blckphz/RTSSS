using UnityEngine;
using UnityEngine.UI;

// Put this on any Button to make it open the options menu.
//
// While a scene contains one of these, the automatic "Options" button
// in the corner is not shown in that scene.
[RequireComponent(typeof(Button))]
public class OptionsMenuButton : MonoBehaviour
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        if (button != null)
            button.onClick.AddListener(OptionsMenu.Open);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OptionsMenu.Open);
    }
}
