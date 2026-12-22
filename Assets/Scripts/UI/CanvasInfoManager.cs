using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// The unit info panel: name, perks / conditions, and every ability
// with its numbers. Ability names are links: hover shows the range,
// click (or 1-9) selects. The other links open tooltips.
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

    // A hero's ability was picked in the info panel (the tutorial
    // listens to this).
    public static event Action<AttackUnit, AbilitySO> AbilitySelected;

    private readonly Dictionary<int, List<AbilityBehaviour>> displayedBehaviours =
        new Dictionary<int, List<AbilityBehaviour>>();

    private InputActionReference[] abilityActions;
    private Action<InputAction.CallbackContext>[] abilityCallbacks;

    private readonly StringBuilder textBuilder = new StringBuilder(2048);

    private int lastHoveredAbilityIndex = -1;
    private int lastLinkIndex = -1;

    // A list tooltip (perks, conditions, behaviours) opens beside the
    // mouse, with a gap. It used to close the moment the mouse left the
    // link, so it could never be reached. It now waits this long.
    private const float ListTooltipGrace = 0.45f;
    private bool listTooltipOpen;
    private float leftListLinkTime = -1f;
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

    private AttackUnit cachedMovementOwner;
    private UnitMoveBrain cachedMovementBrain;

    private static AttackUnit SelectedUnit => UIManager.CurrentSelection?.GetAttackUnit();

    // ---------------------------------------------------------------
    // Lifetime

    private void Awake()
    {
        SetupReferences();

        if (backgroundPulseRect != null)
            initialBackgroundScale = backgroundPulseRect.localScale;

        if (backgroundPulseGraphic != null)
            defaultOpacity = backgroundPulseGraphic.color.a;

        if (characterIcon != null)
            initialCharacterIconScale = characterIcon.rectTransform.localScale;

        abilityActions = new[]
        {
            ability1Action, ability2Action, ability3Action,
            ability4Action, ability5Action, ability6Action,
            ability7Action, ability8Action, ability9Action
        };

        abilityCallbacks = new Action<InputAction.CallbackContext>[abilityActions.Length];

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
        DayNightManager.Changed += HandleDayNightChanged;

        for (int i = 0; abilityActions != null && i < abilityActions.Length; i++)
        {
            InputAction action = abilityActions[i]?.action;

            if (action == null)
                continue;

            action.performed += abilityCallbacks[i];
            action.Enable();
        }
    }

    private void OnDisable()
    {
        AttackUnit.OnAbilityUsed -= HandleAbilityUsed;
        UnitMoveBrain.OnMovementActionsChanged -= HandleMovementActionsChanged;
        StatusEffectManager.OnEffectsChanged -= HandleStatusEffectsChanged;
        DayNightManager.Changed -= HandleDayNightChanged;

        for (int i = 0; abilityActions != null && i < abilityActions.Length; i++)
        {
            InputAction action = abilityActions[i]?.action;

            if (action == null)
                continue;

            action.performed -= abilityCallbacks[i];
            action.Disable();
        }

        StopAllUIAnimations();
        HideAllTooltips();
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

    private void Update()
    {
        CheckAbilityHover();
        AnimateBackgroundPulse();

        AttackUnit activeUnit = SelectedUnit;

        if (activeUnit != lastStatusCheckedUnit)
        {
            lastStatusCheckedUnit = activeUnit;
            hasWaterState = false;
            lastStealthState = false;
            cachedMovementOwner = null;
            cachedMovementBrain = null;
            lastConditionSnapshot = "";

            if (activeUnit != null)
                RefreshUnit(activeUnit);
            else
                displayedAttackUnit = null;
        }

        CheckStealthDisplay();
        CheckWaterDisplay();
        CheckConditionChanges();

        if (selectedAbility != null && !selectedAbility.CanUseDuringCurrentTime())
            ClearSelectedAbility();

        if (CombatUtility.IsPlayerInputLocked() && selectedAbility != null)
            ClearSelectedAbilityForEnemyTurn();
    }

    // ---------------------------------------------------------------
    // Juice: background pulse, selection flash, icon pop

    private void AnimateBackgroundPulse()
    {
        if (!enablePulse || backgroundPulseRect == null)
            return;

        float progress = Mathf.SmoothStep(0f, 1f, (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f);
        float offset = (Mathf.Lerp(minPulseScale, maxPulseScale, progress) - 1f) * currentPulseMultiplier;

        backgroundPulseRect.localScale = initialBackgroundScale * (1f + offset);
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
        RectTransform iconTransform = characterIcon.rectTransform;

        for (float elapsed = 0f; iconPopDuration > 0f && elapsed < iconPopDuration;)
        {
            elapsed += Time.deltaTime;

            float curve = iconPopCurve.Evaluate(Mathf.Clamp01(elapsed / iconPopDuration));
            iconTransform.localScale = initialCharacterIconScale * Mathf.Lerp(1f, iconPopScale, curve);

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
        flashCoroutine = StartCoroutine(UpAndDown(
            t => SetBackgroundOpacity(Mathf.Lerp(defaultOpacity, flashTargetOpacity, t)),
            () => flashCoroutine = null));
    }

    private void TriggerPulseBurst()
    {
        StopCoroutineIfRunning(ref pulseLerpCoroutine);
        pulseLerpCoroutine = StartCoroutine(UpAndDown(
            t => currentPulseMultiplier = Mathf.Lerp(1f, selectionPulseMultiplier, t),
            () => pulseLerpCoroutine = null));
    }

    // 0 -> 1 over the first half of flashDuration, back to 0 over the
    // second half, eased; ends on 0.
    private IEnumerator UpAndDown(Action<float> apply, Action done)
    {
        float half = flashDuration * 0.5f;

        for (int pass = 0; half > 0f && pass < 2; pass++)
        {
            for (float elapsed = 0f; elapsed < half;)
            {
                elapsed += Time.deltaTime;

                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / half));
                apply(pass == 0 ? t : 1f - t);

                yield return null;
            }
        }

        apply(0f);
        done();
    }

    private void SetBackgroundOpacity(float opacity)
    {
        if (backgroundPulseGraphic == null)
            return;

        Color color = backgroundPulseGraphic.color;
        color.a = opacity;
        backgroundPulseGraphic.color = color;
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

    // ---------------------------------------------------------------
    // Showing a unit

    // Day / night bonuses, ranges and Day Only / Night Only abilities
    // change with the time: show them fresh.
    private void HandleDayNightChanged(DayNight dayNight)
    {
        if (selectedAbility != null && !selectedAbility.CanUseDuringCurrentTime())
            ClearSelectedAbility();

        RefreshCurrentSelection();
    }

    public void RefreshCurrentSelection()
    {
        RefreshUnit(SelectedUnit);
    }

    private void RefreshUnit(AttackUnit unit)
    {
        CharacterSO character = unit != null ? unit.GetCharacterData() : null;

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

        AttackUnit activeUnit = SelectedUnit;

        lastStatusCheckedUnit = activeUnit;

        // Any unit standing on special ground (On Water...).
        lastStealthState = activeUnit != null && IsStealthed(activeUnit);
        lastWaterState = activeUnit != null && IsOnSpecialTerrain(activeUnit);
        hasWaterState = activeUnit != null;

        RefreshCharacter(character);
    }

    private void RefreshCharacter(CharacterSO character)
    {
        if (character == null)
            return;

        displayedCharacter = character;
        currentCharacterIcon = character.icon;

        textBuilder.Clear();

        AttackUnit activeUnit = SelectedUnit;
        displayedAttackUnit = activeUnit;

        AppendHeader(character, activeUnit);

        if (selectedAbility != null && !selectedAbility.CanUseDuringCurrentTime())
            ResetSelectedAbilityState();

        displayedBehaviours.Clear();

        bool hasAvailableAbilities = false;
        List<AbilitySO> abilities = character.GetAbilities();

        bool canSelectAbilities =
            !CombatUtility.IsPlayerInputLocked() &&
            activeUnit != null &&
            IsPlayerSide(activeUnit.GetTeam());

        for (int i = 0; abilities != null && i < abilities.Count; i++)
        {
            AbilitySO ability = abilities[i];

            if (ability == null || !ability.CanUseDuringCurrentTime())
                continue;

            hasAvailableAbilities = true;

            bool selected = canSelectAbilities && selectedAbilityIndex == i && selectedAbility == ability;
            AppendAbility(ability, i, activeUnit, selected);
        }

        if (!hasAvailableAbilities)
            textBuilder.Append("<b>No Available Abilities</b>\n");

        UpdateInfoText();
        UpdateCharacterIcon();

        lastConditionSnapshot = BuildConditionSnapshot(activeUnit);
    }

    // Name (team colour), steps left, stealth, perks / conditions.
    private void AppendHeader(CharacterSO character, AttackUnit activeUnit)
    {
        string teamColor = activeUnit == null ? "white" : activeUnit.GetTeam() switch
        {
            Team.Enemy => "#FF4040",
            Team.Player => "#55BFFF",
            Team.Ally => "#55E68A",
            _ => "white"
        };

        string movementText = string.Empty;
        UnitMoveBrain movementBrain = showMovementActions ? GetMovementBrain(activeUnit) : null;

        if (movementBrain != null)
        {
            int remaining = Mathf.Max(0, movementBrain.GetStepsRemaining());
            int total = Mathf.Max(0, movementBrain.GetMoveActionsPerTurn());

            if (total > 0)
            {
                movementText =
                    $" <link=\"movement_action\"><color=#{Hex(movementAvailableColor)}>({remaining}/{total})</color></link>";
            }
        }

        string name = GameSession.Instance != null
            ? GameSession.Instance.DisplayName(character, activeUnit != null ? activeUnit.GetOwnerPlayer() : -1)
            : character.characterName;

        textBuilder.AppendLine(
            $"<link=\"character_name\"><size=120%><color={teamColor}><b>{name}</b></color></size></link>{movementText}");

        if (IsStealthed(activeUnit))
            textBuilder.AppendLine($"<color=#{Hex(stealthColor)}><b>({stealthText})</b></color>");

        AppendPassiveNames(activeUnit);

        textBuilder.AppendLine();
        textBuilder.AppendLine();
    }

    private void AppendAbility(AbilitySO ability, int i, AttackUnit activeUnit, bool selected)
    {
        string selectedText = selected
            ? $" <color=#{Hex(selectedAbilityColor)}><b>(Selected)</b></color>"
            : string.Empty;

        textBuilder.AppendLine(
            $"<link=\"ability_{i}\"><color=yellow><b>{ability.GetAbilityName()}</b></color></link>{selectedText}");

        string description = AddAbilityIndexToStatusLinks(ability.GetDescription(), i);

        if (!string.IsNullOrEmpty(description))
            textBuilder.AppendLine(description);

        if (ability.TryGetCustomStatLine(activeUnit, out string customStatLine))
        {
            textBuilder.AppendLine(customStatLine);
        }
        else
        {
            int damage = activeUnit != null ? activeUnit.GetEffectiveDamage(ability) : ability.GetDamage();
            int range = activeUnit != null ? activeUnit.GetEffectiveRange(ability) : ability.GetRange();
            float critChance = ability.GetCriticalChance(activeUnit != null ? activeUnit.gameObject : null);

            textBuilder.AppendLine(
                $"<link=\"damage_{i}\">Damage: {damage}</link> | " +
                $"<link=\"range_{i}\">Range: {range}</link> | " +
                $"<link=\"status_crit_{i}\">Crit: {critChance:0.#}%</link>");
        }

        ability.AppendTooltipLines(textBuilder, activeUnit);

        int usesPerTurn = ability.GetUsesPerTurn();
        string usesText = "Unlimited";
        string cooldownText = "None";

        if (usesPerTurn > 0)
        {
            int remaining = activeUnit != null ? activeUnit.GetAbilityUsesRemaining(ability) : usesPerTurn;
            int cooldown = activeUnit != null ? activeUnit.GetAbilityCooldown(ability) : 0;

            usesText = $"{remaining}/{usesPerTurn}";
            cooldownText = activeUnit == null || remaining == usesPerTurn || cooldown <= 0
                ? "Ready"
                : $"Next: {cooldown}";
        }

        textBuilder.AppendLine($"CD: {cooldownText} | Charges: {usesText}");

        AppendBehaviours(ability, activeUnit, i);

        textBuilder.AppendLine();
    }

    private void AppendBehaviours(AbilitySO ability, AttackUnit activeUnit, int abilityIndex)
    {
        List<AbilityBehaviour> behaviours = new List<AbilityBehaviour>();

        ability.AddBehaviours(behaviours, activeUnit);

        if (behaviours.Count == 0)
            return;

        displayedBehaviours[abilityIndex] = behaviours;

        textBuilder.AppendLine(
            $"<link=\"behaviours_{abilityIndex}\"><color=#{Hex(behaviourColor)}><b>[Behaviour]</b></color></link>");
    }

    // PERKS | CONDITIONS header links.
    private void AppendPassiveNames(AttackUnit unit)
    {
        if (unit == null)
            return;

        List<PassiveSO> passives = showPassiveNames ? GetPassiveManager(unit)?.GetPassives() : null;

        bool hasPassives = passives != null && passives.Count > 0;
        bool hasConditions = showConditions && CollectConditions(unit).Count > 0;

        if (!hasPassives && !hasConditions)
            return;

        if (hasPassives)
            textBuilder.Append("<link=\"perks\"><b>PERKS</b></link>");

        if (hasPassives && hasConditions)
            textBuilder.Append("  |  ");

        if (hasConditions)
            textBuilder.Append($"<link=\"conditions\"><b>{conditionsHeader.ToUpper()}</b></link>");

        textBuilder.AppendLine();
    }

    private static string Hex(Color color) => ColorUtility.ToHtmlStringRGB(color);

    private static bool IsPlayerSide(Team team) => team == Team.Player || team == Team.Ally;

    private string AddAbilityIndexToStatusLinks(string description, int index)
    {
        if (string.IsNullOrEmpty(description))
            return description;

        return description
            .Replace("<link=\"status_stun\">", $"<link=\"status_stun_{index}\">")
            .Replace("<link=\"status_crit\">", $"<link=\"status_crit_{index}\">");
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

    private void UpdateCharacterIcon()
    {
        if (characterIcon == null)
            return;

        Sprite abilityIcon = selectedAbility != null ? selectedAbility.GetAbilityIcon() : null;
        Sprite newSprite = abilityIcon != null ? abilityIcon : currentCharacterIcon;

        if (characterIcon.sprite == newSprite)
            return;

        characterIcon.sprite = newSprite;
        characterIcon.enabled = newSprite != null;

        if (newSprite != null)
            TriggerIconPop();
    }

    // ---------------------------------------------------------------
    // Redraw when the shown unit changes

    private void HandleAbilityUsed(AttackUnit attackUnit, AbilitySO ability)
    {
        if (attackUnit != null && SelectedUnit == attackUnit)
            RefreshUnit(attackUnit);
    }

    private void HandleStatusEffectsChanged(AttackUnit changedUnit)
    {
        if (changedUnit != null && changedUnit == SelectedUnit)
            RefreshUnitKeepingConditionsTooltip(changedUnit);
    }

    private void HandleMovementActionsChanged(UnitMoveBrain movementBrain)
    {
        if (movementBrain == null)
            return;

        AttackUnit changedUnit =
            movementBrain.GetComponent<AttackUnit>()
            ?? movementBrain.GetComponentInParent<AttackUnit>()
            ?? movementBrain.GetComponentInChildren<AttackUnit>();

        if (changedUnit == null || SelectedUnit != changedUnit)
            return;

        cachedMovementOwner = changedUnit;
        cachedMovementBrain = movementBrain;

        RefreshUnit(changedUnit);
    }

    // Conditions were added, changed or expired.
    private void CheckConditionChanges()
    {
        AttackUnit unit = SelectedUnit;

        if (unit == null || unit != displayedAttackUnit || displayedCharacter == null)
            return;

        if (BuildConditionSnapshot(unit) != lastConditionSnapshot)
            RefreshUnitKeepingConditionsTooltip(unit);
    }

    // Redraws, and refreshes an open conditions tooltip so expired
    // conditions disappear from it too.
    private void RefreshUnitKeepingConditionsTooltip(AttackUnit unit)
    {
        bool conditionsTooltipWasOpen =
            tooltipManager != null && tooltipManager.IsShowingConditionsTooltip();

        RefreshUnit(unit);

        if (conditionsTooltipWasOpen)
        {
            tooltipManager.ShowConditionsTooltip(CollectStatusEffects(unit), CollectPullerConditions(unit));
            tooltipManager.SetTooltip1MovementFrozen(true);
        }
    }

    private void CheckStealthDisplay()
    {
        if (!showStealthText)
            return;

        AttackUnit unit = SelectedUnit;
        bool state = unit != null && IsStealthed(unit);

        if (state == lastStealthState)
            return;

        lastStealthState = state;
        RefreshUnit(unit);
    }

    private void CheckWaterDisplay()
    {
        if (!showWaterStatus)
            return;

        AttackUnit unit = SelectedUnit;

        if (unit == null)
        {
            lastWaterState = false;
            hasWaterState = false;
            return;
        }

        bool state = IsOnSpecialTerrain(unit);

        if (hasWaterState && state == lastWaterState)
            return;

        lastWaterState = state;
        hasWaterState = true;

        RefreshUnit(unit);
    }

    // True when the unit stands on a terrain (On Water...). The
    // panel redraws when this changes so the status appears at once.
    private static bool IsOnSpecialTerrain(AttackUnit unit)
    {
        if (TerrainManager.IsOnAnyTerrain(unit))
            return true;

        // No TerrainManager in the scene: the tide's own water check,
        // for any unit (it used to ask the lobster boss only).
        return TideManager.IsUnitInWater(unit);
    }

    private bool IsStealthed(AttackUnit unit)
    {
        return showStealthText &&
               unit != null &&
               (BushBehav.IsHidden(unit.gameObject) || StatusEffectManager.HidesUnit(unit));
    }

    // ---------------------------------------------------------------
    // Conditions

    private static void AddUnique(List<string> lines, HashSet<string> seen, List<string> result, HashSet<string> skip = null)
    {
        if (lines == null)
            return;

        foreach (string line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || (skip != null && skip.Contains(line)))
                continue;

            if (seen.Add(line))
                result.Add(line);
        }
    }

    // Lines from IconditionsPuller components, then status effects.
    private List<string> CollectConditions(AttackUnit unit)
    {
        List<string> combined = new List<string>();

        if (unit == null)
            return combined;

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (IconditionsPuller puller in unit.GetComponents<IconditionsPuller>())
            AddUnique(puller.GetConditions(), seen, combined);

        if (unit.StatusEffects != null)
        {
            List<string> statusEffectLabels = new List<string>();
            StatusEffectManager.AppendConditionLabels(unit.gameObject, statusEffectLabels);
            AddUnique(statusEffectLabels, seen, combined);
        }

        return combined;
    }

    // Only the puller lines that aren't also a status effect (those
    // get their own rows in the conditions tooltip).
    private List<string> CollectPullerConditions(AttackUnit unit)
    {
        List<string> result = new List<string>();

        if (unit == null)
            return result;

        List<string> generatedLabels = new List<string>();
        StatusEffectManager.AppendConditionLabels(unit.gameObject, generatedLabels);

        HashSet<string> statusEffectLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (string label in generatedLabels)
        {
            if (!string.IsNullOrWhiteSpace(label))
                statusEffectLabels.Add(label);
        }

        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (IconditionsPuller puller in unit.GetComponents<IconditionsPuller>())
            AddUnique(puller.GetConditions(), seen, result, statusEffectLabels);

        return result;
    }

    private List<StatusEffectManager.ActiveEffect> CollectStatusEffects(AttackUnit unit)
    {
        List<StatusEffectManager.ActiveEffect> result = new List<StatusEffectManager.ActiveEffect>();
        IReadOnlyList<StatusEffectManager.ActiveEffect> effects = unit?.StatusEffects?.GetActiveEffects();

        if (effects == null)
            return result;

        foreach (StatusEffectManager.ActiveEffect entry in effects)
        {
            if (entry != null && entry.effect != null)
                result.Add(entry);
        }

        return result;
    }

    private string BuildConditionSnapshot(AttackUnit unit)
    {
        return unit == null ? "" : string.Join("\u001f", CollectConditions(unit));
    }

    private UnitMoveBrain GetMovementBrain(AttackUnit unit)
    {
        if (unit == null)
            return null;

        if (cachedMovementOwner == unit && cachedMovementBrain != null)
            return cachedMovementBrain;

        cachedMovementOwner = unit;
        cachedMovementBrain =
            unit.GetComponent<UnitMoveBrain>()
            ?? unit.GetComponentInParent<UnitMoveBrain>()
            ?? unit.GetComponentInChildren<UnitMoveBrain>();

        return cachedMovementBrain;
    }

    private PassiveManager GetPassiveManager(AttackUnit unit)
    {
        if (unit == null)
            return null;

        return unit.GetComponent<PassiveManager>()
            ?? unit.GetComponentInParent<PassiveManager>()
            ?? unit.GetComponentInChildren<PassiveManager>();
    }

    // ---------------------------------------------------------------
    // Links under the mouse

    private bool TryGetLinkUnderMouse(out int linkIndex, out string linkId)
    {
        linkIndex = -1;
        linkId = null;

        if (infoText == null || !infoText.gameObject.activeInHierarchy || Mouse.current == null)
            return false;

        linkIndex = TMP_TextUtilities.FindIntersectingLink(
            infoText,
            Mouse.current.position.ReadValue(),
            GetEventCamera());

        if (linkIndex < 0 || linkIndex >= infoText.textInfo.linkCount)
            return true;

        linkId = infoText.textInfo.linkInfo[linkIndex].GetLinkID();
        return true;
    }

    private static readonly string[] knownLinks =
    {
        "movement_action", "character_name", "perks", "conditions",
        "damage_", "range_", "behaviours_"
    };

    private static bool IsKnownLink(string linkId)
    {
        foreach (string known in knownLinks)
        {
            if (linkId.StartsWith(known))
                return true;
        }

        return false;
    }

    private void CheckAbilityHover()
    {
        // Over an open list tooltip: it owns the mouse. The info text under
        // it must not open other links (it used to swap the tooltip).
        if (listTooltipOpen && tooltipManager != null && tooltipManager.IsPointerOverPerkListTooltip())
        {
            leftListLinkTime = -1f;
            tooltipManager.SetTooltip1MovementFrozen(true);
            return;
        }

        if (!TryGetLinkUnderMouse(out int linkIndex, out string linkId))
        {
            if (lastLinkIndex != -1)
            {
                lastLinkIndex = -1;
                HideAllTooltips();
            }

            return;
        }

        if (linkIndex == -1)
        {
            // Give the mouse time to travel to the list tooltip.
            if (listTooltipOpen && lastLinkIndex != -1)
            {
                if (leftListLinkTime < 0f)
                    leftListLinkTime = Time.unscaledTime;

                if (Time.unscaledTime - leftListLinkTime < ListTooltipGrace)
                    return;
            }

            if (lastLinkIndex != -1)
            {
                listTooltipOpen = false;
                leftListLinkTime = -1f;
                lastLinkIndex = -1;
                HideAllTooltips();
                ClearAbilityHover();
            }

            return;
        }

        if (linkId == null)
            return;

        bool isNew = linkIndex != lastLinkIndex;
        leftListLinkTime = -1f;

        if (isNew)
            listTooltipOpen = linkId == "perks" || linkId == "conditions" || linkId.StartsWith("behaviours_");

        if (linkId.StartsWith("ability_"))
        {
            HideAllTooltips();

            if (!isNew)
                return;

            lastLinkIndex = linkIndex;

            if (!int.TryParse(linkId.Substring(8), out int index))
                ClearAbilityHover();
            else if (index != lastHoveredAbilityIndex)
            {
                lastHoveredAbilityIndex = index;
                ShowAbilityRange(index);
            }

            return;
        }

        if (linkId.StartsWith("status_"))
        {
            if (isNew)
            {
                lastLinkIndex = linkIndex;
                tooltipManager?.SetTooltip1MovementFrozen(false);
                HideSecondTooltip();
                ShowStatusTooltip(linkId.Substring(7));
            }

            return;
        }

        if (!IsKnownLink(linkId))
        {
            HideAllTooltips();
            ClearAbilityHover();
            return;
        }

        if (!isNew)
        {
            // The list tooltips stay put so the mouse can reach them.
            if (linkId == "perks" || linkId == "conditions" || linkId.StartsWith("behaviours_"))
                tooltipManager?.SetTooltip1MovementFrozen(true);

            return;
        }

        lastLinkIndex = linkIndex;
        ClearAbilityHover();

        if (tooltipManager == null)
            return;

        if (linkId == "movement_action")
        {
            tooltipManager.HideTooltip();
            tooltipManager.HideSecondTooltip();
            tooltipManager.ShowSecondTooltip("<b>Movement Action</b>");
        }
        else if (linkId == "character_name")
        {
            if (displayedAttackUnit == null)
            {
                HideAllTooltips();
                return;
            }

            tooltipManager.HideTooltip();
            tooltipManager.HideSecondTooltip();
            tooltipManager.ShowSecondTooltip($"<b>{displayedAttackUnit.GetTeam()}</b>");
        }
        else if (linkId == "perks" || linkId == "conditions")
        {
            if (displayedAttackUnit == null)
                return;

            tooltipManager.SetTooltip1MovementFrozen(false);
            tooltipManager.HideSecondTooltip();

            if (linkId == "perks")
                tooltipManager.ShowPassivesTooltip(GetPassiveManager(displayedAttackUnit)?.GetPassives());
            else
                tooltipManager.ShowConditionsTooltip(
                    CollectStatusEffects(displayedAttackUnit),
                    CollectPullerConditions(displayedAttackUnit));

            tooltipManager.SetTooltip1MovementFrozen(true);
        }
        else if (linkId.StartsWith("damage_") || linkId.StartsWith("range_"))
        {
            bool damage = linkId.StartsWith("damage_");
            AbilitySO ability = GetDisplayedAbility(linkId.Substring(damage ? 7 : 6));

            if (ability == null)
                return;

            tooltipManager.SetTooltip1MovementFrozen(false);
            tooltipManager.HideSecondTooltip();

            if (damage)
                tooltipManager.ShowDamageTypeTooltip(ability.GetDamageType());
            else
                tooltipManager.ShowSecondAttackTypeTooltip(ability.GetAttackType());
        }
        else if (int.TryParse(linkId.Substring("behaviours_".Length), out int abilityIndex) &&
                 displayedBehaviours.TryGetValue(abilityIndex, out List<AbilityBehaviour> behaviours))
        {
            tooltipManager.SetTooltip1MovementFrozen(false);
            tooltipManager.HideSecondTooltip();
            tooltipManager.ShowBehavioursTooltip(behaviours);
            tooltipManager.SetTooltip1MovementFrozen(true);
        }
        else
        {
            HideAllTooltips();
        }
    }

    private AbilitySO GetDisplayedAbility(string indexText)
    {
        List<AbilitySO> abilities = displayedCharacter?.GetAbilities();

        if (abilities == null || !int.TryParse(indexText, out int index) || index < 0 || index >= abilities.Count)
            return null;

        return abilities[index];
    }

    public bool IsPointerOverAbilityLink() => CheckLinkPrefix("ability_");

    public bool IsPointerOverStatusLink() => CheckLinkPrefix("status_");

    private bool CheckLinkPrefix(string prefix)
    {
        return !CombatUtility.IsPlayerInputLocked() &&
               TryGetLinkUnderMouse(out _, out string linkId) &&
               linkId != null &&
               linkId.StartsWith(prefix);
    }

    public bool TrySelectAbilityUnderMouse()
    {
        if (CombatUtility.IsPlayerInputLocked() ||
            !TryGetLinkUnderMouse(out _, out string linkId) ||
            linkId == null ||
            !linkId.StartsWith("ability_"))
        {
            return false;
        }

        if (int.TryParse(linkId.Substring(8), out int abilityIndex))
            SelectAbility(abilityIndex);

        return true;
    }

    private Camera GetEventCamera()
    {
        if (infoText == null)
            return null;

        if (cachedCanvas == null)
            cachedCanvas = infoText.canvas;

        if (cachedCanvas == null || cachedCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;

        if (eventCamera == null)
            eventCamera = cachedCanvas.worldCamera;

        return eventCamera;
    }

    // ---------------------------------------------------------------
    // Selecting abilities

    private bool CanSelectAbilitiesForCurrentUnit()
    {
        AttackUnit unit = SelectedUnit;

        return !CombatUtility.IsPlayerInputLocked() && unit != null && IsPlayerSide(unit.GetTeam());
    }

    private bool CanUseSelectedAbility(AbilitySO ability)
    {
        AttackUnit unit = SelectedUnit;

        if (ability == null ||
            !ability.CanUseDuringCurrentTime() ||
            CombatUtility.IsPlayerInputLocked() ||
            unit == null ||
            !ability.CanUseAfterMovement(unit.gameObject))
        {
            return false;
        }

        return ability.GetUsesPerTurn() <= 0 || unit.GetAbilityUsesRemaining(ability) > 0;
    }

    private bool SelectAbility(int index)
    {
        if (!CanSelectAbilitiesForCurrentUnit())
            return false;

        AttackUnit unit = SelectedUnit;
        List<AbilitySO> abilities = unit.GetCharacterData()?.GetAbilities();

        if (abilities == null || index < 0 || index >= abilities.Count)
            return false;

        AbilitySO ability = abilities[index];

        if (!CanUseSelectedAbility(ability))
            return false;

        selectedAbilityIndex = index;
        selectedAbility = ability;

        UpdateCharacterIcon();

        AudioFXManager.Instance?.PlayAbilitySelect();
        AbilitySelected?.Invoke(unit, ability);

        TriggerOpacityFlash();
        TriggerPulseBurst();

        RefreshCurrentSelection();

        CanvasJuiceManager.Instance?.MoveCameraToAbilityPosition();

        ShowAbilityRange(index);

        return selectedAbility != null;
    }

    private void ShowAbilityRange(int index)
    {
        HoverInfoTrigger selection = UIManager.CurrentSelection;
        List<AbilitySO> abilities = selection != null ? selection.GetCharacterData()?.GetAbilities() : null;

        AbilitySO ability = abilities != null && index >= 0 && index < abilities.Count
            ? abilities[index]
            : null;

        GameObject selectedObject = selection != null ? selection.gameObject : null;

        List<Vector2Int> tiles = null;

        if (!CombatUtility.IsPlayerInputLocked() &&
            gridManager != null &&
            highlightManager != null &&
            ability != null &&
            selectedObject != null &&
            ability.CanUseDuringCurrentTime() &&
            (!CanSelectAbilitiesForCurrentUnit() || CanUseSelectedAbility(ability)))
        {
            tiles = ability.GetRangeTiles(gridManager, selectedObject);
        }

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

    // Index of the selected ability in the character's list, -1 = none.
    public int SelectedAbilityIndex => selectedAbility != null ? selectedAbilityIndex : -1;

    public TMP_Text InfoText => infoText;

    // ---------------------------------------------------------------
    // Tooltips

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
        AbilitySO ability = GetDisplayedAbility(parts[parts.Length - 1]);

        if (ability == null)
        {
            tooltipManager.ShowStatusTooltip(statusId);
            return;
        }

        GameObject user = SelectedUnit != null ? SelectedUnit.gameObject : null;

        float stunChance = 0f;
        int stunDuration = 1;
        float critDamageBonus = 0f;

        if (statusId.Equals("stun", StringComparison.OrdinalIgnoreCase) &&
            ability.TryGetStunInfo(user, out float chance, out int duration))
        {
            stunChance = chance;
            stunDuration = duration;
        }

        if (statusId.Equals("crit", StringComparison.OrdinalIgnoreCase))
            critDamageBonus = ability.GetCriticalDamageBonus(user);

        tooltipManager.ShowStatusTooltip(statusId, stunChance, stunDuration, critDamageBonus);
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

        if (selectedAbility != null && CanSelectAbilitiesForCurrentUnit())
            ShowAbilityRange(selectedAbilityIndex);
        else
            ClearAbilityHighlights();
    }

    private void ClearAbilityHighlights()
    {
        highlightManager?.ClearAbilityRange();
    }

    // ---------------------------------------------------------------
    // Clearing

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

    public void ClearSelectedAbilityForEnemyTurn()
    {
        ClearSelectedAbility();
    }

    public void ClearSelectedAbility()
    {
        ResetSelectedAbilityState();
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
}
