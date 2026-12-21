using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Hover and click sounds for one button or toggle. Added to every
// Selectable by AudioFXManager; it can also be added by hand.
public class UISelectableSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    private Selectable selectable;
    private bool hasOwnHoverSound;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();

        // CursorEnterSFX already plays a hover sound.
        hasOwnHoverSound = GetComponent<CursorEnterSFX>() != null;

        if (selectable is Button button)
            button.onClick.AddListener(PlayClick);
        else if (selectable is Slider)
            hasOwnHoverSound = true;
    }

    // Toggles: only a real click, not a value set from code.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (selectable is Toggle && selectable.IsInteractable())
            PlayClick();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (hasOwnHoverSound || selectable == null || !selectable.IsInteractable())
            return;

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayUiHover();
    }

    private void PlayClick()
    {
        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayUiClick();
    }
}