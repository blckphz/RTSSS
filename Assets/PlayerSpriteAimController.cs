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

    [Tooltip("The front and back sprites face left. Aiming to the right of the hero mirrors them.")]
    [SerializeField] private bool mirrorWhenAimingRight = true;

    [Tooltip("How far (world units) the mouse must be left or right of the hero before it turns, so it doesn't flicker when aiming straight up or down.")]
    [SerializeField, Min(0f)] private float turnDeadZone = 0.05f;

    private HoverInfoTrigger hoverInfoTrigger;
    private bool isAiming;

    // While this object exists (an attack swoosh), the sprite stays as it is.
    private GameObject spriteHold;
    private bool holding;

    public void HoldSpriteUntilGone(GameObject effect, bool facingUp)
    {
        // Transformed: the form's look is not ours to change.
        if (IsTransformed())
            return;

        spriteHold = effect;
        holding = effect != null;

        if (holding && spriteRenderer != null)
            spriteRenderer.sprite = facingUp ? backSprite : frontSprite;
    }

    // Same, and also turned left or right (a sideways swing).
    public void HoldSpriteUntilGone(GameObject effect, bool facingUp, bool facingRight)
    {
        HoldSpriteUntilGone(effect, facingUp);

        if (holding)
            SetFacingRight(facingRight);
    }

    // Added to the unit the first time it transforms, so looked up lazily.
    private UnitTransformState transformState;

    private bool IsTransformed()
    {
        if (transformState == null)
            transformState = GetComponentInParent<UnitTransformState>();

        return transformState != null && transformState.IsTransformed();
    }

    private void SetFacingRight(bool right)
    {
        if (spriteRenderer != null)
            spriteRenderer.flipX = mirrorWhenAimingRight && right;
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

        // Transformed: UnitTransformState gave the unit the form's sprite
        // and animations. Setting the hero's front/back sprite here every
        // frame turned it straight back into the hero, so hands off until
        // it turns back (then the hero's sprite is restored).
        if (IsTransformed())
        {
            holding = false;
            spriteHold = null;

            if (spriteRenderer != null && spriteRenderer.flipX)
                spriteRenderer.flipX = false;

            return;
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

        // Normal gameplay: front sprite, facing its base way (left).
        if (!shouldAim)
        {
            if (spriteRenderer != null)
                spriteRenderer.sprite = frontSprite;

            SetFacingRight(false);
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

        // Down-left / up-left are the sprites as drawn; to the right they
        // are mirrored. Straight above or below keeps the last side.
        float sideways = mouseWorldPosition.x - transform.position.x;

        if (Mathf.Abs(sideways) > turnDeadZone)
            SetFacingRight(sideways > 0f);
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

        SetFacingRight(false);
        isAiming = false;
    }
}
