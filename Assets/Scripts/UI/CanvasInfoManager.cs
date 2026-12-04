
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class CanvasInfoManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private Image characterIcon;
    [SerializeField] private GameObject backgroundPulseObject;

    [Header("Input")]
    [SerializeField] private InputActionReference ability1Action;
    [SerializeField] private InputActionReference ability2Action;
    [SerializeField] private InputActionReference ability3Action;
    [SerializeField] private InputActionReference ability4Action;
    [SerializeField] private InputActionReference ability5Action;
    [SerializeField] private InputActionReference ability6Action;
    [SerializeField] private InputActionReference ability7Action;
    [SerializeField] private InputActionReference ability8Action;
    [SerializeField] private InputActionReference ability9Action;

    [Header("Background Pulse Settings")]
    [SerializeField] private bool enablePulse = true;
    [SerializeField] private float pulseSpeed = 2f;
    [SerializeField] private float minPulseScale = 0.98f;
    [SerializeField] private float maxPulseScale = 1.02f;
    [SerializeField] private float selectionPulseMultiplier = 1.5f;

    [Header("Selection Opacity Flash")]
    [SerializeField] private float flashTargetOpacity = 0.8f;
    [SerializeField] private float flashDuration = 0.4f;

    [Header("Selected Ability")]
    [SerializeField] private Color selectedAbilityColor = Color.cyan;

    [Header("Icon Pop Juice")]
    [SerializeField] private bool enableIconPop = true;
    [SerializeField] private float iconPopDuration = 0.2f;
    [SerializeField] private float iconPopScale = 1.25f;

    [SerializeField]
    private AnimationCurve iconPopCurve =
        new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.25f, 1f),
            new Keyframe(0.55f, 0.65f),
            new Keyframe(0.8f, 0.25f),
            new Keyframe(1f, 0f)
        );

    [Header("Conditions")]
    [SerializeField] private bool showConditions = true;
    [SerializeField] private string conditionsHeader = "Conditions";
    [SerializeField] private Color conditionColor = new Color(1f, 0.65f, 0.1f);

    [Header("Stun Display")]
    [SerializeField] private bool showStunText = true;
    [SerializeField] private string stunText = "Stunned";
    [SerializeField] private Color stunColor = new Color(1f, 0.35f, 0.35f);

    [Header("Stealth Display")]
    [SerializeField] private bool showStealthText = true;
    [SerializeField] private string stealthText = "Stealth";
    [SerializeField] private Color stealthColor = new Color(0.3f, 1f, 0.5f);

    [Header("Water Display")]
    [SerializeField] private bool showWaterStatus = true;
    [SerializeField] private string waterStatusText = "On Water";
    [SerializeField] private Color waterStatusColor = new Color(0.25f, 0.8f, 1f);

    [Header("Tooltips & Highlights")]
    [SerializeField] private tooltipManager tooltipManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private GridHighlightManager highlightManager;

    private int lastHoveredAbilityIndex = -1;
    private int lastLinkIndex = -1;

    private int selectedAbilityIndex = -1;
    private AbilitySO selectedAbility;

    private Sprite currentCharacterIcon;
    private CharacterSO displayedCharacter;

    private Camera eventCamera;
    private Canvas cachedCanvas;

    private readonly StringBuilder textBuilder = new StringBuilder(2048);

    private Vector3 initialBackgroundScale = Vector3.one;
    private Vector3 initialCharacterIconScale = Vector3.one;

    private float defaultOpacity = 1f;
    private float currentPulseMultiplier = 1f;

    private Coroutine flashCoroutine;
    private Coroutine pulseLerpCoroutine;
    private Coroutine iconPopCoroutine;

    private bool lastStealthState;
    private bool lastWaterState;
    private bool hasWaterState;

    private RectTransform backgroundPulseRect;
    private Graphic backgroundPulseGraphic;

    private string lastRenderedText;

    private AttackUnit cachedLobsterUnit;
    private BossLobsterBrain cachedLobsterBrain;

    private GameObject cachedTurretOwner;
    private turretbehav cachedTurret;

    private AttackUnit lastStatusCheckedUnit;

    // ============================================================
    // AWAKE
    // ============================================================

    private void Awake()
    {
        SetupReferences();

        if (backgroundPulseObject != null)
        {
            backgroundPulseRect =
                backgroundPulseObject.GetComponent<RectTransform>();

            backgroundPulseGraphic =
                backgroundPulseObject.GetComponent<Graphic>();

            if (backgroundPulseRect != null)
                initialBackgroundScale = backgroundPulseRect.localScale;

            if (backgroundPulseGraphic != null)
                defaultOpacity = backgroundPulseGraphic.color.a;
        }

        if (characterIcon != null)
            initialCharacterIconScale = characterIcon.rectTransform.localScale;
    }

    // ============================================================
    // ENABLE
    // ============================================================

    private void OnEnable()
    {
        AttackUnit.OnAbilityUsed += HandleAbilityUsed;

        RegisterInputAction(ability1Action, OnAbility1);
        RegisterInputAction(ability2Action, OnAbility2);
        RegisterInputAction(ability3Action, OnAbility3);
        RegisterInputAction(ability4Action, OnAbility4);
        RegisterInputAction(ability5Action, OnAbility5);
        RegisterInputAction(ability6Action, OnAbility6);
        RegisterInputAction(ability7Action, OnAbility7);
        RegisterInputAction(ability8Action, OnAbility8);
        RegisterInputAction(ability9Action, OnAbility9);
    }

    // ============================================================
    // DISABLE
    // ============================================================

    private void OnDisable()
    {
        AttackUnit.OnAbilityUsed -= HandleAbilityUsed;

        UnregisterInputAction(ability1Action, OnAbility1);
        UnregisterInputAction(ability2Action, OnAbility2);
        UnregisterInputAction(ability3Action, OnAbility3);
        UnregisterInputAction(ability4Action, OnAbility4);
        UnregisterInputAction(ability5Action, OnAbility5);
        UnregisterInputAction(ability6Action, OnAbility6);
        UnregisterInputAction(ability7Action, OnAbility7);
        UnregisterInputAction(ability8Action, OnAbility8);
        UnregisterInputAction(ability9Action, OnAbility9);

        StopAllUIAnimations();
        HideStatusTooltip();
    }

    // ============================================================
    // UPDATE
    // ============================================================

    private void Update()
    {
        CheckAbilityHover();
        AnimateBackgroundPulse();

        AttackUnit activeUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        if (activeUnit != lastStatusCheckedUnit)
        {
            lastStatusCheckedUnit = activeUnit;
            hasWaterState = false;
            lastStealthState = false;

            if (activeUnit != null)
            {
                CharacterSO character = activeUnit.GetCharacterData();

                if (character != null)
                    RefreshCharacter(character);
            }
        }

        CheckStealthDisplay();
        CheckWaterDisplay();

        if (selectedAbility != null &&
            !selectedAbility.CanUseDuringCurrentTime())
        {
            ClearSelectedAbility();
        }

        if (CombatUtility.IsPlayerInputLocked() &&
            selectedAbility != null)
        {
            ClearSelectedAbilityForEnemyTurn();
        }
    }

    // ============================================================
    // STEALTH DISPLAY
    // ============================================================

    private void CheckStealthDisplay()
    {
        if (!showStealthText)
            return;

        AttackUnit activeUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        if (activeUnit == null)
        {
            lastStealthState = false;
            return;
        }

        bool currentStealthState = IsStealthed(activeUnit);

        if (currentStealthState == lastStealthState)
            return;

        lastStealthState = currentStealthState;

        CharacterSO character = activeUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    // ============================================================
    // WATER DISPLAY
    // ============================================================

    private void CheckWaterDisplay()
    {
        if (!showWaterStatus)
            return;

        AttackUnit activeUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        if (activeUnit == null)
        {
            lastWaterState = false;
            hasWaterState = false;
            return;
        }

        BossLobsterBrain lobster = GetLobsterBrain(activeUnit);

        bool currentWaterState =
            lobster != null && lobster.IsOnWater();

        if (hasWaterState && currentWaterState == lastWaterState)
            return;

        lastWaterState = currentWaterState;
        hasWaterState = true;

        CharacterSO character = activeUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    private BossLobsterBrain GetLobsterBrain(AttackUnit activeUnit)
    {
        if (activeUnit == null)
            return null;

        if (cachedLobsterUnit == activeUnit)
            return cachedLobsterBrain;

        cachedLobsterUnit = activeUnit;

        cachedLobsterBrain =
            activeUnit.GetComponent<BossLobsterBrain>();

        if (cachedLobsterBrain == null)
            cachedLobsterBrain =
                activeUnit.GetComponentInParent<BossLobsterBrain>();

        if (cachedLobsterBrain == null)
            cachedLobsterBrain =
                activeUnit.GetComponentInChildren<BossLobsterBrain>();

        return cachedLobsterBrain;
    }

    private void AppendLobsterWaterStatus(AttackUnit activeUnit)
    {
        if (!showWaterStatus || activeUnit == null)
            return;

        BossLobsterBrain lobster = GetLobsterBrain(activeUnit);

        if (lobster == null || !lobster.IsOnWater())
            return;

        string colorHex =
            ColorUtility.ToHtmlStringRGB(waterStatusColor);

        textBuilder.AppendLine();

        textBuilder.AppendLine(
            $"<link=\"status_water\">" +
            $"<color=#{colorHex}><u><b>{waterStatusText}</b></u></color>" +
            "</link>"
        );
    }

    // ============================================================
    // INPUT REGISTRATION
    // ============================================================

    private void RegisterInputAction(
        InputActionReference actionReference,
        System.Action<InputAction.CallbackContext> callback)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed += callback;
        actionReference.action.Enable();
    }

    private void UnregisterInputAction(
        InputActionReference actionReference,
        System.Action<InputAction.CallbackContext> callback)
    {
        if (actionReference == null || actionReference.action == null)
            return;

        actionReference.action.performed -= callback;
        actionReference.action.Disable();
    }

    // ============================================================
    // ABILITY INPUT
    // ============================================================

    private void OnAbility1(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(0);
    }

    private void OnAbility2(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(1);
    }

    private void OnAbility3(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(2);
    }

    private void OnAbility4(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(3);
    }

    private void OnAbility5(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(4);
    }

    private void OnAbility6(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(5);
    }

    private void OnAbility7(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(6);
    }

    private void OnAbility8(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(7);
    }

    private void OnAbility9(InputAction.CallbackContext context)
    {
        if (context.performed) SelectAbility(8);
    }

    // ============================================================
    // BACKGROUND PULSE
    // ============================================================

    private void AnimateBackgroundPulse()
    {
        if (!enablePulse || backgroundPulseRect == null)
            return;

        float sineProgress =
            (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        float smoothProgress =
            Mathf.SmoothStep(0f, 1f, sineProgress);

        float targetScale =
            Mathf.Lerp(minPulseScale, maxPulseScale, smoothProgress);

        float activeScaleOffset =
            (targetScale - 1f) * currentPulseMultiplier;

        Vector3 scaleVector =
            Vector3.one * (1f + activeScaleOffset);

        backgroundPulseRect.localScale =
            Vector3.Scale(initialBackgroundScale, scaleVector);
    }

    // ============================================================
    // ICON POP
    // ============================================================

    private void TriggerIconPop()
    {
        if (!enableIconPop || characterIcon == null)
            return;

        if (iconPopCoroutine != null)
            StopCoroutine(iconPopCoroutine);

        iconPopCoroutine = StartCoroutine(IconPopRoutine());
    }

    private IEnumerator IconPopRoutine()
    {
        if (characterIcon == null)
        {
            iconPopCoroutine = null;
            yield break;
        }

        RectTransform iconTransform = characterIcon.rectTransform;

        if (iconPopDuration <= 0f)
        {
            iconTransform.localScale = initialCharacterIconScale;
            iconPopCoroutine = null;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < iconPopDuration)
        {
            elapsed += Time.deltaTime;

            float progress =
                Mathf.Clamp01(elapsed / iconPopDuration);

            float curveValue = iconPopCurve.Evaluate(progress);

            float scaleMultiplier =
                Mathf.Lerp(1f, iconPopScale, curveValue);

            iconTransform.localScale =
                initialCharacterIconScale * scaleMultiplier;

            yield return null;
        }

        iconTransform.localScale = initialCharacterIconScale;
        iconPopCoroutine = null;
    }

    // ============================================================
    // OPACITY FLASH
    // ============================================================

    private void TriggerOpacityFlash()
    {
        if (backgroundPulseGraphic == null)
            return;

        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine = StartCoroutine(OpacityFlashRoutine());
    }

    private IEnumerator OpacityFlashRoutine()
    {
        if (backgroundPulseGraphic == null)
        {
            flashCoroutine = null;
            yield break;
        }

        if (flashDuration <= 0f)
        {
            Color immediateColor = backgroundPulseGraphic.color;
            immediateColor.a = defaultOpacity;
            backgroundPulseGraphic.color = immediateColor;
            flashCoroutine = null;
            yield break;
        }

        Color graphicColor = backgroundPulseGraphic.color;
        float halfDuration = flashDuration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            graphicColor.a =
                Mathf.Lerp(defaultOpacity, flashTargetOpacity, easedProgress);

            backgroundPulseGraphic.color = graphicColor;
            yield return null;
        }

        elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            graphicColor.a =
                Mathf.Lerp(flashTargetOpacity, defaultOpacity, easedProgress);

            backgroundPulseGraphic.color = graphicColor;
            yield return null;
        }

        graphicColor.a = defaultOpacity;
        backgroundPulseGraphic.color = graphicColor;
        flashCoroutine = null;
    }

    // ============================================================
    // PULSE BURST
    // ============================================================

    private void TriggerPulseBurst()
    {
        if (pulseLerpCoroutine != null)
            StopCoroutine(pulseLerpCoroutine);

        pulseLerpCoroutine = StartCoroutine(PulseBurstRoutine());
    }

    private IEnumerator PulseBurstRoutine()
    {
        if (flashDuration <= 0f)
        {
            currentPulseMultiplier = 1f;
            pulseLerpCoroutine = null;
            yield break;
        }

        float halfDuration = flashDuration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            currentPulseMultiplier =
                Mathf.Lerp(1f, selectionPulseMultiplier, easedProgress);

            yield return null;
        }

        elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(elapsed / halfDuration);
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            currentPulseMultiplier =
                Mathf.Lerp(selectionPulseMultiplier, 1f, easedProgress);

            yield return null;
        }

        currentPulseMultiplier = 1f;
        pulseLerpCoroutine = null;
    }

    // ============================================================
    // STOP UI ANIMATIONS
    // ============================================================

    private void StopAllUIAnimations()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        if (pulseLerpCoroutine != null)
        {
            StopCoroutine(pulseLerpCoroutine);
            pulseLerpCoroutine = null;
        }

        if (iconPopCoroutine != null)
        {
            StopCoroutine(iconPopCoroutine);
            iconPopCoroutine = null;
        }

        currentPulseMultiplier = 1f;

        if (backgroundPulseGraphic != null)
        {
            Color color = backgroundPulseGraphic.color;
            color.a = defaultOpacity;
            backgroundPulseGraphic.color = color;
        }

        if (backgroundPulseRect != null)
            backgroundPulseRect.localScale = initialBackgroundScale;

        if (characterIcon != null)
            characterIcon.rectTransform.localScale = initialCharacterIconScale;
    }

    // ============================================================
    // ABILITY USED
    // ============================================================

    private void HandleAbilityUsed(AttackUnit attackUnit, AbilitySO ability)
    {
        if (attackUnit == null || UIManager.CurrentSelection == null)
            return;

        AttackUnit selectedAttackUnit =
            UIManager.CurrentSelection.GetAttackUnit();

        if (selectedAttackUnit != attackUnit)
            return;

        CharacterSO character = attackUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    // ============================================================
    // REFERENCES
    // ============================================================

    private void SetupReferences()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (highlightManager == null && gridManager != null)
            highlightManager = gridManager.GetHighlightManager();

        if (highlightManager == null)
            highlightManager = FindFirstObjectByType<GridHighlightManager>();

        if (tooltipManager == null)
            tooltipManager = FindFirstObjectByType<tooltipManager>();

        if (infoText != null)
            cachedCanvas = infoText.canvas;

        if (backgroundPulseObject != null)
        {
            backgroundPulseRect =
                backgroundPulseObject.GetComponent<RectTransform>();

            backgroundPulseGraphic =
                backgroundPulseObject.GetComponent<Graphic>();
        }
    }

    // ============================================================
    // REFRESH CURRENT SELECTION
    // ============================================================

    public void RefreshCurrentSelection()
    {
        if (UIManager.CurrentSelection == null)
            return;

        AttackUnit attackUnit =
            UIManager.CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return;

        CharacterSO character = attackUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    // ============================================================
    // SHOW CHARACTER
    // ============================================================

    public void ShowCharacter(ICharacterHolder characterHolder)
    {
        if (characterHolder != null)
            ShowCharacter(characterHolder.GetCharacterData());
    }

    public void ShowCharacter(CharacterSO character)
    {
        if (character == null)
            return;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        HideStatusTooltip();

        AttackUnit activeUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        lastStatusCheckedUnit = activeUnit;

        if (activeUnit != null)
        {
            lastStealthState = IsStealthed(activeUnit);

            BossLobsterBrain lobster = GetLobsterBrain(activeUnit);

            lastWaterState =
                lobster != null && lobster.IsOnWater();

            hasWaterState = true;
        }
        else
        {
            lastStealthState = false;
            lastWaterState = false;
            hasWaterState = false;
        }

        RefreshCharacter(character);
    }

    // ============================================================
    // REFRESH CHARACTER
    // ============================================================

    private void RefreshCharacter(CharacterSO character)
    {
        if (character == null)
            return;

        displayedCharacter = character;
        currentCharacterIcon = character.icon;

        textBuilder.Clear();

        textBuilder.AppendLine($"<b>{character.characterName}</b>");

        AttackUnit activeUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        string teamText = $"{character.team}";

        if (IsStunned(activeUnit))
        {
            string colorHex =
                ColorUtility.ToHtmlStringRGB(stunColor);

            teamText +=
                $" <color=#{colorHex}><b>({stunText})</b></color>";
        }

        if (IsStealthed(activeUnit))
        {
            string colorHex =
                ColorUtility.ToHtmlStringRGB(stealthColor);

            teamText +=
                $" <color=#{colorHex}><b>({stealthText})</b></color>";
        }

        textBuilder.AppendLine(teamText);
        textBuilder.AppendLine();

        List<AbilitySO> abilities = character.GetAbilities();

        if (selectedAbility != null &&
            !selectedAbility.CanUseDuringCurrentTime())
        {
            selectedAbilityIndex = -1;
            selectedAbility = null;

            lastHoveredAbilityIndex = -1;
            lastLinkIndex = -1;

            ClearAbilityHighlights();
            HideStatusTooltip();
            UpdateCharacterIcon();
        }

        bool hasAvailableAbilities = false;

        if (abilities != null && abilities.Count > 0)
        {
            bool canSelectAbilities =
                !CombatUtility.IsPlayerInputLocked() &&
                activeUnit != null &&
                (activeUnit.GetTeam() == Team.Player ||
                 activeUnit.GetTeam() == Team.Ally);

            for (int i = 0; i < abilities.Count; i++)
            {
                AbilitySO ability = abilities[i];

                if (ability == null ||
                    !ability.CanUseDuringCurrentTime())
                {
                    continue;
                }

                if (!hasAvailableAbilities)
                {
                    textBuilder.AppendLine("<b>Abilities</b>\n");
                    hasAvailableAbilities = true;
                }

                string selectedText = string.Empty;

                if (canSelectAbilities &&
                    selectedAbilityIndex == i &&
                    selectedAbility != null &&
                    selectedAbility == ability)
                {
                    string selectedColor =
                        ColorUtility.ToHtmlStringRGB(selectedAbilityColor);

                    selectedText =
                        $" <color=#{selectedColor}><b>(Selected)</b></color>";
                }

                string abilityName = ability.GetAbilityName();

                string abilityLink =
                    $"<link=\"ability_{i}\"><color=yellow><u><b>{abilityName}</b></u></color></link>";

                textBuilder.AppendLine(abilityLink + selectedText);

                string description = ability.GetDescription();
                description = AddAbilityIndexToStatusLinks(description, i);

                if (!string.IsNullOrEmpty(description))
                    textBuilder.AppendLine(description);

                if (ability is HealAbilitySO healAbility)
                {
                    textBuilder.AppendLine(
                        $"Heal: {healAbility.GetHealAmount()} | Range: {ability.GetRange()}"
                    );
                }
                else
                {
                    int damage = ability.GetDamage();
                    int range = ability.GetRange();

                    if (activeUnit != null)
                    {
                        damage = activeUnit.GetEffectiveDamage(ability);
                        range = activeUnit.GetEffectiveRange(ability);
                    }

                    float criticalChance = ability.GetCriticalChance();

                    textBuilder.AppendLine(
        $"<link=\"damage_{i}\">Damage</link>: {damage} | Range: {range} | " +
        $"<link=\"status_crit_{i}\">Crit</link>: " +
        $"{criticalChance:0.#}%"
    );
                }

                // CHAIN LIGHTNING

                if (ability is ChainLightning chainLightning)
                {
                    GameObject userObject =
                        activeUnit != null
                            ? activeUnit.gameObject
                            : null;

                    int effectiveBounces =
                        chainLightning.GetEffectiveMaxJumps(userObject);

                    int detectionRange =
                        chainLightning.GetEffectiveBounceRangeForDisplay(userObject);

                    textBuilder.AppendLine($"Bounces: {effectiveBounces}");

                    string detectionText = detectionRange < 0
                        ? "Unlimited"
                        : $"{detectionRange} tiles";

                    textBuilder.AppendLine($"Bounce Detection: {detectionText}");
                }
                else if (ability is BombAttack bombAttack)
                {
                    int effectiveRadius =
                        bombAttack.GetEffectiveExplosionRadius(
                            activeUnit != null
                                ? activeUnit.gameObject
                                : null
                        );

                    if (activeUnit != null &&
                        UpdateManager.Instance != null)
                    {
                        effectiveRadius +=
                            UpdateManager.Instance.GetPlayerRingBonus(
                                activeUnit.gameObject,
                                RingStat.ExplosionSize
                            );
                    }

                    textBuilder.AppendLine($"Blast Radius: {effectiveRadius}");
                }
                else if (ability is ArrowAttack arrowAttack)
                {
                    int penetration = arrowAttack.GetMaxTargets();

                    if (activeUnit != null)
                    {
                        turretbehav turret =
                            FindTurretBehaviour(activeUnit.gameObject);

                        if (turret != null)
                            penetration += turret.GetChainLightningMaxTargetsBonus();
                    }

                    textBuilder.AppendLine($"Penetration: {penetration}");
                }

                int usesPerTurn = ability.GetUsesPerTurn();
                string usesText;

                if (usesPerTurn <= 0)
                {
                    usesText = "Unlimited";
                }
                else
                {
                    int remainingUses =
                        activeUnit != null
                            ? activeUnit.GetAbilityUsesRemaining(ability)
                            : usesPerTurn;

                    usesText = $"{remainingUses}/{usesPerTurn}";
                }

                string cooldownText;

                if (usesPerTurn <= 0)
                {
                    cooldownText = "None";
                }
                else
                {
                    int currentCooldown =
                        activeUnit != null
                            ? activeUnit.GetAbilityCooldown(ability)
                            : 0;

                    if (activeUnit == null ||
                        usesText == $"{usesPerTurn}/{usesPerTurn}")
                    {
                        cooldownText = "Ready";
                    }
                    else if (currentCooldown > 0)
                    {
                        cooldownText = $"Next: {currentCooldown}";
                    }
                    else
                    {
                        cooldownText = "Ready";
                    }
                }

                textBuilder.AppendLine(
                    $"Cooldown: {cooldownText} | Uses: {usesText}\n"
                );
            }
        }

        if (!hasAvailableAbilities)
            textBuilder.Append("<b>No Available Abilities</b>\n");

        AppendConditions(activeUnit);
        AppendLobsterWaterStatus(activeUnit);

        if (infoText != null)
        {
            string newText = textBuilder.ToString();

            if (newText != lastRenderedText)
            {
                lastRenderedText = newText;

                infoText.text = newText;
                infoText.ForceMeshUpdate();

                LayoutRebuilder.ForceRebuildLayoutImmediate(
                    infoText.rectTransform
                );
            }
        }

        UpdateCharacterIcon();
    }

    // ============================================================
    // FIND TURRET
    // ============================================================

    private turretbehav FindTurretBehaviour(GameObject user)
    {
        if (user == null)
            return null;

        if (cachedTurretOwner == user)
            return cachedTurret;

        cachedTurretOwner = user;

        cachedTurret = user.GetComponent<turretbehav>();

        if (cachedTurret == null)
            cachedTurret = user.GetComponentInParent<turretbehav>();

        if (cachedTurret == null)
            cachedTurret = user.GetComponentInChildren<turretbehav>();

        return cachedTurret;
    }

    // ============================================================
    // CHECK STUN
    // ============================================================

    private bool IsStunned(AttackUnit activeUnit)
    {
        if (!showStunText || activeUnit == null)
            return false;

        IconditionsPuller conditionsPuller =
            activeUnit.GetComponent<IconditionsPuller>();

        if (conditionsPuller == null)
            return false;

        List<string> conditions = conditionsPuller.GetConditions();

        if (conditions == null || conditions.Count == 0)
            return false;

        for (int i = 0; i < conditions.Count; i++)
        {
            string condition = conditions[i];

            if (string.IsNullOrEmpty(condition))
                continue;

            if (condition.IndexOf(
                "stun",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    // ============================================================
    // CHECK STEALTH
    // ============================================================

    private bool IsStealthed(AttackUnit activeUnit)
    {
        if (!showStealthText || activeUnit == null)
            return false;

        return BushBehav.IsHidden(activeUnit.gameObject);
    }

    // ============================================================
    // APPEND CONDITIONS
    // ============================================================

    private void AppendConditions(AttackUnit activeUnit)
    {
        if (!showConditions || activeUnit == null)
            return;

        IconditionsPuller conditionsPuller =
            activeUnit.GetComponent<IconditionsPuller>();

        if (conditionsPuller == null)
            return;

        List<string> conditions = conditionsPuller.GetConditions();

        if (conditions == null || conditions.Count == 0)
            return;

        bool hasOtherConditions = false;

        for (int i = 0; i < conditions.Count; i++)
        {
            string condition = conditions[i];

            if (string.IsNullOrEmpty(condition))
                continue;

            if (condition.IndexOf(
                "stun",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            hasOtherConditions = true;
            break;
        }

        if (!hasOtherConditions)
            return;

        string colorHex =
            ColorUtility.ToHtmlStringRGB(conditionColor);

        textBuilder.AppendLine();
        textBuilder.AppendLine($"<b>{conditionsHeader}</b>");

        for (int i = 0; i < conditions.Count; i++)
        {
            string condition = conditions[i];

            if (string.IsNullOrEmpty(condition))
                continue;

            if (condition.IndexOf(
                "stun",
                StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            textBuilder.AppendLine(
                $"<color=#{colorHex}>• {condition}</color>"
            );
        }

        textBuilder.AppendLine();
    }

    // ============================================================
    // STATUS LINK INDEX
    // ============================================================

    private string AddAbilityIndexToStatusLinks(
        string description,
        int abilityIndex)
    {
        if (string.IsNullOrEmpty(description))
            return description;

        return description
            .Replace(
                "<link=\"status_stun\">",
                $"<link=\"status_stun_{abilityIndex}\">"
            )
            .Replace(
                "<link=\"status_crit\">",
                $"<link=\"status_crit_{abilityIndex}\">"
            );
    }

    // ============================================================
    // CHARACTER ICON
    // ============================================================

    private void UpdateCharacterIcon()
    {
        if (characterIcon == null)
            return;

        Sprite newSprite = currentCharacterIcon;

        if (selectedAbility != null)
        {
            Sprite abilityIcon = selectedAbility.GetAbilityIcon();

            if (abilityIcon != null)
                newSprite = abilityIcon;
        }

        if (characterIcon.sprite == newSprite)
            return;

        characterIcon.sprite = newSprite;
        characterIcon.enabled = newSprite != null;

        if (newSprite != null)
            TriggerIconPop();
    }

    // ============================================================
    // HOVER
    // ============================================================

    private void CheckAbilityHover()
    {
        if (CombatUtility.IsPlayerInputLocked())
        {
            HideStatusTooltip();
            ClearAbilityHighlights();
            return;
        }

        if (infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
        {
            HideStatusTooltip();
            return;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        int linkIndex =
            TMP_TextUtilities.FindIntersectingLink(
                infoText,
                mousePosition,
                GetEventCamera()
            );

        if (linkIndex == -1)
        {
            if (lastLinkIndex != -1)
            {
                lastLinkIndex = -1;
                HideStatusTooltip();
                ClearAbilityHover();
            }

            return;
        }

        TMP_TextInfo textInfo = infoText.textInfo;

        if (linkIndex < 0 || linkIndex >= textInfo.linkCount)
        {
            HideStatusTooltip();
            return;
        }

        string linkId = textInfo.linkInfo[linkIndex].GetLinkID();

        // DAMAGE TYPE TOOLTIP
        // DAMAGE TYPE TOOLTIP
        if (linkId.StartsWith("damage_"))
        {
            // Only process when entering a different link.
            // Do NOT hide the tooltip every frame!
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;

                // Remove ability range highlights when hovering over Damage.
                ClearAbilityHover();

                string indexString =
                    linkId.Substring("damage_".Length);

                if (int.TryParse(indexString, out int abilityIndex))
                {
                    if (displayedCharacter != null)
                    {
                        List<AbilitySO> abilities =
                            displayedCharacter.GetAbilities();

                        if (abilities != null &&
                            abilityIndex >= 0 &&
                            abilityIndex < abilities.Count)
                        {
                            AbilitySO ability = abilities[abilityIndex];

                            if (ability != null && tooltipManager != null)
                            {
                                tooltipManager.ShowDamageTypeTooltip(
                                    ability.GetDamageType()
                                );
                            }
                        }
                    }
                }
            }

            return;
        }


        if (linkId.StartsWith("status_"))
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;

                ShowStatusTooltip(
                    linkId.Substring("status_".Length)
                );
            }

            return;
        }

        if (linkId.StartsWith("ability_"))
        {
            HideStatusTooltip();

            if (linkIndex == lastLinkIndex)
                return;

            lastLinkIndex = linkIndex;

            string indexString =
                linkId.Substring("ability_".Length);

            if (int.TryParse(indexString, out int abilityIndex))
            {
                if (abilityIndex != lastHoveredAbilityIndex)
                {
                    lastHoveredAbilityIndex = abilityIndex;
                    ShowAbilityRange(abilityIndex);
                }
            }
            else
            {
                ClearAbilityHover();
            }

            return;
        }

        HideStatusTooltip();
        ClearAbilityHover();
    }

    // ============================================================
    // POINTER OVER LINK
    // ============================================================

    public bool IsPointerOverAbilityLink() =>
        CheckLinkPrefix("ability_");

    public bool IsPointerOverStatusLink() =>
        CheckLinkPrefix("status_");

    private bool CheckLinkPrefix(string prefix)
    {
        if (CombatUtility.IsPlayerInputLocked())
            return false;

        if (infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
        {
            return false;
        }

        int linkIndex =
            TMP_TextUtilities.FindIntersectingLink(
                infoText,
                Mouse.current.position.ReadValue(),
                GetEventCamera()
            );

        if (linkIndex < 0 || linkIndex >= infoText.textInfo.linkCount)
            return false;

        return infoText.textInfo.linkInfo[linkIndex]
            .GetLinkID()
            .StartsWith(prefix);
    }

    // ============================================================
    // SELECT ABILITY UNDER MOUSE
    // ============================================================

    public bool TrySelectAbilityUnderMouse()
    {
        if (CombatUtility.IsPlayerInputLocked())
            return false;

        if (infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
        {
            return false;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();

        int linkIndex =
            TMP_TextUtilities.FindIntersectingLink(
                infoText,
                mousePosition,
                GetEventCamera()
            );

        if (linkIndex < 0 || linkIndex >= infoText.textInfo.linkCount)
            return false;

        string linkId =
            infoText.textInfo.linkInfo[linkIndex].GetLinkID();

        if (!linkId.StartsWith("ability_"))
            return false;

        string indexString =
            linkId.Substring("ability_".Length);

        if (!int.TryParse(indexString, out int abilityIndex))
            return true;

        SelectAbility(abilityIndex);

        return true;
    }

    // ============================================================
    // CAN SELECT ABILITIES
    // ============================================================

    private bool CanSelectAbilitiesForCurrentUnit()
    {
        if (CombatUtility.IsPlayerInputLocked())
            return false;

        if (UIManager.CurrentSelection == null)
            return false;

        AttackUnit attackUnit =
            UIManager.CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return false;

        Team team = attackUnit.GetTeam();

        return team == Team.Player || team == Team.Ally;
    }

    // ============================================================
    // CAN USE SELECTED ABILITY
    // ============================================================

    private bool CanUseSelectedAbility(AbilitySO ability)
    {
        if (ability == null ||
            UIManager.CurrentSelection == null ||
            CombatUtility.IsPlayerInputLocked())
        {
            return false;
        }

        if (!ability.CanUseDuringCurrentTime())
            return false;

        AttackUnit attackUnit =
            UIManager.CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return false;

        GameObject selectedObject = attackUnit.gameObject;

        if (!ability.CanUseAfterMovement(selectedObject))
            return false;

        int usesPerTurn = ability.GetUsesPerTurn();

        if (usesPerTurn <= 0)
            return true;

        return attackUnit.GetAbilityUsesRemaining(ability) > 0;
    }

    // ============================================================
    // SELECT ABILITY
    // ============================================================

    private bool SelectAbility(int abilityIndex)
    {
        if (CombatUtility.IsPlayerInputLocked() ||
            UIManager.CurrentSelection == null)
        {
            return false;
        }

        AttackUnit attackUnit =
            UIManager.CurrentSelection.GetAttackUnit();

        if (attackUnit == null)
            return false;

        Team team = attackUnit.GetTeam();

        if (team != Team.Player && team != Team.Ally)
            return false;

        CharacterSO character = attackUnit.GetCharacterData();

        if (character == null)
            return false;

        List<AbilitySO> abilities = character.GetAbilities();

        if (abilities == null ||
            abilityIndex < 0 ||
            abilityIndex >= abilities.Count)
        {
            return false;
        }

        AbilitySO ability = abilities[abilityIndex];

        if (ability == null || !CanUseSelectedAbility(ability))
            return false;

        selectedAbilityIndex = abilityIndex;
        selectedAbility = ability;

        UpdateCharacterIcon();

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayAbilitySelect();

        TriggerOpacityFlash();
        TriggerPulseBurst();

        RefreshCurrentSelection();

        if (CanvasJuiceManager.Instance != null)
            CanvasJuiceManager.Instance.MoveCameraToAbilityPosition();

        ShowAbilityRange(abilityIndex);

        return selectedAbility != null;
    }

    // ============================================================
    // SHOW ABILITY RANGE
    // ============================================================

    private void ShowAbilityRange(int abilityIndex)
    {
        if (CombatUtility.IsPlayerInputLocked())
        {
            ClearAbilityHighlights();
            return;
        }

        if (gridManager == null ||
            highlightManager == null ||
            UIManager.CurrentSelection == null)
        {
            ClearAbilityHighlights();
            return;
        }

        CharacterSO character =
            UIManager.CurrentSelection.GetCharacterData();

        List<AbilitySO> abilities = character?.GetAbilities();

        if (abilities == null ||
            abilityIndex < 0 ||
            abilityIndex >= abilities.Count)
        {
            ClearAbilityHighlights();
            return;
        }

        AbilitySO ability = abilities[abilityIndex];

        GameObject selectedObject =
            UIManager.CurrentSelection.gameObject;

        if (ability == null ||
            selectedObject == null ||
            !ability.CanUseDuringCurrentTime())
        {
            ClearAbilityHighlights();
            return;
        }

        bool isPlayerControlled = CanSelectAbilitiesForCurrentUnit();

        if (isPlayerControlled && !CanUseSelectedAbility(ability))
        {
            ClearAbilityHighlights();
            return;
        }

        List<Vector2Int> rangeTiles =
            ability.GetRangeTiles(gridManager, selectedObject);

        if (rangeTiles == null || rangeTiles.Count == 0)
        {
            ClearAbilityHighlights();
            return;
        }

        if (ability is HealAbilitySO)
            highlightManager.ShowHealTiles(rangeTiles, selectedObject);
        else
            highlightManager.ShowAbilityTiles(rangeTiles, selectedObject);

        highlightManager.SetCurrentAbility(ability);
    }

    // ============================================================
    // SELECTED ABILITY GETTERS
    // ============================================================

    public AbilitySO GetSelectedAbility()
    {
        return selectedAbility;
    }

    public int GetSelectedAbilityIndex()
    {
        return selectedAbilityIndex;
    }

    public bool HasSelectedAbility()
    {
        return selectedAbility != null;
    }

    // ============================================================
    // EVENT CAMERA
    // ============================================================

    private Camera GetEventCamera()
    {
        if (infoText == null)
            return null;

        if (cachedCanvas == null)
            cachedCanvas = infoText.canvas;

        if (cachedCanvas == null ||
            cachedCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            return null;
        }

        if (eventCamera == null)
            eventCamera = cachedCanvas.worldCamera;

        return eventCamera;
    }

    // ============================================================
    // STATUS TOOLTIP
    // ============================================================

    private void ShowStatusTooltip(string statusData)
    {
        if (tooltipManager == null || string.IsNullOrEmpty(statusData))
            return;

        if (statusData.Equals("water", StringComparison.OrdinalIgnoreCase))
        {
            tooltipManager.ShowStatusTooltip("water");
            return;
        }

        string[] parts = statusData.Split('_');

        if (parts.Length < 2)
        {
            tooltipManager.ShowStatusTooltip(statusData);
            return;
        }

        string statusId = parts[0];
        string abilityIndexString = parts[parts.Length - 1];

        if (!int.TryParse(abilityIndexString, out int abilityIndex))
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        if (displayedCharacter == null)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        List<AbilitySO> abilities = displayedCharacter.GetAbilities();

        if (abilities == null ||
            abilityIndex < 0 ||
            abilityIndex >= abilities.Count)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        AbilitySO ability = abilities[abilityIndex];

        if (ability == null)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        float stunChance = 0f;
        int stunDuration = 1;
        float critDamageBonus = 0f;

        if (statusId.Equals("stun", StringComparison.OrdinalIgnoreCase) &&
            ability is ChainLightning chainLightning)
        {
            AttackUnit activeUnit =
                UIManager.CurrentSelection?.GetAttackUnit();

            GameObject userObject =
                activeUnit != null
                    ? activeUnit.gameObject
                    : null;

            stunChance =
                chainLightning.GetEffectiveStunPercentage(userObject);

            stunDuration = chainLightning.GetStunDuration();
        }

        if (statusId.Equals("crit", StringComparison.OrdinalIgnoreCase))
        {
            critDamageBonus = ability.GetCriticalDamageBonus();
        }

        tooltipManager.ShowStatusTooltip(
            statusId,
            stunChance,
            stunDuration,
            critDamageBonus
        );
    }

    private void HideStatusTooltip()
    {
        tooltipManager?.HideTooltip();
    }

    // ============================================================
    // CLEAR ABILITY HOVER
    // ============================================================

    private void ClearAbilityHover()
    {
        lastHoveredAbilityIndex = -1;

        if (selectedAbility != null &&
            CanSelectAbilitiesForCurrentUnit())
        {
            ShowAbilityRange(selectedAbilityIndex);
        }
        else
        {
            ClearAbilityHighlights();
        }
    }

    private void ClearAbilityHighlights()
    {
        highlightManager?.ClearAbilityRange();
    }

    // ============================================================
    // CLEAR SELECTED ABILITY - ENEMY TURN
    // ============================================================

    public void ClearSelectedAbilityForEnemyTurn()
    {
        selectedAbilityIndex = -1;
        selectedAbility = null;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        ClearAbilityHighlights();
        HideStatusTooltip();

        UpdateCharacterIcon();
        RefreshCurrentSelection();
    }

    // ============================================================
    // CLEAR SELECTED ABILITY
    // ============================================================

    public void ClearSelectedAbility()
    {
        selectedAbilityIndex = -1;
        selectedAbility = null;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        ClearAbilityHighlights();
        HideStatusTooltip();

        UpdateCharacterIcon();
        RefreshCurrentSelection();
    }

    // ============================================================
    // CLEAR INFO
    // ============================================================

    public void ClearInfo()
    {
        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        selectedAbilityIndex = -1;
        selectedAbility = null;

        currentCharacterIcon = null;
        displayedCharacter = null;

        lastStealthState = false;
        lastWaterState = false;
        hasWaterState = false;

        lastStatusCheckedUnit = null;

        cachedLobsterUnit = null;
        cachedLobsterBrain = null;

        cachedTurretOwner = null;
        cachedTurret = null;

        lastRenderedText = string.Empty;

        if (iconPopCoroutine != null)
        {
            StopCoroutine(iconPopCoroutine);
            iconPopCoroutine = null;
        }

        if (characterIcon != null)
        {
            characterIcon.sprite = null;
            characterIcon.enabled = false;
            characterIcon.rectTransform.localScale = initialCharacterIconScale;
        }

        ClearAbilityHighlights();
        HideStatusTooltip();

        if (infoText != null)
            infoText.text = string.Empty;
    }
}
