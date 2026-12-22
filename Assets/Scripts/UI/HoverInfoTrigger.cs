using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class HoverInfoTrigger : MonoBehaviour, ICharacterHolder
{
    public static event Action<HoverInfoTrigger, bool> SelectionChanged;

    // The unit under the mouse right now (set by HoverManager), or null.
    public static HoverInfoTrigger CurrentHovered { get; private set; }

    [Header("Tooltip Content")]
    [TextArea]
    [SerializeField] private string hoverMessage = "Default Prefab Info";

    public string HoverMessage => hoverMessage;

    [Header("Click Feedback")]
    [SerializeField] private float selectedScale = 1.1f;
    [SerializeField] private float scaleSpeed = 10f;

    [Header("Screen Shake")]
    [SerializeField] private bool enableScreenShake = true;
    [SerializeField] private float screenShakeDuration = 0.15f;
    [SerializeField] private float screenShakeMagnitude = 0.5f;

    [Header("Hover Screen Shake")]
    [SerializeField] private bool enableHoverScreenShake = true;
    [SerializeField] private float hoverScreenShakeDuration = 0.05f;
    [SerializeField] private float hoverScreenShakeMagnitude = 0.08f;

    [Header("Normal Hover Scale")]
    [SerializeField] private bool enableHoverScale = true;
    [SerializeField, Range(0f, 0.2f)] private float hoverScaleAmount = 0.05f;
    [SerializeField, Min(0.01f)] private float hoverScaleSmoothTime = 0.08f;

    [Header("Ability Target Scale")]
    [SerializeField] private bool enableAbilityTargetScale = true;
    [SerializeField, Range(0f, 0.25f)] private float abilityTargetScaleAmount = 0.06f;
    [SerializeField, Min(0.01f)] private float abilityTargetScaleSmoothTime = 0.08f;

    [Header("Hover Outline")]
    [SerializeField] private SpriteRenderer hoverShaderSprite;
    [SerializeField] private Color hoverOutlineColor = Color.white;
    [SerializeField] private string hoverShaderObjectName = "HoverShaderSprite";
    [SerializeField] private bool enableHoverOutline = true;

    [Header("Selected Visual")]
    [SerializeField] private SpriteRenderer selectedChildSprite;

    [Header("Health Bar Hover")]
    [SerializeField] private CanvasGroup healthBarCanvasGroup;
    [SerializeField] private bool enableHealthBarHover = true;
    [SerializeField, Min(0.01f)] private float healthBarFadeSpeed = 10f;
    [SerializeField, Range(0f, 1f)] private float healthBarVisibleAlpha = 1f;
    [SerializeField, Range(0f, 1f)] private float healthBarHiddenAlpha = 0f;
    [SerializeField] private bool showHealthBarWhenSelected = true;

    private Vector3 originalScale;

    private bool isSelected;
    private bool isHovered;
    private bool isAbilityTargetHovered;
    private bool isAbilityRangeOutlined;
    private bool hideOutlineForAbilityAim;

    private bool interactionDisabled;

    private AttackUnit attackUnit;
    private Collider2D triggerCollider;

    private CanvasInfoManager canvasInfoManager;
    private GridHighlightManager gridHighlightManager;
    private AudioFXManager audioFXManager;

    private float currentHoverScale;
    private float hoverScaleVelocity;

    private float currentAbilityTargetScale;
    private float abilityTargetScaleVelocity;

    private float targetHealthBarAlpha;

    private MaterialPropertyBlock hoverPropertyBlock;

    private static readonly int OutlineColorID =
        Shader.PropertyToID("_OutlineColor");

    // Every trigger that exists (RoundManager switches them all on/off
    // each turn without searching the scene).
    private static readonly List<HoverInfoTrigger> all = new List<HoverInfoTrigger>();
    public static IReadOnlyList<HoverInfoTrigger> All => all;

    private void Awake()
    {
        if (!all.Contains(this))
            all.Add(this);

        attackUnit = GetComponent<AttackUnit>();
        triggerCollider = GetComponent<Collider2D>();

        originalScale = transform.localScale;

        audioFXManager = AudioFXManager.Instance;

        hoverPropertyBlock = new MaterialPropertyBlock();

        if (selectedChildSprite != null)
            selectedChildSprite.enabled = false;

        SetupHoverOutline();
        SetupHealthBar();

        canvasInfoManager =
            FindFirstObjectByType<CanvasInfoManager>();

        gridHighlightManager =
            FindFirstObjectByType<GridHighlightManager>();
    }

    private void Update()
    {
        UpdateScale();
        UpdateHealthBarVisibility();
    }

    public void SetInteractionDisabled(bool disabled)
    {
        interactionDisabled = disabled;

        // Disable the collider completely during enemy turns.
        if (triggerCollider != null)
            triggerCollider.enabled = !disabled;

        if (disabled)
        {
            SetHoveredFromManager(false);

            if (isSelected)
                SetSelected(false, false);

            isAbilityTargetHovered = false;
        }

        UpdateHoverOutline();
        UpdateHealthBarTarget();
    }

    public bool IsInteractionDisabled()
    {
        return interactionDisabled;
    }

    private void SetupHealthBar()
    {
        if (healthBarCanvasGroup == null ||
            !enableHealthBarHover)
            return;

        healthBarCanvasGroup.interactable = false;
        healthBarCanvasGroup.blocksRaycasts = false;

        targetHealthBarAlpha = healthBarHiddenAlpha;
        healthBarCanvasGroup.alpha = healthBarHiddenAlpha;

        UpdateHealthBarTarget();
    }

    private void UpdateHealthBarVisibility()
    {
        if (healthBarCanvasGroup == null ||
            !enableHealthBarHover)
            return;

        UpdateHealthBarTarget();

        healthBarCanvasGroup.alpha = Mathf.Lerp(
            healthBarCanvasGroup.alpha,
            targetHealthBarAlpha,
            Time.deltaTime * healthBarFadeSpeed
        );

        if (Mathf.Abs(
            healthBarCanvasGroup.alpha -
            targetHealthBarAlpha) < 0.005f)
        {
            healthBarCanvasGroup.alpha = targetHealthBarAlpha;
        }
    }

    private void UpdateHealthBarTarget()
    {
        if (!interactionDisabled &&
            (isHovered ||
             (showHealthBarWhenSelected && isSelected)))
        {
            targetHealthBarAlpha = healthBarVisibleAlpha;
        }
        else
        {
            targetHealthBarAlpha = healthBarHiddenAlpha;
        }
    }

    private void SetupHoverOutline()
    {
        if (hoverShaderSprite == null)
        {
            Transform hoverShader =
                transform.Find(hoverShaderObjectName);

            if (hoverShader != null)
            {
                hoverShaderSprite =
                    hoverShader.GetComponent<SpriteRenderer>();
            }
        }

        if (hoverShaderSprite == null)
            return;

        hoverShaderSprite.enabled = false;

        hoverShaderSprite.GetPropertyBlock(hoverPropertyBlock);

        hoverPropertyBlock.SetColor(
            OutlineColorID,
            hoverOutlineColor
        );

        hoverShaderSprite.SetPropertyBlock(hoverPropertyBlock);
    }

    private void UpdateHoverOutline()
    {
        if (hoverShaderSprite == null)
            return;

        if (interactionDisabled ||
            hideOutlineForAbilityAim ||
            !enableHoverOutline)
        {
            hoverShaderSprite.enabled = false;
            return;
        }

        if (isAbilityRangeOutlined)
        {
            hoverShaderSprite.enabled = true;
            return;
        }

        hoverShaderSprite.enabled =
            (isHovered || isSelected) && !IsWaitingPlayersUnit();
    }

    // Co-op: a unit of the player who isn't on turn gets no hover highlight.
    private AttackUnit ownUnit;

    private bool IsWaitingPlayersUnit()
    {
        if (ownUnit == null)
            ownUnit = GetComponentInParent<AttackUnit>();

        return RoundManager.IsWaitingPlayersUnit(ownUnit);
    }

    public void SetOutlineHiddenForAbilityAim(bool hidden)
    {
        hideOutlineForAbilityAim = hidden;
        UpdateHoverOutline();
    }

    public void SetAbilityRangeOutline(
        bool enabled,
        Color outlineColor)
    {
        isAbilityRangeOutlined = enabled;

        if (hoverShaderSprite == null)
            return;

        hoverShaderSprite.GetPropertyBlock(hoverPropertyBlock);

        hoverPropertyBlock.SetColor(
            OutlineColorID,
            outlineColor
        );

        hoverShaderSprite.SetPropertyBlock(hoverPropertyBlock);

        UpdateHoverOutline();
    }

    public bool HasAbilityRangeOutline()
    {
        return isAbilityRangeOutlined;
    }

    public void SetHoveredFromManager(bool hovered)
    {
        if (interactionDisabled)
            hovered = false;

        if (isHovered == hovered)
            return;

        isHovered = hovered;

        if (hovered)
            CurrentHovered = this;
        else if (CurrentHovered == this)
            CurrentHovered = null;

        UpdateHoverOutline();

        if (hovered)
            OnHoverEnter();
        else
            OnHoverExit();
    }

    private bool IsEnemyUnit()
    {
        HealthManager health = GetComponentInParent<HealthManager>();
        return health != null && health.GetHomeTeam() == Team.Enemy;
    }

    private void OnHoverEnter()
    {
        UpdateHealthBarTarget();

        if (audioFXManager == null)
            audioFXManager = AudioFXManager.Instance;

        if (audioFXManager != null)
        {
            if (IsEnemyUnit())
                audioFXManager.PlayEnemyHover();
            else
                audioFXManager.PlayUnitHover();
        }

        if (enableHoverScreenShake &&
            ScreenShaker.Instance != null)
        {
            ScreenShaker.Instance.Shake(
                hoverScreenShakeMagnitude,
                hoverScreenShakeDuration
            );
        }

        if (canvasInfoManager != null &&
            UIManager.CurrentSelection == null)
        {
            canvasInfoManager.ShowCharacter(this);
        }

        UpdateAbilityTargetHover();
    }

    private void OnHoverExit()
    {
        isAbilityTargetHovered = false;

        UpdateHealthBarTarget();

        if (UIManager.CurrentSelection != null)
            return;

        if (!isSelected && canvasInfoManager != null)
            canvasInfoManager.ClearInfo();
    }

    private void UpdateScale()
    {
        float baseScale = isSelected ? selectedScale : 1f;

        float targetHoverScale =
            !interactionDisabled &&
            isHovered &&
            enableHoverScale &&
            !IsWaitingPlayersUnit()
                ? hoverScaleAmount
                : 0f;

        currentHoverScale = Mathf.SmoothDamp(
            currentHoverScale,
            targetHoverScale,
            ref hoverScaleVelocity,
            hoverScaleSmoothTime
        );

        float targetAbilityScale =
            !interactionDisabled &&
            isAbilityTargetHovered &&
            enableAbilityTargetScale
                ? abilityTargetScaleAmount
                : 0f;

        currentAbilityTargetScale = Mathf.SmoothDamp(
            currentAbilityTargetScale,
            targetAbilityScale,
            ref abilityTargetScaleVelocity,
            abilityTargetScaleSmoothTime
        );

        float finalScale =
            baseScale +
            currentHoverScale +
            currentAbilityTargetScale;

        Vector3 targetScale = originalScale * finalScale;

        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.deltaTime * scaleSpeed
        );
    }

    private void UpdateAbilityTargetHover()
    {
        isAbilityTargetHovered = false;

        if (interactionDisabled ||
            !enableAbilityTargetScale)
            return;

        if (canvasInfoManager == null)
            return;

        if (!canvasInfoManager.HasSelectedAbility())
            return;

        if (gridHighlightManager == null)
        {
            gridHighlightManager =
                FindFirstObjectByType<GridHighlightManager>();
        }

        if (gridHighlightManager == null)
            return;

        isAbilityTargetHovered =
            gridHighlightManager.IsValidCurrentAbilityTarget(
                gameObject
            );
    }

    public bool IsSelected()
    {
        return isSelected;
    }

    public void SetSelected(
        bool selected,
        bool playDeselectSound = true)
    {
        // Prevent selecting units during enemy turns.
        // Deselecting is still allowed.
        if (interactionDisabled && selected)
            return;

        if (isSelected == selected)
            return;

        bool becomingSelected = selected && !isSelected;
        bool becomingDeselected = !selected && isSelected;

        if (audioFXManager == null &&
            (becomingSelected ||
             (becomingDeselected && playDeselectSound)))
        {
            audioFXManager = AudioFXManager.Instance;
        }

        if (becomingSelected && audioFXManager != null)
        {
            if (IsEnemyUnit())
                audioFXManager.PlayEnemySelect();
            else
                audioFXManager.PlayUnitClick();
        }

        if (becomingSelected)
        {

            if (enableScreenShake &&
                ScreenShaker.Instance != null)
            {
                ScreenShaker.Instance.Shake(
                    screenShakeMagnitude,
                    screenShakeDuration
                );
            }
        }

        if (becomingDeselected && playDeselectSound)
            audioFXManager?.PlayUnitDeselect();

        isSelected = selected;

        UpdateHoverOutline();
        UpdateHealthBarTarget();

        if (selectedChildSprite != null)
            selectedChildSprite.enabled = selected;

        if (canvasInfoManager != null)
        {
            if (selected)
                canvasInfoManager.ShowCharacter(this);
            else
                canvasInfoManager.ClearInfo();
        }

        SelectionChanged?.Invoke(this, selected);
    }

    private void OnDisable()
    {
        bool wasSelected = isSelected;

        isSelected = false;
        isHovered = false;
        isAbilityTargetHovered = false;
        isAbilityRangeOutlined = false;
        hideOutlineForAbilityAim = false;

        currentHoverScale = 0f;
        hoverScaleVelocity = 0f;

        currentAbilityTargetScale = 0f;
        abilityTargetScaleVelocity = 0f;

        targetHealthBarAlpha = healthBarHiddenAlpha;

        if (selectedChildSprite != null)
            selectedChildSprite.enabled = false;

        if (hoverShaderSprite != null)
            hoverShaderSprite.enabled = false;

        if (healthBarCanvasGroup != null)
            healthBarCanvasGroup.alpha = healthBarHiddenAlpha;

        if (wasSelected)
            SelectionChanged?.Invoke(this, false);

        if (UIManager.CurrentSelection == this)
            UIManager.ClearSelection(this);
    }

    private void OnDestroy()
    {
        all.Remove(this);

        if (UIManager.CurrentSelection == this)
            UIManager.ClearSelection(this);
    }

    public CharacterSO GetCharacterData()
    {
        return attackUnit != null
            ? attackUnit.GetCharacterData()
            : null;
    }

    public AttackUnit GetAttackUnit()
    {
        return attackUnit;
    }

    public int GetAbilityCooldown(AbilitySO ability)
    {
        return attackUnit != null
            ? attackUnit.GetAbilityCooldown(ability)
            : -1;
    }

    public bool IsAbilityOnCooldown(AbilitySO ability)
    {
        return attackUnit != null &&
               attackUnit.IsAbilityOnCooldown(ability);
    }

    public int GetAbilityUsesRemaining(AbilitySO ability)
    {
        return attackUnit != null
            ? attackUnit.GetAbilityUsesRemaining(ability)
            : -1;
    }

    public bool IsAbilityReady(AbilitySO ability)
    {
        return attackUnit != null &&
               attackUnit.IsAbilityReady(ability);
    }
}
