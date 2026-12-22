using System.Collections.Generic;
using UnityEngine;

public class PlayerDataManager : MonoBehaviour
{
    public static PlayerDataManager Instance { get; private set; }

    // One hero per player (local co-op). Everything below takes a player
    // and defaults to player 0, which is the whole game when alone.
    private class HeroHealth
    {
        public int currentHealth;
        public int maxHealth;
        public bool initialized;

        // Health read from a save file, applied the first time the hero
        // is initialized. 0 or less means there is nothing to apply.
        public int pendingSavedHealth;
    }

    private readonly HeroHealth[] heroes = { new HeroHealth(), new HeroHealth() };

    private HeroHealth Hero(int player) => heroes[Mathf.Clamp(player, 0, heroes.Length - 1)];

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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);
    }

    public void Initialize(CharacterSO character, int player = 0)
    {
        if (character == null)
            return;

        Initialize(character, character.maxHealth, player);
    }

    // effectiveMaxHealth is the hero's max health including upgrades.
    public void Initialize(CharacterSO character, int effectiveMaxHealth, int player = 0)
    {
        if (character == null)
            return;

        HeroHealth hero = Hero(player);

        hero.maxHealth =
            Mathf.Max(1, effectiveMaxHealth);

        if (!hero.initialized)
        {
            hero.currentHealth =
                hero.pendingSavedHealth > 0
                    ? Mathf.Clamp(hero.pendingSavedHealth, 1, hero.maxHealth)
                    : hero.maxHealth;

            hero.pendingSavedHealth = 0;

            hero.initialized =
                true;
        }
        else
        {
            hero.currentHealth =
                Mathf.Clamp(
                    hero.currentHealth,
                    0,
                    hero.maxHealth);
        }
    }

    // True once the hero has been spawned in this run, which is
    // when currentHealth starts to mean something.
    public bool IsInitialized(int player = 0)
    {
        return Hero(player).initialized;
    }

    // Call when a new run starts. This object survives scene loads,
    // so without this a new run would inherit the previous run's
    // health (0 after a death) and ability charges.
    public void ResetForNewRun()
    {
        foreach (HeroHealth hero in heroes)
        {
            hero.initialized = false;
            hero.currentHealth = 0;
            hero.maxHealth = 0;
            hero.pendingSavedHealth = 0;
        }

        ClearAbilityData();
    }

    // Call when continuing a saved run. The hero spawns with the
    // saved health instead of full health.
    public void RestoreFromSave(int savedHealth, int coopSavedHealth = 0)
    {
        ResetForNewRun();

        Hero(0).pendingSavedHealth = Mathf.Max(0, savedHealth);
        Hero(1).pendingSavedHealth = Mathf.Max(0, coopSavedHealth);
    }

    public void SetHealth(int health, int player = 0)
    {
        HeroHealth hero = Hero(player);
        hero.currentHealth = Mathf.Clamp(health, 0, hero.maxHealth);
    }

    public int GetHealth(int player = 0)
    {
        return Hero(player).currentHealth;
    }

    public int GetMaxHealth(int player = 0)
    {
        return Hero(player).maxHealth;
    }

    public bool IsDead(int player = 0)
    {
        return Hero(player).currentHealth <= 0;
    }

    public bool IsAlive(int player = 0)
    {
        return Hero(player).currentHealth > 0;
    }

    public void Heal(int amount, int player = 0)
    {
        if (amount <= 0)
            return;

        HeroHealth hero = Hero(player);
        hero.currentHealth = Mathf.Clamp(hero.currentHealth + amount, 0, hero.maxHealth);
    }

    public void FullHeal(int player = 0)
    {
        HeroHealth hero = Hero(player);
        hero.currentHealth = hero.maxHealth;
    }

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

    // Call this ONLY when starting a completely
    // new game/run.
    //
    // DO NOT call this when starting a new encounter.
    public void ClearAbilityData()
    {
        abilityStates.Clear();
    }
}