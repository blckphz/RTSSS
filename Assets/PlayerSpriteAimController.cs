
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerSpriteAimController : MonoBehaviour
{
    [Header("Sprites")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite frontSprite;
    [SerializeField] private Sprite backSprite;

    [Header("Player")]
    [Tooltip("Player 1 = 0, Player 2 = 1")]
    [SerializeField] private int ownerPlayer = 0;

    [Header("Settings")]
    [SerializeField] private Camera aimCamera;

    [Tooltip("The front and back sprites face left. Aiming to the right of the hero mirrors them.")]
    [SerializeField] private bool mirrorWhenAimingRight = true;

    [Tooltip("How far (world units) the mouse must be left or right of the hero before it turns.")]
    [SerializeField, Min(0f)] private float turnDeadZone = 0.05f;

    private HoverInfoTrigger hoverInfoTrigger;
    private bool isAiming;

    private GameObject spriteHold;
    private bool holding;

    private UnitTransformState transformState;

    public void HoldSpriteUntilGone(GameObject effect, bool facingUp)
    {
        if (IsTransformed())
            return;

        spriteHold = effect;
        holding = effect != null;

        if (holding && spriteRenderer != null)
            spriteRenderer.sprite = facingUp ? backSprite : frontSprite;
    }

    public void HoldSpriteUntilGone(GameObject effect, bool facingUp, bool facingRight)
    {
        HoldSpriteUntilGone(effect, facingUp);

        if (holding)
            SetFacingRight(facingRight);
    }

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
        // Only the player whose part of the round is active can aim.
        if (!RoundManager.IsPlayersTurn(ownerPlayer))
        {
            StopAiming();

            // Don't change a transformed unit's sprite.
            if (!IsTransformed())
            {
                holding = false;
                spriteHold = null;

                if (spriteRenderer != null)
                    spriteRenderer.sprite = frontSprite;

                SetFacingRight(false);
            }

            return;
        }

        if (EscManager.isPaused)
            return;

        bool shouldAim =
            UIManager.Instance != null &&
            UIManager.Instance.HasSelectedAbility();

        if (shouldAim != isAiming)
        {
            isAiming = shouldAim;

            if (hoverInfoTrigger != null)
            {
                hoverInfoTrigger.SetOutlineHiddenForAbilityAim(
                    isAiming
                );
            }

            UpdateHealthBarVisibility(!isAiming);
        }

        if (IsTransformed())
        {
            holding = false;
            spriteHold = null;

            if (spriteRenderer != null && spriteRenderer.flipX)
                spriteRenderer.flipX = false;

            return;
        }

        if (holding)
        {
            if (spriteHold != null)
                return;

            holding = false;
            spriteHold = null;
        }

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

        bool mouseIsNorth =
            mouseWorldPosition.y > transform.position.y;

        spriteRenderer.sprite =
            mouseIsNorth ? backSprite : frontSprite;

        float sideways =
            mouseWorldPosition.x - transform.position.x;

        if (Mathf.Abs(sideways) > turnDeadZone)
            SetFacingRight(sideways > 0f);
    }

    private void StopAiming()
    {
        if (!isAiming)
            return;

        isAiming = false;

        if (hoverInfoTrigger != null)
        {
            hoverInfoTrigger.SetOutlineHiddenForAbilityAim(false);
        }

        UpdateHealthBarVisibility(true);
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
        StopAiming();

        if (spriteRenderer != null)
            spriteRenderer.sprite = frontSprite;

        SetFacingRight(false);
        isAiming = false;
    }
}
