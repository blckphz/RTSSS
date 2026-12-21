using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSpriteAimController : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite frontSprite;
    [SerializeField] private Sprite backSprite;

    [Header("Settings")]
    [SerializeField] private Camera aimCamera;

    private HoverInfoTrigger hoverInfoTrigger;
    private bool isAiming;

    // While this object exists (an attack swoosh), the sprite stays as it is.
    private GameObject spriteHold;
    private bool holding;

    public void HoldSpriteUntilGone(GameObject effect, bool facingUp)
    {
        spriteHold = effect;
        holding = effect != null;

        if (holding && spriteRenderer != null)
            spriteRenderer.sprite = facingUp ? backSprite : frontSprite;
    }

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (aimCamera == null)
            aimCamera = Camera.main;

        hoverInfoTrigger = GetComponent<HoverInfoTrigger>();
    }

    private void Update()
    {
        UpdateSpriteDirection();
    }

    private void UpdateSpriteDirection()
    {
        // Paused: the hero does not turn towards the mouse.
        if (EscManager.isPaused)
            return;

        bool shouldAim =
            UIManager.Instance != null &&
            UIManager.Instance.HasSelectedAbility();

        // Detect ability selection/deselection.
        if (shouldAim != isAiming)
        {
            isAiming = shouldAim;

            if (hoverInfoTrigger != null)
            {
                hoverInfoTrigger.SetOutlineHiddenForAbilityAim(
                    isAiming
                );
            }

            // Hide health bars while aiming.
            UpdateHealthBarVisibility(!isAiming);
        }

        // An attack is still playing: keep facing the way it swung.
        // (A destroyed object compares equal to null in Unity.)
        if (holding)
        {
            if (spriteHold != null)
                return;

            holding = false;
            spriteHold = null;
        }

        // Normal gameplay: front sprite.
        if (!shouldAim)
        {
            if (spriteRenderer != null)
                spriteRenderer.sprite = frontSprite;

            return;
        }

        if (spriteRenderer == null ||
            aimCamera == null ||
            Mouse.current == null)
            return;

        // Get mouse position using New Input System.
        Vector2 mousePosition =
            Mouse.current.position.ReadValue();

        Vector3 mouseWorldPosition =
            aimCamera.ScreenToWorldPoint(
                new Vector3(
                    mousePosition.x,
                    mousePosition.y,
                    Mathf.Abs(
                        aimCamera.transform.position.z -
                        transform.position.z
                    )
                )
            );

        // Determine whether mouse is north of player.
        bool mouseIsNorth =
            mouseWorldPosition.y > transform.position.y;

        spriteRenderer.sprite =
            mouseIsNorth ? backSprite : frontSprite;
    }

    private void UpdateHealthBarVisibility(bool visible)
    {
        HealthManager[] healthManagers =
            FindObjectsByType<HealthManager>(
                FindObjectsSortMode.None
            );

        foreach (HealthManager healthManager in healthManagers)
        {
            if (healthManager != null)
                healthManager.SetHealthBarVisible(visible);
        }
    }

    private void OnDisable()
    {
        if (hoverInfoTrigger != null)
        {
            hoverInfoTrigger.SetOutlineHiddenForAbilityAim(false);
        }

        // Restore all health bars.
        UpdateHealthBarVisibility(true);

        if (spriteRenderer != null)
            spriteRenderer.sprite = frontSprite;

        isAiming = false;
    }
}
