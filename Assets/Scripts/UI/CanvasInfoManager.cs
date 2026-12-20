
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
    private string lastConditionSnapshot = "";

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
        StatusEffectManager.OnEffectsChanged += HandleStatusEffectsChanged;

        if (abilityActions == null || abilityCallbacks == null)
            return;

        for (int i = 0; i < abilityActions.Length; i++)
            RegisterInputAction(abilityActions[i], abilityCallbacks[i]);
    }

    private void OnDisable()
    {
        AttackUnit.OnAbilityUsed -= HandleAbilityUsed;
        UnitMoveBrain.OnMovementActionsChanged -= HandleMovementActionsChanged;
        StatusEffectManager.OnEffectsChanged -= HandleStatusEffectsChanged;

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
            lastConditionSnapshot = "";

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

        CheckConditionChanges();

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

                if (total > 0)
                {
                    movementText =
                        $" <link=\"movement_action\"><color=#{ColorUtility.ToHtmlStringRGB(movementAvailableColor)}>({remaining}/{total})</color></link>";
                }
            }
        }

        textBuilder.AppendLine(
            $"<link=\"character_name\"><size=120%><color={teamColor}><b>{character.characterName}</b></color></size></link>{movementText}");

     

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
                 $"<link=\"damage_{i}\">Damage: {damage}</link> | " +
                 $"<link=\"range_{i}\">Range: {range}</link> | " +
                 $"<link=\"status_crit_{i}\">Crit: {critChance:0.#}%</link>");
                }


                AppendSpecialAbilityInfo(ability, activeUnit);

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

                textBuilder.AppendLine($"CD: {cooldownText} | Charges: {usesText}");

                AppendBehaviours(ability, activeUnit, i);

                textBuilder.AppendLine();
            }
        }

        if (!hasAvailableAbilities)
            textBuilder.Append("<b>No Available Abilities</b>\n");


        UpdateInfoText();
        UpdateCharacterIcon();

        lastConditionSnapshot = BuildConditionSnapshot(activeUnit);
    }

    // ---------------------------------------------------------
    // CONDITION REFRESH
    // ---------------------------------------------------------

    private void HandleStatusEffectsChanged(AttackUnit changedUnit)
    {
        if (changedUnit == null ||
            changedUnit != UIManager.CurrentSelection?.GetAttackUnit())
            return;

        bool conditionsTooltipWasOpen =
            tooltipManager != null &&
            tooltipManager.IsShowingConditionsTooltip();

        CharacterSO character = changedUnit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);

        if (conditionsTooltipWasOpen)
            RefreshOpenConditionsTooltip(changedUnit);
    }

    private void CheckConditionChanges()
    {
        AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

        if (unit == null ||
            unit != displayedAttackUnit ||
            displayedCharacter == null)
            return;

        string currentSnapshot = BuildConditionSnapshot(unit);

        if (currentSnapshot == lastConditionSnapshot)
            return;

        bool conditionsTooltipWasOpen =
            tooltipManager != null &&
            tooltipManager.IsShowingConditionsTooltip();

        // Refresh the character UI when conditions are added, changed,
        // or expire.
        CharacterSO character = unit.GetCharacterData();

        if (character != null)
            RefreshCharacter(character);

        // Also refresh the open tooltip so expired conditions disappear.
        if (conditionsTooltipWasOpen)
            RefreshOpenConditionsTooltip(unit);
    }

    private void RefreshOpenConditionsTooltip(AttackUnit unit)
    {
        if (unit == null || tooltipManager == null)
            return;

        List<StatusEffectManager.ActiveEffect> effects =
            CollectStatusEffects(unit);

        List<string> otherConditions =
            CollectPullerConditions(unit);

        tooltipManager.ShowConditionsTooltip(effects, otherConditions);
        tooltipManager.SetTooltip1MovementFrozen(true);
    }

    private string BuildConditionSnapshot(AttackUnit unit)
    {
        if (unit == null)
            return "";

        List<string> conditions = CollectConditions(unit);

        if (conditions == null || conditions.Count == 0)
            return "";

        return string.Join("\u001f", conditions);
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

    private void AppendSpecialAbilityInfo(AbilitySO ability, AttackUnit activeUnit)
    {
        if (ability != null)
            ability.AppendTooltipLines(textBuilder, activeUnit);
    }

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

    // ---------------------------------------------------------
    // CONDITION COLLECTION
    // ---------------------------------------------------------

    private List<string> CollectConditions(AttackUnit unit)
    {
        if (unit == null)
            return null;

        List<string> combined = new List<string>();
        HashSet<string> uniqueConditions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IconditionsPuller[] pullers =
            unit.GetComponents<IconditionsPuller>();

        for (int i = 0; i < pullers.Length; i++)
        {
            List<string> lines = pullers[i].GetConditions();

            if (lines == null)
                continue;

            for (int j = 0; j < lines.Count; j++)
            {
                string line = lines[j];

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (uniqueConditions.Add(line))
                    combined.Add(line);
            }
        }

        if (unit.StatusEffects != null)
        {
            List<string> statusEffectLabels = new List<string>();

            StatusEffectManager.AppendConditionLabels(
                unit.gameObject,
                statusEffectLabels);

            for (int i = 0; i < statusEffectLabels.Count; i++)
            {
                string line = statusEffectLabels[i];

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (uniqueConditions.Add(line))
                    combined.Add(line);
            }
        }

        return combined;
    }

    private List<string> CollectPullerConditions(AttackUnit unit)
    {
        List<string> result = new List<string>();

        if (unit == null)
            return result;

        HashSet<string> statusEffectLabels =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        List<string> generatedLabels = new List<string>();

        StatusEffectManager.AppendConditionLabels(
            unit.gameObject,
            generatedLabels);

        for (int i = 0; i < generatedLabels.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(generatedLabels[i]))
                statusEffectLabels.Add(generatedLabels[i]);
        }

        HashSet<string> uniqueConditions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        IconditionsPuller[] pullers =
            unit.GetComponents<IconditionsPuller>();

        for (int i = 0; i < pullers.Length; i++)
        {
            List<string> lines = pullers[i].GetConditions();

            if (lines == null)
                continue;

            for (int j = 0; j < lines.Count; j++)
            {
                string line = lines[j];

                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (statusEffectLabels.Contains(line))
                    continue;

                if (uniqueConditions.Add(line))
                    result.Add(line);
            }
        }

        return result;
    }

    private List<StatusEffectManager.ActiveEffect> CollectStatusEffects(AttackUnit unit)
    {
        List<StatusEffectManager.ActiveEffect> result =
            new List<StatusEffectManager.ActiveEffect>();

        if (unit == null || unit.StatusEffects == null)
            return result;

        IReadOnlyList<StatusEffectManager.ActiveEffect> effects =
            unit.StatusEffects.GetActiveEffects();

        if (effects == null)
            return result;

        for (int i = 0; i < effects.Count; i++)
        {
            StatusEffectManager.ActiveEffect entry = effects[i];

            if (entry == null || entry.effect == null)
                continue;

            result.Add(entry);
        }

        return result;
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
    if (unit == null)
        return;

    bool hasPassives = false;
    bool hasConditions = false;

    if (showPassiveNames)
    {
        PassiveManager manager = GetPassiveManager(unit);
        List<PassiveSO> passives =
            manager != null ? manager.GetPassives() : null;

        hasPassives = passives != null && passives.Count > 0;
    }

    if (showConditions)
    {
        List<string> conditions = CollectConditions(unit);

        if (conditions != null)
        {
            for (int i = 0; i < conditions.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(conditions[i]))
                {
                    hasConditions = true;
                    break;
                }
            }
        }
    }

    if (!hasPassives && !hasConditions)
        return;

    if (hasPassives)
        textBuilder.Append("<link=\"perks\"><b>PERKS</b></link>");

    if (hasPassives && hasConditions)
        textBuilder.Append("  |  ");

    if (hasConditions)
        textBuilder.Append(
            $"<link=\"conditions\"><b>{conditionsHeader.ToUpper()}</b></link>");

    textBuilder.AppendLine();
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

    // ---------------------------------------------------------
    // CONDITION LINK
    // ---------------------------------------------------------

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
            if (!string.IsNullOrWhiteSpace(conditions[i]))
            {
                hasConditions = true;
                break;
            }
        }

        if (!hasConditions)
            return;

        string color = ColorUtility.ToHtmlStringRGB(conditionColor);

        textBuilder.AppendLine();
        textBuilder.AppendLine(
            $"<link=\"conditions\"><color=#{color}><u><b>[Condition]</b></u></color></link>");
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
            if (tooltipManager != null &&
                tooltipManager.IsPointerOverPerkListTooltip())
            {
                tooltipManager.SetTooltip1MovementFrozen(true);
                return;
            }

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

                tooltipManager?.HideTooltip();
                tooltipManager?.HideSecondTooltip();

                tooltipManager?.ShowSecondTooltip("<b>Movement Action</b>");
            }

            return;
        }

        // CHARACTER NAME TOOLTIP
        if (linkId == "character_name")
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (displayedAttackUnit != null)
                {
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

        // PERKS HEADER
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

                    tooltipManager?.SetTooltip1MovementFrozen(false);
                    tooltipManager?.HideSecondTooltip();
                    tooltipManager?.ShowPassivesTooltip(passives);
                    tooltipManager?.SetTooltip1MovementFrozen(true);
                }
            }
            else
            {
                tooltipManager?.SetTooltip1MovementFrozen(true);
            }

            return;
        }

        // CONDITIONS HEADER
        if (linkId == "conditions")
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (displayedAttackUnit != null)
                {
                    List<StatusEffectManager.ActiveEffect> effects =
                        CollectStatusEffects(displayedAttackUnit);

                    List<string> otherConditions =
                        CollectPullerConditions(displayedAttackUnit);

                    tooltipManager?.SetTooltip1MovementFrozen(false);
                    tooltipManager?.HideSecondTooltip();

                    tooltipManager?.ShowConditionsTooltip(
                        effects,
                        otherConditions);

                    tooltipManager?.SetTooltip1MovementFrozen(true);
                }
            }
            else
            {
                tooltipManager?.SetTooltip1MovementFrozen(true);
            }

            return;
        }

        // DAMAGE TOOLTIP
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

        // RANGE / ATTACK TYPE TOOLTIP
        if (linkId.StartsWith("range_"))
        {
            if (linkIndex != lastLinkIndex)
            {
                lastLinkIndex = linkIndex;
                ClearAbilityHover();

                if (int.TryParse(linkId.Substring(6), out int index) &&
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

                        tooltipManager?.ShowSecondAttackTypeTooltip(
                            abilities[index].GetAttackType());
                    }
                }
            }

            return;
        }


        // BEHAVIOUR LIST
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
                    tooltipManager?.ShowBehavioursTooltip(behaviours);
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

        // STATUS TOOLTIP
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

        if (statusId.Equals("stun", StringComparison.OrdinalIgnoreCase))
        {
            AttackUnit unit = UIManager.CurrentSelection?.GetAttackUnit();

            if (ability.TryGetStunInfo(
                    unit != null ? unit.gameObject : null,
                    out float chance,
                    out int duration))
            {
                stunChance = chance;
                stunDuration = duration;
            }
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
        lastConditionSnapshot = "";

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
