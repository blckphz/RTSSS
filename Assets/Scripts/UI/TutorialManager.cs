using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The combat tutorial. Runs in the first fight of the first world when
// "Tutorial" is ticked in the main menu (GameSettings.TutorialEnabled).
//
// Steps, each one finished by doing it:
//   1. Place a hero           (drag a card from the hand onto the field)
//   2. Select a hero          (click one of your units)
//   3. Walk                   (click a lit tile)
//   4. Select an ability      (click one in the info panel)
//   5. Use the ability        (click a tile in its range)
//   6. End the turn           (press Next Round)
// Walking and the ability can be done in either order: the tutorial
// shows whichever of them is still left.
//
// The texts are in the inspector. The box is the "TutorialCanvas" in
// the scene: restyle it there.
public class TutorialManager : MonoBehaviour
{
    [System.Serializable]
    public class Step
    {
        public string title;
        [TextArea(2, 5)] public string text;
    }

    [Header("UI References")]
    [SerializeField] private RectTransform panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text progressText;

    [Header("Steps")]
    [SerializeField] private Step placeUnitStep = new Step
    {
        title = "Place your heroes",
        text = "Welcome to your first fight!\nDrag a hero card from your hand onto the field."
    };

    [SerializeField] private Step selectUnitStep = new Step
    {
        title = "Select a hero",
        text = "Click one of your heroes on the field to select them."
    };

    [SerializeField] private Step walkStep = new Step
    {
        title = "Walk",
        text = "The lit tiles show how far your hero can walk this turn.\nClick one of them to walk there."
    };

    [SerializeField] private Step selectAbilityStep = new Step
    {
        title = "Pick an ability",
        text = "Your hero's abilities are shown in the info panel.\nClick one to see where it can reach. Right-click puts it away."
    };

    [SerializeField] private Step useAbilityStep = new Step
    {
        title = "Use it",
        text = "The highlighted tiles show the ability's range.\nClick an enemy inside it to use the ability."
    };

    [SerializeField] private Step endTurnStep = new Step
    {
        title = "End your turn",
        text = "Nice hit! Use your other heroes the same way,\nthen press Next Round. After that, the enemies take their turn."
    };

    [SerializeField, TextArea(1, 3)] private string doneText = "That's it. Good luck!";

    [Header("Animation")]
    [SerializeField, Min(0.01f)] private float popDuration = 0.35f;
    [SerializeField, Min(0f)] private float doneDelay = 1.6f;

    private enum State { Waiting, PlaceUnit, SelectUnit, Walk, SelectAbility, UseAbility, EndTurn, Done }

    private const int StepCount = 6;

    // What the player has done so far.
    private bool placed;
    private bool walked;
    private bool abilityPicked;
    private bool abilityUsed;

    private State state = State.Waiting;
    private EncounterManager encounterManager;
    private LevelMapManager levelMapManager;
    private RoundManager roundManager;
    private UpgradeChoiceUI upgradeChoice;
    private Coroutine popRoutine;
    private Vector3 panelScale = Vector3.one;

    private void Awake()
    {
        if (panel != null)
        {
            panelScale = panel.localScale;
            panel.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        HoverInfoTrigger.SelectionChanged += HandleSelectionChanged;
        CanvasInfoManager.AbilitySelected += HandleAbilitySelected;
        AttackUnit.OnAbilityUsed += HandleAbilityUsed;
        UnitMoveBrain.OnMovementFinished += HandleMovementFinished;
        EncounterManager.OnEncounterVictory += HandleEncounterVictory;
        CardUI.OnUnitPlaced += HandleUnitPlaced;
    }

    private void OnDisable()
    {
        HoverInfoTrigger.SelectionChanged -= HandleSelectionChanged;
        CanvasInfoManager.AbilitySelected -= HandleAbilitySelected;
        AttackUnit.OnAbilityUsed -= HandleAbilityUsed;
        UnitMoveBrain.OnMovementFinished -= HandleMovementFinished;
        EncounterManager.OnEncounterVictory -= HandleEncounterVictory;
        CardUI.OnUnitPlaced -= HandleUnitPlaced;

        if (roundManager != null)
            roundManager.OnRoundStateChanged -= HandleRoundStateChanged;
    }

    private float recheckTimer;

    private void Update()
    {
        if (state == State.Waiting && ShouldStart())
            Begin();

        // Putting an ability away (right-click) has no event: check now
        // and then. Not while an attack is playing out (input locked),
        // or the box would flicker back a step.
        if (InTutorial && state != State.EndTurn)
        {
            recheckTimer -= Time.unscaledDeltaTime;

            if (recheckTimer <= 0f)
            {
                recheckTimer = 0.25f;

                if (!CombatUtility.IsPlayerInputLocked())
                    Advance();
            }
        }

        // Lost (or left) the fight in the middle of the tutorial.
        if (state != State.Waiting && state != State.Done &&
            encounterManager != null && encounterManager.IsFinished())
        {
            Close();
        }
    }

    // ------------------------------------------------------------
    // When to run
    // ------------------------------------------------------------

    private bool ShouldStart()
    {
        if (!GameSettings.TutorialEnabled)
            return false;

        if (encounterManager == null)
            encounterManager = FindAnyObjectByType<EncounterManager>();

        if (levelMapManager == null)
            levelMapManager = FindAnyObjectByType<LevelMapManager>();

        if (roundManager == null)
            roundManager = FindAnyObjectByType<RoundManager>();

        if (upgradeChoice == null)
            upgradeChoice = FindAnyObjectByType<UpgradeChoiceUI>();

        if (encounterManager == null || !encounterManager.IsEncounterRunning() ||
            encounterManager.IsFinished())
        {
            return false;
        }

        if (!IsFirstLevelOfFirstWorld())
            return false;

        // Wait until the fight can actually be played: first round,
        // nothing covering the screen.
        if (roundManager != null &&
            (!roundManager.IsSetupPhase() || roundManager.GetCurrentRound() != 1))
        {
            return false;
        }

        if (TransitionManager.IsAnyTransitionPlaying())
            return false;

        if (upgradeChoice != null && upgradeChoice.IsOpen)
            return false;

        return true;
    }

    private bool IsFirstLevelOfFirstWorld()
    {
        if (levelMapManager == null)
            return false;

        WorldSO world = levelMapManager.World1;

        if (world == null || levelMapManager.CurrentWorld != world)
            return false;

        return world.startEncounter != null &&
               encounterManager.CurrentEncounter == world.startEncounter;
    }

    // ------------------------------------------------------------
    // Steps
    // ------------------------------------------------------------

    private void Begin()
    {
        if (roundManager != null)
        {
            roundManager.OnRoundStateChanged -= HandleRoundStateChanged;
            roundManager.OnRoundStateChanged += HandleRoundStateChanged;
        }

        placed = false;
        walked = false;
        abilityPicked = false;
        abilityUsed = false;

        GoTo(NextStep());
    }

    // The step that's still left, from what the player has done.
    private State NextStep()
    {
        // First a hero has to be on the field.
        if (!placed && !HeroesAlreadyPlaced())
            return State.PlaceUnit;

        if (walked && abilityUsed)
            return State.EndTurn;

        // An ability is in hand: use it first (walking needs it put
        // away with a right-click).
        if (!abilityUsed && AbilityInHand())
            return State.UseAbility;

        if (!IsHeroSelected())
            return State.SelectUnit;

        if (!walked)
            return State.Walk;

        return State.SelectAbility;
    }

    private void GoTo(State next)
    {
        state = next;

        Step step = null;
        int number = 0;

        switch (next)
        {
            case State.PlaceUnit: step = placeUnitStep; number = 1; break;
            case State.SelectUnit: step = selectUnitStep; number = 2; break;
            case State.Walk: step = walkStep; number = 3; break;
            case State.SelectAbility: step = selectAbilityStep; number = 4; break;
            case State.UseAbility: step = useAbilityStep; number = 5; break;
            case State.EndTurn: step = endTurnStep; number = 6; break;
        }

        if (step == null)
            return;

        if (titleText != null)
            titleText.text = step.title;

        if (bodyText != null)
            bodyText.text = step.text;

        if (progressText != null)
            progressText.text = number + " / " + StepCount;

        Pop();
    }

    private bool InTutorial => state != State.Waiting && state != State.Done;

    private void HandleSelectionChanged(HoverInfoTrigger trigger, bool selected)
    {
        if (!InTutorial || state == State.EndTurn)
            return;

        // Using an ability can deselect the hero: don't jump back
        // while it's being used.
        if (state == State.UseAbility)
            return;

        Advance();
    }

    private void HandleUnitPlaced(GameObject placedObject)
    {
        if (!InTutorial)
            return;

        placed = true;
        Advance();
    }

    private void HandleAbilitySelected(AttackUnit unit, AbilitySO ability)
    {
        if (!InTutorial || !IsHero(unit))
            return;

        abilityPicked = true;
        Advance();
    }

    private void HandleAbilityUsed(AttackUnit unit, AbilitySO ability)
    {
        if (!InTutorial || !IsHero(unit))
            return;

        abilityUsed = true;
        abilityPicked = true;
        Advance();
    }

    private void HandleMovementFinished(UnitMoveBrain mover)
    {
        if (!InTutorial || mover == null || !IsHero(mover.GetAttackUnit()))
            return;

        // Pushes and pulls move heroes too; only count a walk on the
        // player's turn, before Next Round.
        if (roundManager != null && !roundManager.IsSetupPhase())
            return;

        walked = true;
        Advance();
    }

    // Goes to the step that's left, if it changed.
    private void Advance()
    {
        State next = NextStep();

        if (next != state)
            GoTo(next);
    }
    private void HandleRoundStateChanged(RoundManager.RoundState roundState)
    {
        if (roundState == RoundManager.RoundState.Setup)
            return;

        // Next Round was pressed: done, whichever step it was on.
        if (InTutorial)
            Finish();
    }

    private void HandleEncounterVictory(EncounterDefinition encounter)
    {
        if (state != State.Waiting)
            Close();
    }

    private void Finish()
    {
        state = State.Done;

        if (titleText != null)
            titleText.text = "";

        if (bodyText != null)
            bodyText.text = doneText;

        if (progressText != null)
            progressText.text = "";

        Pop();
        StartCoroutine(CloseAfter(doneDelay));
    }


    private IEnumerator CloseAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        Close();
    }

    private void Close()
    {
        state = State.Done;

        if (roundManager != null)
            roundManager.OnRoundStateChanged -= HandleRoundStateChanged;

        if (popRoutine != null)
        {
            StopCoroutine(popRoutine);
            popRoutine = null;
        }

        if (panel != null)
        {
            panel.localScale = panelScale;
            panel.gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------

    private static bool IsHero(AttackUnit unit)
    {
        if (unit == null)
            return false;

        Team team = unit.GetTeam();
        return team == Team.Player || team == Team.Ally;
    }

    private CardManager cardManager;

    // No cards left in the hand and a hero on the field (a fight that
    // starts with the heroes already placed): nothing to drag.
    private bool HeroesAlreadyPlaced()
    {
        if (cardManager == null)
            cardManager = FindAnyObjectByType<CardManager>();

        if (cardManager != null && cardManager.GetHandCount() > 0)
            return false;

        var triggers = HoverInfoTrigger.All;

        for (int i = 0; i < triggers.Count; i++)
        {
            if (triggers[i] != null && IsHero(triggers[i].GetAttackUnit()))
                return true;
        }

        return false;
    }

    private CanvasInfoManager infoManager;

    private bool AbilityInHand()
    {
        if (infoManager == null)
            infoManager = FindAnyObjectByType<CanvasInfoManager>();

        return infoManager != null && infoManager.GetSelectedAbility() != null;
    }

    private static bool IsHeroSelected()
    {
        var triggers = HoverInfoTrigger.All;

        for (int i = 0; i < triggers.Count; i++)
        {
            HoverInfoTrigger trigger = triggers[i];

            if (trigger != null && trigger.IsSelected() && IsHero(trigger.GetAttackUnit()))
                return true;
        }

        return false;
    }

    // The box pops in (or bumps when the step changes).
    private void Pop()
    {
        if (panel == null)
            return;

        panel.gameObject.SetActive(true);

        if (popRoutine != null)
            StopCoroutine(popRoutine);

        popRoutine = StartCoroutine(PopRoutine());

        if (AudioFXManager.Instance != null)
            AudioFXManager.Instance.PlayCardPlacement();
    }

    private IEnumerator PopRoutine()
    {
        float time = 0f;

        while (time < popDuration)
        {
            time += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(time / popDuration);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            float ease = 1f + c3 * u * u * u + c1 * u * u;

            panel.localScale = panelScale * Mathf.LerpUnclamped(0.6f, 1f, ease);
            yield return null;
        }

        panel.localScale = panelScale;
        popRoutine = null;
    }
}