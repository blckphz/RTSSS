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

    [Tooltip("Colour of the [Behaviour] link under an ability.")]
    [SerializeField] private Color behaviourColor = new Color(0.62f, 0.83f, 1f);

    // The behaviours of each ability on screen, by ability index.
    private readonly Dictionary<int, List<AbilityBehaviour>> displayedBehaviours =
        new Dictionary<int, List<AbilityBehaviour>>();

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

    [Header("Passive Display")]
    [SerializeField] private bool showPassiveNames = true;

    [Header("Movement Display")]
    [SerializeField] private bool showMovementActions = true;
    [SerializeField] private Color movementAvailableColor = new Color(0.3f, 1f, 0.5f);
    [SerializeField] private Color movementUnavailableColor = new Color(1f, 0.4f, 0.4f);

    [Header("Tooltips & Highlights")]
    [SerializeField] private tooltipManager tooltipManager;
    [SerializeField] private GridManager gridManager;
    [SerializeField] private GridHighlightManager highlightManager;

    private InputActionReference[] abilityActions;
    private Action<InputAction.CallbackContext>[] abilityCallbacks;

    private readonly StringBuilder textBuilder = new StringBuilder(2048);

    private int lastHoveredAbilityIndex = -1;
    private int lastLinkIndex = -1;
    private int selectedAbilityIndex = -1;

    private AbilitySO selectedAbility;
    private CharacterSO displayedCharacter;
    private AttackUnit displayedAttackUnit;
    private AttackUnit lastStatusCheckedUnit;

    private Sprite currentCharacterIcon;

    private Camera eventCamera;
    private Canvas cachedCanvas;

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


    private AttackUnit cachedMovementOwner;
    private UnitMoveBrain cachedMovementBrain;

    private void Awake()
    {
        SetupReferences();

        if (backgroundPulseObject != null)
        {
            backgroundPulseRect = backgroundPulseObject.GetComponent<RectTransform>();
            backgroundPulseGraphic = backgroundPulseObject.GetComponent<Graphic>();

            if (backgroundPulseRect != null)
                initialBackgroundScale = backgroundPulseRect.localScale;

            if (backgroundPulseGraphic != null)
                defaultOpacity = backgroundPulseGraphic.color.a;
        }

        if (characterIcon != null)
            initialCharacterIconScale = characterIcon.rectTransform.localScale;

        abilityActions = new[]
        {
            ability1Action, ability2Action, ability3Action,
            ability4Action, ability5Action, ability6Action,
            ability7Action, ability8Action, ability9Action
        };

        abilityCallbacks = new Action<InputAction.CallbackContext>[9];

        for (int i = 0; i < abilityCallbacks.Length; i++)
        {
            int index = i;
            abilityCallbacks[i] = _ => SelectAbility(index);
        }
    }

    private void OnEnable()
    {
        AttackUnit.OnAbilityUsed += HandleAbilityUsed;
        UnitMoveBrain.OnMovementActionsChanged += HandleMovementActionsChanged;

        if (abilityActions == null || abilityCallbacks == null)
            return;

        for (int i = 0; i < abilityActions.Length; i++)
            RegisterInputAction(abilityActions[i], abilityCallbacks[i]);
    }

    private void OnDisable()
    {
        AttackUnit.OnAbilityUsed -= HandleAbilityUsed;
        UnitMoveBrain.OnMovementActionsChanged -= HandleMovementActionsChanged;

        if (abilityActions != null && abilityCallbacks != null)
        {
            for (int i = 0; i < abilityActions.Length; i++)
                UnregisterInputAction(abilityActions[i], abilityCallbacks[i]);
        }

        StopAllUIAnimations();
        HideAllTooltips();
    }

    private void Update()
    {


        CheckAbilityHover();
        AnimateBackgroundPulse();

        AttackUnit activeUnit = UIManager.CurrentSelection?.GetAttackUnit();

        if (activeUnit != lastStatusCheckedUnit)
        {
            lastStatusCheckedUnit = activeUnit;
            hasWaterState = false;
            lastStealthState = false;
            cachedMovementOwner = null;
            cachedMovementBrain = null;

            if (activeUnit != null)
            {
                CharacterSO character = activeUnit.GetCharacterData();

                if (character != null)
                    RefreshCharacter(character);
            }
            else
            {
                displayedAttackUnit = null;
            }
        }

        CheckStealthDisplay();
        CheckWaterDisplay();

        if (selectedAbility != null &&
            !selectedAbility.CanUseDuringCurrentTime())
        {
            ClearSelectedAbility();
        }

        if (CombatUtility.IsPlayerInputLocked() && selectedAbility != null)
            ClearSelectedAbilityForEnemyTurn();
    }

    private void RegisterInputAction(
        InputActionReference reference,
        Action<InputAction.CallbackContext> callback)
    {
        if (reference?.action == null || callback == null)
            return;

        reference.action.performed += callback;
        reference.action.Enable();
    }

    private void UnregisterInputAction(
        InputActionReference reference,
        Action<InputAction.CallbackContext> callback)
    {
        if (reference?.action == null || callback == null)
            return;

        reference.action.performed -= callback;
        reference.action.Disable();
    }

    private void AnimateBackgroundPulse()
    {
        if (!enablePulse || backgroundPulseRect == null)
            return;

        float progress = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;
        progress = Mathf.SmoothStep(0f, 1f, progress);

        float targetScale = Mathf.Lerp(minPulseScale, maxPulseScale, progress);
        float offset = (targetScale - 1f) * currentPulseMultiplier;

        backgroundPulseRect.localScale =
            Vector3.Scale(initialBackgroundScale, Vector3.one * (1f + offset));
    }

    private void TriggerIconPop()
    {
        if (!enableIconPop || characterIcon == null)
            return;

        StopCoroutineIfRunning(ref iconPopCoroutine);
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

            float progress = Mathf.Clamp01(elapsed / iconPopDuration);
            float curve = iconPopCurve.Evaluate(progress);

            iconTransform.localScale =
                initialCharacterIconScale *
                Mathf.Lerp(1f, iconPopScale, curve);

            yield return null;
        }

        iconTransform.localScale = initialCharacterIconScale;
        iconPopCoroutine = null;
    }

    private void TriggerOpacityFlash()
    {
        if (backgroundPulseGraphic == null)
            return;

        StopCoroutineIfRunning(ref flashCoroutine);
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
            SetBackgroundOpacity(defaultOpacity);
            flashCoroutine = null;
            yield break;
        }

        float halfDuration = flashDuration * 0.5f;
        float elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / halfDuration));

            SetBackgroundOpacity(Mathf.Lerp(defaultOpacity, flashTargetOpacity, t));

            yield return null;
        }

        elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / halfDuration));

            SetBackgroundOpacity(Mathf.Lerp(flashTargetOpacity, defaultOpacity, t));

            yield return null;
        }

        SetBackgroundOpacity(defaultOpacity);
        flashCoroutine = null;
    }

    private void SetBackgroundOpacity(float opacity)
    {
        if (backgroundPulseGraphic == null)
            return;

        Color color = backgroundPulseGraphic.color;
        color.a = opacity;
        backgroundPulseGraphic.color = color;
    }

    private void TriggerPulseBurst()
    {
        StopCoroutineIfRunning(ref pulseLerpCoroutine);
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

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / halfDuration));

            currentPulseMultiplier =
                Mathf.Lerp(1f, selectionPulseMultiplier, t);

            yield return null;
        }

        elapsed = 0f;

        while (elapsed < halfDuration)
        {
            elapsed += Time.deltaTime;

            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / halfDuration));

            currentPulseMultiplier =
                Mathf.Lerp(selectionPulseMultiplier, 1f, t);

            yield return null;
        }

        currentPulseMultiplier = 1f;
        pulseLerpCoroutine = null;
    }

    private void StopCoroutineIfRunning(ref Coroutine coroutine)
    {
        if (coroutine == null)
            return;

        StopCoroutine(coroutine);
        coroutine = null;
    }

    private void StopAllUIAnimations()
    {
        StopCoroutineIfRunning(ref flashCoroutine);
        StopCoroutineIfRunning(ref pulseLerpCoroutine);
        StopCoroutineIfRunning(ref iconPopCoroutine);

        currentPulseMultiplier = 1f;

        SetBackgroundOpacity(defaultOpacity);

        if (backgroundPulseRect != null)
            backgroundPulseRect.localScale = initialBackgroundScale;

        if (characterIcon != null)
            characterIcon.rectTransform.localScale = initialCharacterIconScale;
    }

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
            backgroundPulseRect = backgroundPulseObject.GetComponent<RectTransform>();
            backgroundPulseGraphic = backgroundPulseObject.GetComponent<Graphic>();
        }
    }

    public void RefreshCurrentSelection()
    {
        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null)
            return;

        CharacterSO character = unit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    public void ShowCharacter(ICharacterHolder holder)
    {
        if (holder != null)
            ShowCharacter(holder.GetCharacterData());
    }

    public void ShowCharacter(CharacterSO character)
    {
        if (character == null)
            return;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        HideAllTooltips();

        AttackUnit activeUnit = UIManager.CurrentSelection?.GetAttackUnit();

        lastStatusCheckedUnit = activeUnit;

        if (activeUnit != null)
        {
            lastStealthState = IsStealthed(activeUnit);

            BossLobsterBrain lobster = GetLobsterBrain(activeUnit);
            lastWaterState = lobster != null && lobster.IsOnWater();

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

    private void RefreshCharacter(CharacterSO character)
    {
        if (character == null)
            return;

        displayedCharacter = character;
        currentCharacterIcon = character.icon;

        textBuilder.Clear();

        AttackUnit activeUnit = UIManager.CurrentSelection?.GetAttackUnit();
        displayedAttackUnit = activeUnit;

        string teamColor = "white";

        if (activeUnit != null)
        {
            teamColor = activeUnit.GetTeam() switch
            {
                Team.Enemy => "#FF4040",
                Team.Player => "#55BFFF",
                Team.Ally => "#55E68A",
                _ => "white"
            };
        }


        string movementText = string.Empty;

        if (showMovementActions && activeUnit != null)
        {
            UnitMoveBrain movementBrain = GetMovementBrain(activeUnit);

            if (movementBrain != null)
            {
                int remaining = Mathf.Max(0, movementBrain.GetStepsRemaining());
                int total = Mathf.Max(0, movementBrain.GetMoveActionsPerTurn());

                // Hide movement counter whenever total is 0.
                if (total > 0)
                {
                    movementText =
                        $" <link=\"movement_action\"><color=#{ColorUtility.ToHtmlStringRGB(movementAvailableColor)}>({remaining}/{total})</color></link>";
                }
            }
        }

        textBuilder.AppendLine(
            $"<link=\"character_name\"><size=120%><color={teamColor}><b>{character.characterName}</b></color></size></link>{movementText}");

        if (IsStunned(activeUnit))
        {
            textBuilder.AppendLine(
                $"<color=#{ColorUtility.ToHtmlStringRGB(stunColor)}><b>({stunText})</b></color>");
        }

        if (IsStealthed(activeUnit))
        {
            textBuilder.AppendLine(
                $"<color=#{ColorUtility.ToHtmlStringRGB(stealthColor)}><b>({stealthText})</b></color>");
        }

        AppendPassiveNames(activeUnit);

        textBuilder.AppendLine();
        textBuilder.AppendLine();

        List<AbilitySO> abilities = character.GetAbilities();

        if (selectedAbility != null && !selectedAbility.CanUseDuringCurrentTime())
            ResetSelectedAbilityState();

        bool hasAvailableAbilities = false;

        displayedBehaviours.Clear();

        if (abilities != null)
        {
            bool canSelectAbilities =
                !CombatUtility.IsPlayerInputLocked() &&
                activeUnit != null &&
                (activeUnit.GetTeam() == Team.Player ||
                 activeUnit.GetTeam() == Team.Ally);

            for (int i = 0; i < abilities.Count; i++)
            {
                AbilitySO ability = abilities[i];

                if (ability == null || !ability.CanUseDuringCurrentTime())
                    continue;

                hasAvailableAbilities = true;

                string selectedText = string.Empty;

                if (canSelectAbilities &&
                    selectedAbilityIndex == i &&
                    selectedAbility == ability)
                {
                    selectedText =
                        $" <color=#{ColorUtility.ToHtmlStringRGB(selectedAbilityColor)}><b>(Selected)</b></color>";
                }

                textBuilder.AppendLine(
                    $"<link=\"ability_{i}\"><color=yellow><u><b>{ability.GetAbilityName()}</b></u></color></link>{selectedText}");

                string description = AddAbilityIndexToStatusLinks(
                    ability.GetDescription(), i);

                if (!string.IsNullOrEmpty(description))
                    textBuilder.AppendLine(description);

                if (ability.TryGetCustomStatLine(
                        activeUnit,
                        out string customStatLine))
                {
                    textBuilder.AppendLine(customStatLine);
                }
                else
                {
                    int damage = activeUnit != null
                        ? activeUnit.GetEffectiveDamage(ability)
                        : ability.GetDamage();

                    int range = activeUnit != null
                        ? activeUnit.GetEffectiveRange(ability)
                        : ability.GetRange();

                    float critChance = ability.GetCriticalChance(
                        activeUnit != null ? activeUnit.gameObject : null);

                    textBuilder.AppendLine(
                        $"<link=\"damage_{i}\">Damage: {damage}</link> | Range: {range} | " +
                        $"<link=\"status_crit_{i}\">Crit: {critChance:0.#}%</link>");
                }

                AppendSpecialAbilityInfo(ability, activeUnit);
                AppendBehaviours(ability, activeUnit, i);

                int usesPerTurn = ability.GetUsesPerTurn();

                string usesText = usesPerTurn <= 0
                    ? "Unlimited"
                    : $"{(activeUnit != null ? activeUnit.GetAbilityUsesRemaining(ability) : usesPerTurn)}/{usesPerTurn}";

                string cooldownText = "None";

                if (usesPerTurn > 0)
                {
                    int cooldown = activeUnit != null
                        ? activeUnit.GetAbilityCooldown(ability)
                        : 0;

                    cooldownText = activeUnit == null ||
                                   usesText == $"{usesPerTurn}/{usesPerTurn}" ||
                                   cooldown <= 0
                        ? "Ready"
                        : $"Next: {cooldown}";
                }

                textBuilder.AppendLine($"Cooldown: {cooldownText} | Uses: {usesText}\n");
            }
        }

        if (!hasAvailableAbilities)
            textBuilder.Append("<b>No Available Abilities</b>\n");

        AppendConditions(activeUnit);
        AppendLobsterWaterStatus(activeUnit);

        UpdateInfoText();
        UpdateCharacterIcon();
    }

    // ---------------------------------------------------------
    // MOVEMENT DISPLAY
    // ---------------------------------------------------------

    private UnitMoveBrain GetMovementBrain(AttackUnit unit)
    {
        if (unit == null)
            return null;

        if (cachedMovementOwner == unit &&
            cachedMovementBrain != null)
        {
            return cachedMovementBrain;
        }

        cachedMovementOwner = unit;

        cachedMovementBrain =
            unit.GetComponent<UnitMoveBrain>()
            ?? unit.GetComponentInParent<UnitMoveBrain>()
            ?? unit.GetComponentInChildren<UnitMoveBrain>();

        return cachedMovementBrain;
    }

    private void HandleMovementActionsChanged(UnitMoveBrain movementBrain)
    {
        if (movementBrain == null)
            return;

        AttackUnit changedUnit =
            movementBrain.GetComponent<AttackUnit>()
            ?? movementBrain.GetComponentInParent<AttackUnit>()
            ?? movementBrain.GetComponentInChildren<AttackUnit>();

        if (changedUnit == null)
            return;

        AttackUnit selectedUnit =
            UIManager.CurrentSelection?.GetAttackUnit();

        if (selectedUnit != changedUnit)
            return;

        cachedMovementOwner = changedUnit;
        cachedMovementBrain = movementBrain;

        CharacterSO character = changedUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    private void ResetSelectedAbilityState()
    {
        selectedAbilityIndex = -1;
        selectedAbility = null;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        ClearAbilityHighlights();
        HideAllTooltips();
        UpdateCharacterIcon();
    }

    private void UpdateInfoText()
    {
        if (infoText == null)
            return;

        string newText = textBuilder.ToString();

        if (newText == lastRenderedText)
            return;

        lastRenderedText = newText;
        infoText.text = newText;
        infoText.ForceMeshUpdate();

        LayoutRebuilder.ForceRebuildLayoutImmediate(infoText.rectTransform);
    }

    // Each ability writes its own extra lines (bounces, blast radius,
    // penetration, ...). See AbilitySO.AppendTooltipLines.
    private void AppendSpecialAbilityInfo(AbilitySO ability, AttackUnit activeUnit)
    {
        if (ability != null)
            ability.AppendTooltipLines(textBuilder, activeUnit);
    }

    // A "[Behaviour]" link under the ability. Hovering it lists the
    // behaviour names in Tooltip 1 (like PERKS); hovering a name shows
    // what it does and its numbers in Tooltip 2.
    private void AppendBehaviours(AbilitySO ability, AttackUnit activeUnit, int abilityIndex)
    {
        if (ability == null)
            return;

        List<AbilityBehaviour> behaviours = new List<AbilityBehaviour>();

        ability.AddBehaviours(behaviours, activeUnit);

        if (behaviours.Count == 0)
            return;

        displayedBehaviours[abilityIndex] = behaviours;

        string color = ColorUtility.ToHtmlStringRGB(behaviourColor);

        textBuilder.AppendLine(
            $"<link=\"behaviours_{abilityIndex}\"><color=#{color}><u><b>[Behaviour]</b></u></color></link>");
    }

    // Conditions from the unit's own component plus its status effects.
    private List<string> CollectConditions(AttackUnit unit)
    {
        // Every component on the unit can add its own lines.
        IconditionsPuller[] pullers =
            unit.GetComponents<IconditionsPuller>();

        List<string> conditions = null;

        for (int i = 0; i < pullers.Length; i++)
        {
            List<string> lines = pullers[i].GetConditions();

            if (lines == null)
                continue;

            if (conditions == null)
                conditions = new List<string>();

            conditions.AddRange(lines);
        }

        if (unit.StatusEffects == null)
            return conditions;

        List<string> combined = conditions != null
            ? new List<string>(conditions)
            : new List<string>();

        StatusEffectManager.AppendConditionLabels(unit.gameObject, combined);

        return combined;
    }

    private BossLobsterBrain GetLobsterBrain(AttackUnit unit)
    {
        if (unit == null)
            return null;

        if (cachedLobsterUnit == unit)
            return cachedLobsterBrain;

        cachedLobsterUnit = unit;

        cachedLobsterBrain = unit.GetComponent<BossLobsterBrain>()
            ?? unit.GetComponentInParent<BossLobsterBrain>()
            ?? unit.GetComponentInChildren<BossLobsterBrain>();

        return cachedLobsterBrain;
    }

    private PassiveManager GetPassiveManager(AttackUnit unit)
    {
        if (unit == null)
            return null;

        return unit.GetComponent<PassiveManager>()
            ?? unit.GetComponentInParent<PassiveManager>()
            ?? unit.GetComponentInChildren<PassiveManager>();
    }

    // ---------------------------------------------------------
    // PERKS LABEL
    // ---------------------------------------------------------

    private void AppendPassiveNames(AttackUnit unit)
    {
        if (!showPassiveNames || unit == null)
            return;

        PassiveManager manager = GetPassiveManager(unit);
        List<PassiveSO> passives = manager != null ? manager.GetPassives() : null;

        if (passives == null || passives.Count == 0)
            return;

        // Plain text: no colour or underline.
        textBuilder.AppendLine("<link=\"perks\"><b>PERKS</b></link>");
    }

    private void AppendLobsterWaterStatus(AttackUnit unit)
    {
        if (!showWaterStatus || unit == null)
            return;

        BossLobsterBrain lobster = GetLobsterBrain(unit);

        if (lobster == null || !lobster.IsOnWater())
            return;

        textBuilder.AppendLine();
        textBuilder.AppendLine(
            $"<link=\"status_water\"><color=#{ColorUtility.ToHtmlStringRGB(waterStatusColor)}><u><b>{waterStatusText}</b></u></color></link>");
    }

    private void CheckStealthDisplay()
    {
        if (!showStealthText)
            return;

        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null)
        {
            lastStealthState = false;
            return;
        }

        bool state = IsStealthed(unit);

        if (state == lastStealthState)
            return;

        lastStealthState = state;

        CharacterSO character = unit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    private void CheckWaterDisplay()
    {
        if (!showWaterStatus)
            return;

        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null)
        {
            lastWaterState = false;
            hasWaterState = false;
            return;
        }

        BossLobsterBrain lobster = GetLobsterBrain(unit);
        bool state = lobster != null && lobster.IsOnWater();

        if (hasWaterState && state == lastWaterState)
            return;

        lastWaterState = state;
        hasWaterState = true;

        CharacterSO character = unit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }

    private bool IsStunned(AttackUnit unit)
    {
        if (!showStunText || unit == null)
            return false;

        List<string> conditions = CollectConditions(unit);

        if (conditions == null)
            return false;

        for (int i = 0; i < conditions.Count; i++)
        {
            if (!string.IsNullOrEmpty(conditions[i]) &&
                conditions[i].IndexOf("stun", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    private bool IsStealthed(AttackUnit unit)
    {
        return showStealthText &&
               unit != null &&
               (BushBehav.IsHidden(unit.gameObject) ||
                StatusEffectManager.HidesUnit(unit));
    }

    private void AppendConditions(AttackUnit unit)
    {
        if (!showConditions || unit == null)
            return;

        List<string> conditions = CollectConditions(unit);

        if (conditions == null || conditions.Count == 0)
            return;

        bool hasConditions = false;

        for (int i = 0; i < conditions.Count; i++)
        {
            string condition = conditions[i];

            if (string.IsNullOrEmpty(condition) ||
                condition.IndexOf("stun", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            hasConditions = true;
            break;
        }

        if (!hasConditions)
            return;

        string color = ColorUtility.ToHtmlStringRGB(conditionColor);

        textBuilder.AppendLine();
        textBuilder.AppendLine($"<b>{conditionsHeader}</b>");

        for (int i = 0; i < conditions.Count; i++)
        {
            string condition = conditions[i];

            if (string.IsNullOrEmpty(condition) ||
                condition.IndexOf("stun", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            textBuilder.AppendLine($"<color=#{color}>• {condition}</color>");
        }

        textBuilder.AppendLine();
    }

    private string AddAbilityIndexToStatusLinks(string description, int index)
    {
        if (string.IsNullOrEmpty(description))
            return description;

        return description
            .Replace("<link=\"status_stun\">", $"<link=\"status_stun_{index}\">")
            .Replace("<link=\"status_crit\">", $"<link=\"status_crit_{index}\">");
    }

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

    // ---------------------------------------------------------
    // HOVER DETECTION
    // ---------------------------------------------------------

    private void CheckAbilityHover()
    {
        if (infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
        {
            // Only close what the info panel opened, so tooltips of
            // other UI (the collected upgrade icons) stay open.
            if (lastLinkIndex != -1)
            {
                lastLinkIndex = -1;
                HideAllTooltips();
            }

            return;
        }

        int linkIndex = TMP_TextUtilities.FindIntersectingLink(
            infoText,
            Mouse.current.position.ReadValue(),
            GetEventCamera());

        if (linkIndex == -1)
        {
            // Keep Tooltip 1 open ONLY when displaying the PERKS list
            // and the mouse is physically over its background.
            if (tooltipManager != null &&
                tooltipManager.IsPointerOverPerkListTooltip())
            {
                tooltipManager.SetTooltip1MovementFrozen(true);
                return;
            }

            // Mouse has left the PERKS tooltip background.
            // Hide it and allow normal hover behaviour again.
            if (lastLinkIndex != -1)
            {
                lastLinkIndex = -1;
                HideAllTooltips();
                ClearAbilityHover();
            }

            return;
        }

        TMP_TextInfo textInfo = infoText.textInfo;

        if (linkIndex < 0 || linkIndex >= textInfo.linkCount)
            return;

        string linkId = textInfo.linkInfo[linkIndex].GetLinkID();


        // MOVEMENT ACTION TOOLTIP
        if (linkId == "movement_action")
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                // Close the PERKS / [Behaviour] list so the two
                // tooltips do not overlap.
                tooltipManager?.HideTooltip();
                tooltipManager?.HideSecondTooltip();

                tooltipManager?.ShowSecondTooltip("<b>Movement Action</b>");
            }

            return;
        }



        // CHARACTER NAME - DAY/NIGHT TOOLTIP
        // CHARACTER NAME - TEAM TOOLTIP
        if (linkId == "character_name")
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (displayedAttackUnit != null)
                {
                    // Close the PERKS list first: it sits right under
                    // the name and stayed open on top of this one.
                    tooltipManager?.HideTooltip();
                    tooltipManager?.HideSecondTooltip();

                    tooltipManager?.ShowSecondTooltip(
                        $"<b>{displayedAttackUnit.GetTeam()}</b>");
                }
                else
                {
                    HideAllTooltips();
                }
            }

            return;
        }

        // PERKS HEADER - SHOW PASSIVE NAMES IN TOOLTIP 1
        if (linkId == "perks")
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (displayedAttackUnit != null)
                {
                    PassiveManager manager =
                        GetPassiveManager(displayedAttackUnit);

                    List<PassiveSO> passives =
                        manager != null ? manager.GetPassives() : null;

                    // Make sure Tooltip 1 can position itself.
                    tooltipManager?.SetTooltip1MovementFrozen(false);

                    tooltipManager?.HideSecondTooltip();

                    // Display and position Tooltip 1 first.
                    tooltipManager?.ShowPassivesTooltip(passives);

                    // Freeze it only after it has been positioned.
                    tooltipManager?.SetTooltip1MovementFrozen(true);
                }
            }
            else
            {
                // Keep Tooltip 1 stationary while hovering PERKS.
                tooltipManager?.SetTooltip1MovementFrozen(true);
            }

            return;
        }

        // DAMAGE TOOLTIP - LABEL AND NUMBER
        if (linkId.StartsWith("damage_"))
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (int.TryParse(linkId.Substring(7), out int index) &&
                    displayedCharacter != null)
                {
                    List<AbilitySO> abilities =
                        displayedCharacter.GetAbilities();

                    if (abilities != null &&
                        index >= 0 &&
                        index < abilities.Count &&
                        abilities[index] != null)
                    {
                        tooltipManager?.SetTooltip1MovementFrozen(false);
                        tooltipManager?.HideSecondTooltip();

                        tooltipManager?.ShowDamageTypeTooltip(
                            abilities[index].GetDamageType());
                    }
                }
            }

            return;
        }

        // [BEHAVIOUR] - SHOW BEHAVIOUR NAMES IN TOOLTIP 1 (LIKE PERKS)
        if (linkId.StartsWith("behaviours_"))
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (int.TryParse(
                        linkId.Substring("behaviours_".Length),
                        out int abilityIndex) &&
                    displayedBehaviours.TryGetValue(
                        abilityIndex,
                        out List<AbilityBehaviour> behaviours))
                {
                    tooltipManager?.SetTooltip1MovementFrozen(false);
                    tooltipManager?.HideSecondTooltip();

                    // Display and position Tooltip 1 first.
                    tooltipManager?.ShowBehavioursTooltip(behaviours);

                    // Freeze it so the mouse can move onto the names.
                    tooltipManager?.SetTooltip1MovementFrozen(true);
                }
                else
                {
                    HideAllTooltips();
                }
            }
            else
            {
                tooltipManager?.SetTooltip1MovementFrozen(true);
            }

            return;
        }

        // STATUS TOOLTIP - CRIT LABEL AND NUMBER
        if (linkId.StartsWith("status_"))
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                tooltipManager?.SetTooltip1MovementFrozen(false);
                HideSecondTooltip();

                ShowStatusTooltip(linkId.Substring(7));
            }

            return;
        }

        // ABILITY HOVER
        if (linkId.StartsWith("ability_"))
        {
            HideAllTooltips();

            if (linkIndex == lastLinkIndex)
                return;

            lastLinkIndex = linkIndex;

            if (int.TryParse(linkId.Substring(8), out int index))
            {
                if (index != lastHoveredAbilityIndex)
                {
                    lastHoveredAbilityIndex = index;
                    ShowAbilityRange(index);
                }
            }
            else
            {
                ClearAbilityHover();
            }

            return;
        }

        HideAllTooltips();
        ClearAbilityHover();
    }

    public bool IsPointerOverAbilityLink() => CheckLinkPrefix("ability_");

    public bool IsPointerOverStatusLink() => CheckLinkPrefix("status_");

    private bool CheckLinkPrefix(string prefix)
    {
        if (CombatUtility.IsPlayerInputLocked() ||
            infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
            return false;

        int index = TMP_TextUtilities.FindIntersectingLink(
            infoText,
            Mouse.current.position.ReadValue(),
            GetEventCamera());

        return index >= 0 &&
               index < infoText.textInfo.linkCount &&
               infoText.textInfo.linkInfo[index].GetLinkID().StartsWith(prefix);
    }

    public bool TrySelectAbilityUnderMouse()
    {
        if (CombatUtility.IsPlayerInputLocked() ||
            infoText == null ||
            !infoText.gameObject.activeInHierarchy ||
            Mouse.current == null)
            return false;

        int index = TMP_TextUtilities.FindIntersectingLink(
            infoText,
            Mouse.current.position.ReadValue(),
            GetEventCamera());

        if (index < 0 || index >= infoText.textInfo.linkCount)
            return false;

        string linkId = infoText.textInfo.linkInfo[index].GetLinkID();

        if (!linkId.StartsWith("ability_"))
            return false;

        if (int.TryParse(linkId.Substring(8), out int abilityIndex))
            SelectAbility(abilityIndex);

        return true;
    }

    private bool CanSelectAbilitiesForCurrentUnit()
    {
        if (CombatUtility.IsPlayerInputLocked())
            return false;

        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null)
            return false;

        Team team = unit.GetTeam();

        return team == Team.Player || team == Team.Ally;
    }

    private bool CanUseSelectedAbility(AbilitySO ability)
    {
        if (ability == null ||
            !ability.CanUseDuringCurrentTime() ||
            CombatUtility.IsPlayerInputLocked())
            return false;

        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null ||
            !ability.CanUseAfterMovement(unit.gameObject))
            return false;

        int uses = ability.GetUsesPerTurn();

        return uses <= 0 || unit.GetAbilityUsesRemaining(ability) > 0;
    }

    private bool SelectAbility(int index)
    {
        if (CombatUtility.IsPlayerInputLocked())
            return false;

        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null)
            return false;

        Team team = unit.GetTeam();

        if (team != Team.Player && team != Team.Ally)
            return false;

        CharacterSO character = unit.GetCharacterData();
        List<AbilitySO> abilities = character?.GetAbilities();

        if (abilities == null || index < 0 || index >= abilities.Count)
            return false;

        AbilitySO ability = abilities[index];

        if (!CanUseSelectedAbility(ability))
            return false;

        selectedAbilityIndex = index;
        selectedAbility = ability;

        UpdateCharacterIcon();

        AudioFXManager.Instance?.PlayAbilitySelect();

        TriggerOpacityFlash();
        TriggerPulseBurst();

        RefreshCurrentSelection();

        CanvasJuiceManager.Instance?.MoveCameraToAbilityPosition();

        ShowAbilityRange(index);

        return selectedAbility != null;
    }

    private void ShowAbilityRange(int index)
    {
        if (CombatUtility.IsPlayerInputLocked() ||
            gridManager == null ||
            highlightManager == null ||
            UIManager.CurrentSelection == null)
        {
            ClearAbilityHighlights();
            return;
        }

        CharacterSO character = UIManager.CurrentSelection.GetCharacterData();
        List<AbilitySO> abilities = character?.GetAbilities();

        if (abilities == null || index < 0 || index >= abilities.Count)
        {
            ClearAbilityHighlights();
            return;
        }

        AbilitySO ability = abilities[index];
        GameObject selectedObject = UIManager.CurrentSelection.gameObject;

        if (ability == null ||
            selectedObject == null ||
            !ability.CanUseDuringCurrentTime())
        {
            ClearAbilityHighlights();
            return;
        }

        if (CanSelectAbilitiesForCurrentUnit() &&
            !CanUseSelectedAbility(ability))
        {
            ClearAbilityHighlights();
            return;
        }

        List<Vector2Int> tiles = ability.GetRangeTiles(gridManager, selectedObject);

        if (tiles == null || tiles.Count == 0)
        {
            ClearAbilityHighlights();
            return;
        }

        if (ability.IsHealing)
            highlightManager.ShowHealTiles(tiles, selectedObject);
        else
            highlightManager.ShowAbilityTiles(tiles, selectedObject);

        highlightManager.SetCurrentAbility(ability);
    }

    public AbilitySO GetSelectedAbility() => selectedAbility;

    public int GetSelectedAbilityIndex() => selectedAbilityIndex;

    public bool HasSelectedAbility() => selectedAbility != null;

    private Camera GetEventCamera()
    {
        if (infoText == null)
            return null;

        if (cachedCanvas == null)
            cachedCanvas = infoText.canvas;

        if (cachedCanvas == null ||
            cachedCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        if (eventCamera == null)
            eventCamera = cachedCanvas.worldCamera;

        return eventCamera;
    }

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

        if (!int.TryParse(parts[parts.Length - 1], out int index) ||
            displayedCharacter == null)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        List<AbilitySO> abilities = displayedCharacter.GetAbilities();

        if (abilities == null || index < 0 || index >= abilities.Count)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        AbilitySO ability = abilities[index];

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
            AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

            stunChance = chainLightning.GetEffectiveStunPercentage(
                unit != null ? unit.gameObject : null);

            stunDuration = chainLightning.GetStunDuration();
        }

        if (statusId.Equals("crit", StringComparison.OrdinalIgnoreCase))
        {
            AttackUnit critUnit = UIManager.CurrentSelection?.GetAttackUnit();

            critDamageBonus = ability.GetCriticalDamageBonus(
                critUnit != null ? critUnit.gameObject : null);
        }

        tooltipManager.ShowStatusTooltip(
            statusId,
            stunChance,
            stunDuration,
            critDamageBonus);
    }

    private void HideStatusTooltip()
    {
        tooltipManager?.HideTooltip();
    }

    private void HideSecondTooltip()
    {
        tooltipManager?.HideSecondTooltip();
    }
    private void HideAllTooltips()
    {
        tooltipManager?.HideAllTooltips();
        tooltipManager?.SetTooltip1MovementFrozen(false);
    }

    private void ClearAbilityHover()
    {
        lastHoveredAbilityIndex = -1;

        if (selectedAbility != null &&
            CanSelectAbilitiesForCurrentUnit())
            ShowAbilityRange(selectedAbilityIndex);
        else
            ClearAbilityHighlights();
    }

    private void ClearAbilityHighlights()
    {
        highlightManager?.ClearAbilityRange();
    }

    public void ClearSelectedAbilityForEnemyTurn()
    {
        ClearSelectedAbility();
    }

    public void ClearSelectedAbility()
    {
        selectedAbilityIndex = -1;
        selectedAbility = null;

        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        ClearAbilityHighlights();
        HideAllTooltips();

        UpdateCharacterIcon();
        RefreshCurrentSelection();
    }

    public void ClearInfo()
    {
        lastHoveredAbilityIndex = -1;
        lastLinkIndex = -1;

        selectedAbilityIndex = -1;
        selectedAbility = null;

        currentCharacterIcon = null;
        displayedCharacter = null;
        displayedAttackUnit = null;

        lastStealthState = false;
        lastWaterState = false;
        hasWaterState = false;

        lastStatusCheckedUnit = null;

        cachedLobsterUnit = null;
        cachedLobsterBrain = null;

        cachedMovementOwner = null;
        cachedMovementBrain = null;

        lastRenderedText = string.Empty;

        StopCoroutineIfRunning(ref iconPopCoroutine);

        if (characterIcon != null)
        {
            characterIcon.sprite = null;
            characterIcon.enabled = false;
            characterIcon.rectTransform.localScale = initialCharacterIconScale;
        }

        ClearAbilityHighlights();
        HideAllTooltips();

        if (infoText != null)
            infoText.text = string.Empty;
    }

    private void HandleAbilityUsed(AttackUnit attackUnit, AbilitySO ability)
    {
        if (attackUnit == null ||
            UIManager.CurrentSelection == null ||
            UIManager.CurrentSelection.GetAttackUnit() != attackUnit)
            return;

        CharacterSO character = attackUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);
    }
}