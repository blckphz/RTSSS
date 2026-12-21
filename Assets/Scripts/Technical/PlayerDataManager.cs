using System.Collections.Generic;
using UnityEngine;

public class PlayerDataManager : MonoBehaviour
{
    public static PlayerDataManager Instance { get; private set; }

    // ==================================================
    // HEALTH
    // ==================================================

    private int currentHealth;
    private int maxHealth;
    private bool initialized;

    // Health read from a save file, applied the first time the hero
    // is initialized. 0 or less means there is nothing to apply.
    private int pendingSavedHealth;

    // A map can be saved before the hero has been placed on the board.
    public int HealthForSave => initialized ? currentHealth :
        pendingSavedHealth > 0 ? pendingSavedHealth : GameSaveData.UnknownHealth;


    // ==================================================
    // PERSISTENT ABILITY STATE
    // ==================================================

    [System.Serializable]
    private class PersistentAbilityState
    {
        public CharacterSO character;
        public AbilitySO ability;
        public AbilityData runtimeData;

        public PersistentAbilityState(
            CharacterSO character,
            AbilitySO ability)
        {
            this.character = character;
            this.ability = ability;
            this.runtimeData = new AbilityData(ability);
        }
    }

    private readonly List<PersistentAbilityState> abilityStates =
        new List<PersistentAbilityState>();


    // ==================================================
    // UNITY
    // ==================================================

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Scene-owned. The same object also controls map transitions.
        // Health persists across encounters here and across scenes in the save.
    }


    // ==================================================
    // HEALTH INITIALIZE
    // ==================================================

    public void Initialize(CharacterSO character)
    {
        if (character == null)
            return;

        Initialize(character, character.maxHealth);
    }

    // effectiveMaxHealth is the hero's max health including upgrades.
    public void Initialize(CharacterSO character, int effectiveMaxHealth)
    {
        if (character == null)
            return;

        maxHealth =
            Mathf.Max(1, effectiveMaxHealth);

        if (!initialized)
        {
            currentHealth =
                pendingSavedHealth > 0
                    ? Mathf.Clamp(pendingSavedHealth, 1, maxHealth)
                    : maxHealth;

            pendingSavedHealth = 0;

            initialized =
                true;
        }
        else
        {
            currentHealth =
                Mathf.Clamp(
                    currentHealth,
                    0,
                    maxHealth);
        }
    }


    // ==================================================
    // RUN LIFECYCLE
    // ==================================================

    // True once the hero has been spawned in this run, which is
    // when currentHealth starts to mean something.
    public bool IsInitialized()
    {
        return initialized;
    }

    // Call when a new run starts. This object survives scene loads,
    // so without this a new run would inherit the previous run's
    // health (0 after a death) and ability charges.
    public void ResetForNewRun()
    {
        initialized = false;
        currentHealth = 0;
        maxHealth = 0;
        pendingSavedHealth = 0;

        ClearAbilityData();
    }

    // Call when continuing a saved run. The hero spawns with the
    // saved health instead of full health.
    public void RestoreFromSave(int savedHealth)
    {
        ResetForNewRun();

        pendingSavedHealth = Mathf.Max(0, savedHealth);
    }

    // ==================================================
    // HEALTH
    // ==================================================

    public void SetHealth(int health)
    {
        currentHealth =
            Mathf.Clamp(
                health,
                0,
                maxHealth);
    }

    public int GetHealth()
    {
        return currentHealth;
    }

    public int GetMaxHealth()
    {
        return maxHealth;
    }

    public bool IsDead()
    {
        return currentHealth <= 0;
    }

    public bool IsAlive()
    {
        return currentHealth > 0;
    }

    public void Heal(int amount)
    {
        if (amount <= 0)
            return;

        currentHealth =
            Mathf.Clamp(
                currentHealth + amount,
                0,
                maxHealth);
    }

    // A health ring preserves the amount of damage taken. Claiming a
    // pending reward before the first deployment after Continue works too.
    public void GainMaxHealth(int gain)
    {
        if (gain <= 0)
            return;

        if (initialized)
        {
            maxHealth += gain;
            if (currentHealth > 0)
                currentHealth = Mathf.Min(maxHealth, currentHealth + gain);
        }
        else if (pendingSavedHealth > 0)
            pendingSavedHealth += gain;
    }

    public void FullHeal()
    {
        // The hero may not be on the board yet after a load.
        pendingSavedHealth = 0;
        currentHealth = maxHealth;
    }


    // ==================================================
    // ABILITY DATA
    // ==================================================

    public AbilityData GetOrCreateAbilityData(
        CharacterSO character,
        AbilitySO ability)
    {
        if (character == null || ability == null)
            return null;

        // Look for an existing runtime ability.
        for (int i = 0; i < abilityStates.Count; i++)
        {
            PersistentAbilityState state =
                abilityStates[i];

            if (state == null)
                continue;

            if (state.character == character &&
                state.ability == ability)
            {
                return state.runtimeData;
            }
        }

        // No existing state.
        // Create it ONCE.
        PersistentAbilityState newState =
            new PersistentAbilityState(
                character,
                ability);

        abilityStates.Add(newState);

        return newState.runtimeData;
    }


    // ==================================================
    // PREPARE NEW ENCOUNTER
    // ==================================================

    public void PrepareAbilitiesForNewEncounter()
    {
        for (int i = 0; i < abilityStates.Count; i++)
        {
            PersistentAbilityState state =
                abilityStates[i];

            if (state == null ||
                state.runtimeData == null)
            {
                continue;
            }

            // Reset uses for the new encounter.
            //
            // IMPORTANT:
            // This does NOT reset cooldown.
            state.runtimeData.ResetUses();
        }
    }


    // ==================================================
    // CLEAR ABILITY DATA
    // ==================================================

    // Call this ONLY when starting a completely
    // new game/run.
    //
    // DO NOT call this when starting a new encounter.
    public void ClearAbilityData()
    {
        abilityStates.Clear();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
