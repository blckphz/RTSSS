using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HealthManager : MonoBehaviour
{
    public static event Action<HealthManager> OnHealthChanged;
    public static event Action<HealthManager> OnDie;
    // A unit lost health (after armour and passives). The int is the damage taken.
    public static event Action<HealthManager, int> OnDamaged;

    [Header("Team")]
    [SerializeField] private Team team;

    [Header("Player")]
    [SerializeField] private bool isPlayerCharacter;

    [Header("Health")]
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int health;

    [Header("Health Bar")]
    [SerializeField] private Image healthBarFill;
    [SerializeField] private Image overhealBarFill;
    [SerializeField] private TMP_Text healthText;

    [Header("Health Bar Visibility")]
    [SerializeField] private GameObject healthBarContainer;

    [Header("Health UI Feedback")]
    [SerializeField] private float healthTextPopScale = 1.25f;
    [SerializeField] private float healthTextPopDuration = 0.12f;
    [SerializeField] private float healthBarShakeAmount = 6f;
    [SerializeField] private float healthBarShakeDuration = 0.12f;

    [Header("Damage Flash")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float flashIntensity = 1f;
    [SerializeField] private float flashDuration = 0.15f;

    [Header("Damage Screen Shake")]
    [SerializeField] private bool enableDamageScreenShake = true;
    [SerializeField] private float damageScreenShakeMagnitude = 1f;
    [SerializeField] private float damageScreenShakeDuration = 0.15f;
    [SerializeField, Min(1f)] private float killShakeMultiplier = 1.5f;

    [Header("Hit Stop")]
    [Tooltip("Slows the game for a moment when this unit is hit, so impacts feel heavy.")]
    [SerializeField] private bool enableHitStop = true;
    [SerializeField, Range(0f, 0.14f)] private float hitStopDuration = 0.045f;
    [SerializeField, Range(0f, 0.14f)] private float killHitStopDuration = 0.1f;

    [Header("Damage Sound")]
    [SerializeField] private bool enableDamageSound = true;
    [SerializeField] private AudioClip damageSoundClip;
    [SerializeField, Range(0f, 1f)]
    private float damageSoundVolume = 1f;

    [Header("Death Sound")]
    [SerializeField] private bool enableDeathSound = true;
    [SerializeField] private AudioClip deathSoundClip;
    [SerializeField, Range(0f, 1f)]
    private float deathSoundVolume = 1f;

    [Header("Heal Sound")]
    [SerializeField] private bool enableHealSound = true;

    [Header("Damage Numbers")]
    [SerializeField] private DamageNumber damageNumberPrefab;
    [SerializeField] private Transform damageNumberParent;
    [SerializeField]
    private Vector3 damageNumberOffset =
        new Vector3(0f, 1f, 0f);

    [Header("Heal Numbers")]
    [SerializeField] private DamageNumber healNumberPrefab;
    [SerializeField] private Transform healNumberParent;
    [SerializeField]
    private Vector3 healNumberOffset =
        new Vector3(0f, 1f, 0f);

    [Header("Queued Flash")]
    [SerializeField] private bool queueDamageFlashes = true;
    [SerializeField, Min(0f)] private float minimumFlashInterval = 0.03f;

    private Material material;
    private Coroutine flashCoroutine;
    private Coroutine healthTextPopCoroutine;
    private Coroutine healthBarShakeCoroutine;

    private int pendingFlashes;
    private bool isFlashing;

    private AudioFXManager audioFXManager;
    private PlayerDataManager playerDataManager;
    private GridManager gridManager;

    // Passive system
    private PassiveManager passiveManager;

    private readonly List<IIncomingDamageModifier> incomingDamageModifiers =
        new List<IIncomingDamageModifier>();

    private RectTransform healthTextRect;
    private RectTransform healthBarRect;

    private Vector3 healthTextOriginalScale;
    private Vector3 healthBarOriginalPosition;

    private static int combinedDamageBatchDepth;

    private static readonly HashSet<HealthManager>
        combinedDamageManagers = new HashSet<HealthManager>();

    private int combinedDamage;

    private long protectedAttackId;

    public long LastDamageAttackId { get; private set; }

    // Who dealt the last damage (the unit, or the barrel/trap/...).
    public GameObject LastDamageSource { get; private set; }

    public void SetProtectedAttackId(long attackId)
    {
        if (attackId != 0 &&
            CombatAttackId.IsActive(attackId))
        {
            protectedAttackId = attackId;
        }
        else
        {
            protectedAttackId = 0;
        }
    }

    private void Awake()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        health = maxHealth;

        SetupMaterial();

        audioFXManager = AudioFXManager.Instance;
        playerDataManager = PlayerDataManager.Instance;

        passiveManager = GetComponent<PassiveManager>();

        SetupHealthUI();
        UpdateHealthUI();

        // The CharacterSO is the source of truth: max health and team
        // come from it, not from the numbers on the prefab. Heroes are
        // set up by whoever places them (their health is saved per run).
        CharacterSO character = FindOwnCharacter();

        // Quietly: the unit is still being created, so nothing else
        // (victory checks, health bars) may react to it yet.
        if (character != null && !character.isPlayerCharacter)
        {
            suppressHealthEvents = true;
            Initialize(character);
            suppressHealthEvents = false;
        }
    }

    private bool suppressHealthEvents;

    private CharacterSO FindOwnCharacter()
    {
        AttackUnit attackUnit = GetComponent<AttackUnit>();

        if (attackUnit != null && attackUnit.GetCharacterData() != null)
            return attackUnit.GetCharacterData();

        UnitData unitData = GetComponent<UnitData>();

        return unitData != null ? unitData.GetCharacter() : null;
    }

    private void OnEnable()
    {
        RegisterGridObstacle();
    }

    private void OnDisable()
    {
        UnregisterGridObstacle();
    }

    private void RegisterGridObstacle()
    {
        if (gridManager == null)
            gridManager = FindFirstObjectByType<GridManager>();

        if (gridManager != null)
            gridManager.RegisterHealthManager(this);
    }

    private void UnregisterGridObstacle()
    {
        if (gridManager != null)
            gridManager.UnregisterHealthManager(this);
    }

    // The health bar's rectangle (null if this unit has none, or it is
    // hidden). Used to place other icons next to it.
    public RectTransform GetHealthBarRect()
    {
        if (healthBarFill == null || !healthBarFill.gameObject.activeInHierarchy)
            return null;

        return healthBarFill.rectTransform;
    }

    public void SetHealthBarVisible(bool visible)
    {
        if (healthBarContainer != null)
            healthBarContainer.SetActive(visible);
    }

    private void SetupHealthUI()
    {
        if (healthText != null)
        {
            healthTextRect = healthText.rectTransform;
            healthTextOriginalScale = healthTextRect.localScale;
        }

        if (healthBarFill != null)
        {
            healthBarRect = healthBarFill.rectTransform;
            healthBarOriginalPosition = healthBarRect.localPosition;
        }
    }

    private void UpdateHealthUI()
    {
        float normalHealth = Mathf.Min(health, maxHealth);

        float mainFill = maxHealth > 0
            ? normalHealth / maxHealth
            : 0f;

        float overheal = Mathf.Max(0, health - maxHealth);

        if (healthBarFill != null)
            healthBarFill.fillAmount = Mathf.Clamp01(mainFill);

        if (overhealBarFill != null)
        {
            float overhealFill = maxHealth > 0
                ? (float)overheal / maxHealth
                : 0f;

            overhealBarFill.fillAmount =
                Mathf.Clamp01(overhealFill);
        }

        if (healthText != null)
            healthText.text = health + " / " + maxHealth;
    }

    private void SetupMaterial()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null && material == null)
            material = spriteRenderer.material;
    }

    public void Initialize(CharacterSO character)
    {
        if (character == null)
            return;

        team = character.team;

        int bonusMaxHealth = UpdateManager.Instance != null
            ? Mathf.RoundToInt(
                UpdateManager.Instance.GetStatUpgradeBonus(
                    character,
                    StatKeys.MaxHealth,
                    null,
                    UpdateManager.OwnerOf(this)))
            : 0;

        maxHealth = Mathf.Max(1, character.maxHealth + bonusMaxHealth);
        isPlayerCharacter = character.isPlayerCharacter;

        SetupMaterial();
        StopDamageFlash();

        if (audioFXManager == null)
            audioFXManager = AudioFXManager.Instance;

        passiveManager = GetComponent<PassiveManager>();

        if (isPlayerCharacter)
        {
            if (playerDataManager == null)
                playerDataManager = PlayerDataManager.Instance;

            if (playerDataManager != null)
            {
                int owner = UpdateManager.OwnerOf(this);
                playerDataManager.Initialize(character, maxHealth, owner);
                health = playerDataManager.GetHealth(owner);
            }
            else
            {
                health = maxHealth;
            }
        }
        else
        {
            health = maxHealth;
        }

        health = Mathf.Max(0, health);

        combinedDamage = 0;

        SetupHealthUI();
        ResetHealthUITransform();
        UpdateHealthUI();

        NotifyHealthChanged();
    }

    public void SetHealth(int newHealth)
    {
        health = Mathf.Max(0, newHealth);

        SavePlayerHealth();
        NotifyHealthChanged();
    }

    // Original overload.
    // Existing scripts can continue calling this normally.
    public void TakeDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType,
        GameObject source)
    {
        TakeDamage(
            damage,
            damageType,
            attackType,
            source,
            0
        );
    }

    // Attack-ID overload.
    public void TakeDamage(
        int damage,
        AbilitySO.DamageType damageType,
        AbilitySO.AttackType? attackType,
        GameObject source,
        long attackId)
    {
        if (damage <= 0 || IsDead())
            return;

        // Ignore only the exact attack that this unit is protected from.
        // Protection expires automatically when that attack ends.
        if (attackId != 0 &&
            attackId == protectedAttackId &&
            CombatAttackId.IsActive(attackId))
        {
            return;
        }

        // Remember the attack that dealt this damage.
        // This is set before death can invoke OnDie.
        LastDamageAttackId = attackId;
        LastDamageSource = source;

        int originalDamage = damage;

        PassiveManager sourcePassives = PassiveManager.FindOn(source);

        // Attacker outgoing passives
        if (sourcePassives != null)
        {
            damage = sourcePassives.ModifyOutgoingDamage(
                this,
                damage,
                damageType,
                attackType
            );
        }

        // Defender incoming passives
        if (damage > 0)
        {
            if (passiveManager == null)
                passiveManager = GetComponent<PassiveManager>();

            if (passiveManager != null)
            {
                damage = passiveManager.ModifyIncomingDamage(
                    damage,
                    damageType,
                    attackType
                );
            }
        }

        // Other incoming damage modifiers
        if (damage > 0)
        {
            GetComponents(incomingDamageModifiers);

            for (int i = 0;
                 i < incomingDamageModifiers.Count && damage > 0;
                 i++)
            {
                damage = incomingDamageModifiers[i].ModifyIncomingDamage(
                    damage,
                    damageType
                );
            }
        }

        if (damage <= 0)
            return;

        health = Mathf.Max(0, health - damage);

        if (IsCombinedDamageBatchActive())
        {
            combinedDamage = (int)Mathf.Min(
                (long)combinedDamage + damage,
                int.MaxValue
            );

            combinedDamageManagers.Add(this);
        }
        else
        {
            SpawnDamageNumber(damage);
        }

        SavePlayerHealth();
        PlayDamageSound();
        PlayDamageScreenShake(damage, health <= 0);
        PlayHitStop(health <= 0);
        OnDamaged?.Invoke(this, damage);
        NotifyHealthChanged();
        FlashDamage();

        if (passiveManager != null)
            passiveManager.NotifyDamageTaken(damage, source);

        if (sourcePassives != null)
            sourcePassives.NotifyDamageDealt(this, damage);

        if (health <= 0)
        {
            if (sourcePassives != null)
                sourcePassives.NotifyKill(this);

            if (passiveManager != null)
                passiveManager.NotifyDeath(source);

            Die();
        }
    }

    public static void BeginCombinedDamageBatch()
    {
        combinedDamageBatchDepth++;

        if (combinedDamageBatchDepth == 1)
            combinedDamageManagers.Clear();
    }

    public static void EndCombinedDamageBatch()
    {
        if (combinedDamageBatchDepth <= 0)
        {
            combinedDamageBatchDepth = 0;
            return;
        }

        combinedDamageBatchDepth--;

        if (combinedDamageBatchDepth > 0)
            return;

        List<HealthManager> managers =
            new List<HealthManager>(combinedDamageManagers);

        foreach (HealthManager manager in managers)
        {
            if (manager != null)
                manager.FlushCombinedDamage();
        }

        combinedDamageManagers.Clear();
    }

    public static bool IsCombinedDamageBatchActive()
    {
        return combinedDamageBatchDepth > 0;
    }

    private void FlushCombinedDamage()
    {
        if (combinedDamage > 0)
            SpawnDamageNumber(combinedDamage);

        combinedDamage = 0;
    }

    public void CancelCombinedDamage()
    {
        combinedDamage = 0;
        combinedDamageManagers.Remove(this);
    }

    private void SpawnDamageNumber(int damage)
    {
        if (damageNumberPrefab == null)
            return;

        DamageNumber number = Instantiate(
            damageNumberPrefab,
            transform.position + damageNumberOffset,
            Quaternion.identity,
            damageNumberParent
        );

        number.Setup(damage);
    }

    private void SpawnHealNumber(int amount)
    {
        if (amount <= 0 || healNumberPrefab == null)
            return;

        Transform parent = healNumberParent != null
            ? healNumberParent
            : damageNumberParent;

        DamageNumber number = Instantiate(
            healNumberPrefab,
            transform.position + healNumberOffset,
            Quaternion.identity,
            parent
        );

        number.Setup(amount);
    }

    private void SavePlayerHealth()
    {
        if (!isPlayerCharacter)
            return;

        if (playerDataManager == null)
            playerDataManager = PlayerDataManager.Instance;

        if (playerDataManager == null)
            return;

        // While transformed the numbers are the form's: save them as
        // the hero's, at the same percentage.
        UnitTransformState form = GetComponent<UnitTransformState>();

        playerDataManager.SetHealth(
            form != null && form.IsTransformed()
                ? form.ToHeroHealth(health, maxHealth)
                : health,
            UpdateManager.OwnerOf(this));
    }

    private void PlayDeathSound()
    {
        if (!enableDeathSound || deathSoundClip == null)
            return;

        if (audioFXManager == null)
            audioFXManager = AudioFXManager.Instance;

        if (audioFXManager != null)
            audioFXManager.PlayUnitDamage(deathSoundClip, deathSoundVolume);
    }

    private void PlayDamageSound()
    {
        if (!enableDamageSound || damageSoundClip == null)
            return;

        if (audioFXManager == null)
            audioFXManager = AudioFXManager.Instance;

        if (audioFXManager != null)
        {
            audioFXManager.PlayUnitDamage(
                damageSoundClip,
                damageSoundVolume
            );
        }
    }

    private void PlayHealSound()
    {
        if (!enableHealSound)
            return;

        if (audioFXManager == null)
            audioFXManager = AudioFXManager.Instance;

        if (audioFXManager != null)
            audioFXManager.PlayUnitHeal();
    }

    // Bigger hits shake harder; a kill shakes hardest and a bit longer.
    private void PlayDamageScreenShake(int damage, bool killed)
    {
        if (!enableDamageScreenShake || ScreenShaker.Instance == null)
            return;

        float share = maxHealth > 0 ? Mathf.Clamp01((float)damage / maxHealth) : 0.5f;
        float magnitude = damageScreenShakeMagnitude * Mathf.Lerp(0.6f, 1.4f, share);
        float duration = damageScreenShakeDuration;

        if (killed)
        {
            magnitude *= killShakeMultiplier;
            duration *= 1.6f;
        }

        ScreenShaker.Instance.Shake(magnitude, duration);
    }

    private void PlayHitStop(bool killed)
    {
        if (enableHitStop)
            HitStop.Request(killed ? killHitStopDuration : hitStopDuration);
    }

    private void NotifyHealthChanged()
    {
        if (suppressHealthEvents)
            return;

        UpdateHealthUI();
        PlayHealthUIFeedback();

        OnHealthChanged?.Invoke(this);

        SavePlayerHealth();
    }

    private void PlayHealthUIFeedback()
    {
        if (healthTextRect != null)
        {
            if (healthTextPopCoroutine != null)
                StopCoroutine(healthTextPopCoroutine);

            healthTextPopCoroutine =
                StartCoroutine(HealthTextPopCoroutine());
        }

        if (healthBarRect != null)
        {
            if (healthBarShakeCoroutine != null)
                StopCoroutine(healthBarShakeCoroutine);

            healthBarShakeCoroutine =
                StartCoroutine(HealthBarShakeCoroutine());
        }
    }

    private IEnumerator HealthTextPopCoroutine()
    {
        if (healthTextRect == null)
            yield break;

        float duration = Mathf.Max(0.01f, healthTextPopDuration);

        Vector3 original = healthTextOriginalScale;
        Vector3 popped = original * healthTextPopScale;

        float timer = 0f;

        while (timer < duration * 0.5f)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.5f));
            t = Mathf.SmoothStep(0f, 1f, t);

            healthTextRect.localScale =
                Vector3.Lerp(original, popped, t);

            yield return null;
        }

        timer = 0f;

        while (timer < duration * 0.5f)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.5f));
            t = Mathf.SmoothStep(0f, 1f, t);

            healthTextRect.localScale =
                Vector3.Lerp(popped, original, t);

            yield return null;
        }

        healthTextRect.localScale = original;
        healthTextPopCoroutine = null;
    }

    private IEnumerator HealthBarShakeCoroutine()
    {
        if (healthBarRect == null)
            yield break;

        float duration = Mathf.Max(0.01f, healthBarShakeDuration);

        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.unscaledDeltaTime;

            float strength = Mathf.Lerp(
                1f,
                0f,
                Mathf.Clamp01(timer / duration)
            );

            Vector2 offset =
                UnityEngine.Random.insideUnitCircle *
                healthBarShakeAmount * strength;

            healthBarRect.localPosition =
                healthBarOriginalPosition +
                new Vector3(offset.x, offset.y, 0f);

            yield return null;
        }

        healthBarRect.localPosition = healthBarOriginalPosition;
        healthBarShakeCoroutine = null;
    }

    private void ResetHealthUITransform()
    {
        if (healthTextRect != null)
            healthTextRect.localScale = healthTextOriginalScale;

        if (healthBarRect != null)
            healthBarRect.localPosition = healthBarOriginalPosition;
    }

    public void FlashDamage()
    {
        SetupMaterial();

        if (material == null ||
            !material.HasProperty("_Intensity"))
            return;

        if (queueDamageFlashes)
        {
            pendingFlashes++;

            if (!isFlashing)
                flashCoroutine =
                    StartCoroutine(DamageFlashQueueCoroutine());

            return;
        }

        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);

        flashCoroutine =
            StartCoroutine(SingleDamageFlashCoroutine());
    }

    private IEnumerator DamageFlashQueueCoroutine()
    {
        isFlashing = true;

        while (pendingFlashes > 0)
        {
            pendingFlashes--;

            yield return StartCoroutine(
                SingleDamageFlashCoroutine()
            );

            if (pendingFlashes > 0 && minimumFlashInterval > 0f)
            {
                yield return new WaitForSeconds(
                    minimumFlashInterval
                );
            }
        }

        isFlashing = false;
        flashCoroutine = null;
    }

    private IEnumerator SingleDamageFlashCoroutine()
    {
        SetupMaterial();

        if (material == null ||
            !material.HasProperty("_Intensity"))
            yield break;

        material.SetFloat("_Intensity", flashIntensity);

        yield return null;

        float timer = 0f;

        while (timer < flashDuration)
        {
            timer += Time.deltaTime;

            float t = flashDuration <= 0f
                ? 1f
                : Mathf.Clamp01(timer / flashDuration);

            material.SetFloat(
                "_Intensity",
                Mathf.Lerp(flashIntensity, 0f, t)
            );

            yield return null;
        }

        material.SetFloat("_Intensity", 0f);
        yield return null;
    }

    public void StopDamageFlash()
    {
        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            flashCoroutine = null;
        }

        pendingFlashes = 0;
        isFlashing = false;

        if (material != null &&
            material.HasProperty("_Intensity"))
        {
            material.SetFloat("_Intensity", 0f);
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0 || IsDead())
            return;

        int oldHealth = health;

        health = (int)Math.Min(
            (long)health + amount,
            int.MaxValue
        );

        int actualHealing = health - oldHealth;

        if (actualHealing > 0)
        {
            SpawnHealNumber(actualHealing);
            PlayHealSound();
        }

        SavePlayerHealth();
        NotifyHealthChanged();
    }

    public void FullHeal()
    {
        if (IsDead())
            return;

        int oldHealth = health;
        health = maxHealth;

        int actualHealing = health - oldHealth;

        if (actualHealing > 0)
        {
            SpawnHealNumber(actualHealing);
            PlayHealSound();
        }

        SavePlayerHealth();
        NotifyHealthChanged();
    }

    private void Die()
    {
        SavePlayerHealth();

        PlayDeathSound();

        if (isPlayerCharacter)
        {
            GameStateManager gameStateManager =
                FindFirstObjectByType<GameStateManager>();

            if (gameStateManager != null)
                gameStateManager.GameOver();

            StopDamageFlash();
            gameObject.SetActive(false);
            return;
        }

        OnDie?.Invoke(this);

        StopDamageFlash();

        EncounterUnit encounterUnit =
            GetComponent<EncounterUnit>();

        string encounterUnitId = encounterUnit != null
            ? encounterUnit.GetEncounterUnitId()
            : null;

        EncounterManager encounterManager =
            FindFirstObjectByType<EncounterManager>();

        if (encounterManager != null)
        {
            encounterManager.HandleUnitKilled(
                this,
                encounterUnitId
            );
        }

        GridManager currentGridManager =
            FindFirstObjectByType<GridManager>();

        if (currentGridManager != null)
        {
            currentGridManager.RemoveUnit(gameObject);

            GridHighlightBrain highlightBrain =
                FindFirstObjectByType<GridHighlightBrain>();

            if (highlightBrain != null)
                highlightBrain.RefreshAfterUnitStateChanged();
        }

        gameObject.SetActive(false);
    }

    public int GetHealth()
    {
        return health;
    }

    public int GetMaxHealth()
    {
        return maxHealth;
    }

    public Team GetTeam()
    {
        return team;
    }

    public bool IsDead()
    {
        return health <= 0;
    }

    public bool IsAlive()
    {
        return health > 0;
    }

    public bool IsPlayerCharacter()
    {
        return isPlayerCharacter;
    }

    public void SetTeam(Team newTeam)
    {
        team = newTeam;
    }

    private bool hasTemporaryTeam;
    private Team homeTeam;

    public Team GetHomeTeam()
    {
        return hasTemporaryTeam ? homeTeam : team;
    }

    public bool HasTemporaryTeam()
    {
        return hasTemporaryTeam;
    }

    public void SetTemporaryTeam(Team newTeam)
    {
        if (!hasTemporaryTeam)
        {
            homeTeam = team;
            hasTemporaryTeam = true;
        }

        team = newTeam;
    }

    public void ClearTemporaryTeam()
    {
        if (!hasTemporaryTeam)
            return;

        team = homeTeam;
        hasTemporaryTeam = false;
    }

    public void SetMaxHealth(int newMaxHealth)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);

        SavePlayerHealth();

        StopDamageFlash();
        NotifyHealthChanged();
    }

    public void AddMaxHealth(int amount)
    {
        if (amount <= 0)
            return;

        int actualIncrease = (int)Math.Min(
            (long)amount,
            int.MaxValue - (long)maxHealth
        );

        if (actualIncrease <= 0)
            return;

        maxHealth += actualIncrease;

        health = (int)Math.Min(
            (long)health + actualIncrease,
            int.MaxValue
        );

        SavePlayerHealth();
        NotifyHealthChanged();
    }
}
