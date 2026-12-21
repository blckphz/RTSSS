using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The transform state of one unit, driven by the Transformed status
// effect (TransformEffect). Added to the unit the first time it
// transforms.
//
// While transformed the unit uses the form's CharacterSO: abilities,
// max health, passives, move range and look. It keeps its team, its
// upgrades and stays the player: its health is saved as the hero's,
// at the same percentage.
//
// It turns back when the status effect runs out or is removed, when the
// fight is won, or when the Transform ability is used again.
[DisallowMultipleComponent]
public class UnitTransformState : MonoBehaviour,
    IRoundStartListener
{
    private AttackUnit attackUnit;
    private HealthManager health;
    private PassiveManager passiveManager;
    private Animator animator;
    private SpriteRenderer spriteRenderer;

    private TransformEffect activeEffect;
    private bool transformed;

    // The hero, kept while transformed.
    private CharacterSO heroCharacter;
    private List<AbilityData> heroAbilities;
    private readonly List<PassiveSO> heroPassives = new List<PassiveSO>();
    private int heroMaxHealth;
    private RuntimeAnimatorController heroController;
    private Sprite heroSprite;

    private Coroutine pending;

    private void Awake()
    {
        CacheReferences();
    }

    private void OnEnable()
    {
        EncounterManager.OnEncounterVictory += OnEncounterVictory;
    }

    private void OnDisable()
    {
        EncounterManager.OnEncounterVictory -= OnEncounterVictory;
    }

    private void CacheReferences()
    {
        if (attackUnit == null)
            attackUnit = GetComponent<AttackUnit>();

        if (health == null)
            health = GetComponent<HealthManager>();

        if (passiveManager == null)
            passiveManager = GetComponent<PassiveManager>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>(true);

        if (spriteRenderer == null)
        {
            spriteRenderer = animator != null
                ? animator.GetComponent<SpriteRenderer>()
                : null;

            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }
    }

    public bool IsTransformed() => transformed;

    public TransformEffect GetActiveEffect() => activeEffect;

    public CharacterSO GetHeroCharacter() =>
        transformed ? heroCharacter : attackUnit != null ? attackUnit.GetCharacterData() : null;

    // ------------------------------------------------------------
    // Transform (from TransformEffect.OnApplied)
    // ------------------------------------------------------------

    // The swap waits until the ability use that caused it has finished,
    // so that ability's cooldown lands on the hero's ability and not on
    // the form's.
    public void RequestTransform(TransformEffect effect)
    {
        if (effect == null || effect.GetTransformInto() == null)
            return;

        if (pending != null)
            StopCoroutine(pending);

        pending = StartCoroutine(TransformWhenReady(effect));
    }

    private IEnumerator TransformWhenReady(TransformEffect effect)
    {
        yield return null;

        while (attackUnit != null && attackUnit.IsAttackInProgress())
            yield return null;

        pending = null;

        // The effect may have been removed while waiting.
        if (StatusEffectManager.Has(gameObject, effect))
            ApplyTransform(effect);
    }

    private void ApplyTransform(TransformEffect effect)
    {
        CacheReferences();

        CharacterSO form = effect.GetTransformInto();

        if (transformed || form == null || attackUnit == null || health == null)
            return;

        if (health.IsDead())
            return;

        activeEffect = effect;

        heroCharacter = attackUnit.GetCharacterData();
        heroMaxHealth = health.GetMaxHealth();

        float healthPercent = heroMaxHealth > 0
            ? (float)health.GetHealth() / heroMaxHealth
            : 1f;

        // Abilities: the form's, fresh. The hero's (with their cooldowns)
        // come back on revert.
        List<AbilityData> formAbilities = new List<AbilityData>();
        List<AbilitySO> formAbilitySOs = form.GetAbilities();

        if (formAbilitySOs != null)
        {
            for (int i = 0; i < formAbilitySOs.Count; i++)
            {
                if (formAbilitySOs[i] != null)
                    formAbilities.Add(new AbilityData(formAbilitySOs[i]));
            }
        }

        UnitMoveBrain moveBrain = GetComponent<UnitMoveBrain>();
        int previousMoveRange = moveBrain != null ? moveBrain.GetMoveRange() : 0;

        heroAbilities = attackUnit.SwapForm(form, formAbilities);

        // The form's move range counts from this turn on.
        if (moveBrain != null)
            moveBrain.OnMoveRangeChanged(previousMoveRange);

        // Passives.
        heroPassives.Clear();

        if (passiveManager == null && form.GetPassiveCount() > 0)
            passiveManager = gameObject.AddComponent<PassiveManager>();

        if (passiveManager != null)
        {
            heroPassives.AddRange(passiveManager.GetPassives());
            passiveManager.InitializePassives(form.GetPassives());
        }

        // Health: same percentage of the form's max health.
        transformed = true;

        int bonusMaxHealth = effect.KeepsMaxHealthUpgrades() && heroCharacter != null
            ? Mathf.Max(0, heroMaxHealth - heroCharacter.maxHealth)
            : 0;

        int formMaxHealth = Mathf.Max(1, form.maxHealth + bonusMaxHealth);

        health.SetMaxHealth(formMaxHealth);
        health.SetHealth(Mathf.Clamp(
            Mathf.RoundToInt(healthPercent * formMaxHealth),
            1,
            formMaxHealth));

        ApplyLook(form);
        SpawnVfx(effect);

        RefreshUI();
    }

    // ------------------------------------------------------------
    // Turn back
    // ------------------------------------------------------------

    // Turns back and removes the Transformed status. Safe to call when
    // not transformed.
    public void Revert()
    {
        if (pending != null)
        {
            StopCoroutine(pending);
            pending = null;
        }

        if (!transformed)
            return;

        CacheReferences();

        int heroHealth = health != null
            ? ToHeroHealth(health.GetHealth(), health.GetMaxHealth())
            : 0;

        transformed = false;

        TransformEffect effect = activeEffect;
        activeEffect = null;

        UnitMoveBrain moveBrain = GetComponent<UnitMoveBrain>();
        int previousMoveRange = moveBrain != null ? moveBrain.GetMoveRange() : 0;

        if (attackUnit != null && heroCharacter != null)
            attackUnit.SwapForm(heroCharacter, heroAbilities ?? new List<AbilityData>());

        if (moveBrain != null)
            moveBrain.OnMoveRangeChanged(previousMoveRange);

        if (passiveManager != null)
            passiveManager.InitializePassives(heroPassives);

        if (health != null && !health.IsDead())
        {
            health.SetMaxHealth(heroMaxHealth);
            health.SetHealth(heroHealth);
        }

        RestoreLook();
        SpawnVfx(effect);

        heroAbilities = null;
        heroPassives.Clear();

        // Turned back early (ability, victory): the status goes too.
        // When the status itself ran out this finds nothing.
        if (effect != null)
            StatusEffectManager.Remove(gameObject, effect);

        RefreshUI();
    }

    // The form's health as the hero's: the same percentage. A living
    // unit never rounds down to 0.
    public int ToHeroHealth(int formHealth, int formMaxHealth)
    {
        if (formHealth <= 0)
            return 0;

        if (formMaxHealth <= 0 || heroMaxHealth <= 0)
            return formHealth;

        return Mathf.Clamp(
            Mathf.RoundToInt((float)formHealth / formMaxHealth * heroMaxHealth),
            1,
            heroMaxHealth);
    }

    // ------------------------------------------------------------
    // Look
    // ------------------------------------------------------------

    private void ApplyLook(CharacterSO form)
    {
        heroController = animator != null ? animator.runtimeAnimatorController : null;
        heroSprite = spriteRenderer != null ? spriteRenderer.sprite : null;

        GameObject formPrefab = form.prefabToSpawn;

        Animator formAnimator = formPrefab != null
            ? formPrefab.GetComponentInChildren<Animator>(true)
            : null;

        SpriteRenderer formSprite = formAnimator != null
            ? formAnimator.GetComponent<SpriteRenderer>()
            : null;

        if (formSprite == null && formPrefab != null)
            formSprite = formPrefab.GetComponentInChildren<SpriteRenderer>(true);

        if (animator != null &&
            formAnimator != null &&
            formAnimator.runtimeAnimatorController != null)
        {
            animator.runtimeAnimatorController =
                formAnimator.runtimeAnimatorController;
        }

        if (spriteRenderer != null)
        {
            if (formSprite != null && formSprite.sprite != null)
                spriteRenderer.sprite = formSprite.sprite;
            else if (form.icon != null &&
                     (animator == null || formAnimator == null))
                spriteRenderer.sprite = form.icon;
        }
    }

    private void RestoreLook()
    {
        if (animator != null && heroController != null)
            animator.runtimeAnimatorController = heroController;

        if (spriteRenderer != null && heroSprite != null)
            spriteRenderer.sprite = heroSprite;

        heroController = null;
        heroSprite = null;
    }

    private void SpawnVfx(TransformEffect effect)
    {
        if (effect == null || effect.GetTransformVfx() == null)
            return;

        GameObject vfx = Instantiate(
            effect.GetTransformVfx(),
            transform.position,
            Quaternion.identity);

        if (effect.GetTransformVfxLifetime() > 0f)
            Destroy(vfx, effect.GetTransformVfxLifetime());
    }

    private void RefreshUI()
    {
        CanvasInfoManager info = FindFirstObjectByType<CanvasInfoManager>();

        if (info == null)
            return;

        if (UIManager.CurrentSelection == null ||
            UIManager.CurrentSelection.GetAttackUnit() != attackUnit)
            return;

        info.ClearSelectedAbility();

        if (attackUnit != null && attackUnit.GetCharacterData() != null)
            info.ShowCharacter(attackUnit.GetCharacterData());
    }

    // ------------------------------------------------------------
    // Rounds and the end of the fight
    // ------------------------------------------------------------

    // The hero's own abilities keep cooling down while it is transformed.
    public void OnRoundStart()
    {
        if (!transformed || heroAbilities == null)
            return;

        for (int i = 0; i < heroAbilities.Count; i++)
        {
            if (heroAbilities[i] != null)
                heroAbilities[i].ReduceCooldown();
        }
    }

    private void OnEncounterVictory(EncounterDefinition encounter)
    {
        Revert();
    }
}
