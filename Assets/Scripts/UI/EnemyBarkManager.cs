using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Enemy yells. When the enemy turn begins, sometimes one random enemy
// shouts one of its lines (the "Songs" list on its CharacterSO, same as
// the heroes' idle lines) in a speech box above its head.
//
// The text types in like the heroes' box, and every letter keeps
// shaking while it's up, so enemies always sound angry.
//
// Put this on the speech box in the scene (a world-space canvas). The
// box follows the enemy while it's shown, and hides when the enemy
// dies or the fight ends.
public class EnemyBarkManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject background;
    [SerializeField] private TMP_Text textMeshPro;

    [Header("When")]
    [Tooltip("Chance (0-1) that an enemy yells when the enemy turn begins.")]
    [SerializeField, Range(0f, 1f)] private float barkChance = 0.45f;
    [Tooltip("Never yell two enemy turns in a row.")]
    [SerializeField] private bool skipAfterBark = true;
    [SerializeField, Min(0f)] private float startDelay = 0.25f;

    [Header("Typing")]
    [SerializeField, Min(0.005f)] private float typingSpeed = 0.035f;
    [SerializeField, Min(0f)] private float disappearDelay = 2f;
    [SerializeField] private bool playTypingSound = true;
    [SerializeField, Min(0f)] private float soundInterval = 0.05f;

    [Header("Shake")]
    [Tooltip("How far each letter jitters (in the text's own units).")]
    [SerializeField, Min(0f)] private float shakeAmount = 2.2f;
    [Tooltip("How fast the letters jitter.")]
    [SerializeField, Min(0f)] private float shakeSpeed = 28f;
    [Tooltip("Small wobble of each letter's angle (degrees).")]
    [SerializeField, Min(0f)] private float shakeRotation = 4f;

    [Header("Placement")]
    [Tooltip("World units above the top of the enemy's sprite.")]
    [SerializeField] private float heightAboveEnemy = 0.6f;

    private RoundManager roundManager;
    private Coroutine barkRoutine;
    private AttackUnit speaker;
    private bool barkedLastTurn;
    private string lastLine;
    private float lastSoundTime;

    private readonly List<AttackUnit> candidates = new List<AttackUnit>();

    private void Awake()
    {
        Hide();
    }

    private void OnEnable()
    {
        roundManager = FindAnyObjectByType<RoundManager>();

        if (roundManager != null)
            roundManager.OnEnemyTurnStarted += HandleEnemyTurnStarted;

        EncounterManager.OnEncounterVictory += HandleEncounterVictory;
    }

    private void OnDisable()
    {
        if (roundManager != null)
            roundManager.OnEnemyTurnStarted -= HandleEnemyTurnStarted;

        EncounterManager.OnEncounterVictory -= HandleEncounterVictory;

        StopBark();
    }

    private void HandleEncounterVictory(EncounterDefinition encounter)
    {
        StopBark();
    }

    private void HandleEnemyTurnStarted()
    {
        if (skipAfterBark && barkedLastTurn)
        {
            barkedLastTurn = false;
            return;
        }

        if (Random.value > barkChance)
        {
            barkedLastTurn = false;
            return;
        }

        barkedLastTurn = TryBark();
    }

    // Makes a random enemy that has lines yell one now. Also usable
    // from other scripts (a boss phase change, for example).
    public bool TryBark()
    {
        AttackUnit enemy = PickEnemy();

        if (enemy == null)
            return false;

        return Bark(enemy, PickLine(enemy.GetCharacterData()));
    }

    // Makes this enemy yell this line.
    public bool Bark(AttackUnit enemy, string line)
    {
        if (enemy == null || string.IsNullOrWhiteSpace(line) || textMeshPro == null)
            return false;

        StopBark();

        speaker = enemy;
        lastLine = line;
        barkRoutine = StartCoroutine(BarkRoutine(line));
        return true;
    }

    private AttackUnit PickEnemy()
    {
        candidates.Clear();

        List<AttackUnit> enemies = CombatUtility.GetUnitsByTeam(Team.Enemy);

        for (int i = 0; i < enemies.Count; i++)
        {
            AttackUnit enemy = enemies[i];

            if (!CombatUtility.IsAlive(enemy) || !enemy.CompareTag("Enemy"))
                continue;

            CharacterSO data = enemy.GetCharacterData();

            if (data == null || string.IsNullOrWhiteSpace(data.GetRandomSong()))
                continue;

            candidates.Add(enemy);
        }

        if (candidates.Count == 0)
            return null;

        return candidates[Random.Range(0, candidates.Count)];
    }

    private string PickLine(CharacterSO data)
    {
        if (data == null)
            return null;

        // A couple of tries to not repeat the last line.
        string line = data.GetRandomSong();

        for (int i = 0; i < 3 && line == lastLine; i++)
            line = data.GetRandomSong();

        return line;
    }

    private IEnumerator BarkRoutine(string line)
    {
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);

        if (!SpeakerAlive())
        {
            StopBark();
            yield break;
        }

        FollowSpeaker();

        if (background != null)
            background.SetActive(true);

        textMeshPro.gameObject.SetActive(true);
        textMeshPro.text = line;
        textMeshPro.maxVisibleCharacters = 0;
        textMeshPro.ForceMeshUpdate();

        int total = textMeshPro.textInfo.characterCount;
        float timer = 0f;
        int shown = 0;

        while (shown < total)
        {
            if (!SpeakerAlive())
            {
                StopBark();
                yield break;
            }

            timer += Time.deltaTime;

            while (timer >= typingSpeed && shown < total)
            {
                timer -= typingSpeed;
                shown++;

                char letter = textMeshPro.textInfo.characterInfo[shown - 1].character;

                if (playTypingSound &&
                    !char.IsWhiteSpace(letter) &&
                    Time.time - lastSoundTime >= soundInterval &&
                    AudioFXManager.Instance != null)
                {
                    AudioFXManager.Instance.PlayTypewriterCharacter();
                    lastSoundTime = Time.time;
                }
            }

            textMeshPro.maxVisibleCharacters = shown;
            yield return null;
        }

        float wait = disappearDelay;

        while (wait > 0f)
        {
            if (!SpeakerAlive())
                break;

            wait -= Time.deltaTime;
            yield return null;
        }

        StopBark();
    }

    private bool SpeakerAlive()
    {
        return speaker != null &&
               speaker.isActiveAndEnabled &&
               CombatUtility.IsAlive(speaker);
    }

    private void LateUpdate()
    {
        if (barkRoutine == null || textMeshPro == null || !textMeshPro.gameObject.activeInHierarchy)
            return;

        FollowSpeaker();
        ShakeLetters();
    }

    private void FollowSpeaker()
    {
        if (speaker == null)
            return;

        Vector3 position = speaker.transform.position;
        float top = position.y;

        // Top of the enemy's sprite, so big enemies get the box above
        // their head too.
        SpriteRenderer[] renderers = speaker.GetComponentsInChildren<SpriteRenderer>();

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].enabled)
                top = Mathf.Max(top, renderers[i].bounds.max.y);
        }

        transform.position = new Vector3(position.x, top + heightAboveEnemy, transform.position.z);
    }

    // Every visible letter jitters on its own (Perlin noise, so it's a
    // nervous shake and not a smooth wave).
    private void ShakeLetters()
    {
        textMeshPro.ForceMeshUpdate();

        TMP_TextInfo info = textMeshPro.textInfo;
        float time = Time.unscaledTime * shakeSpeed;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];

            if (!character.isVisible)
                continue;

            float seed = i * 13.37f;
            Vector3 offset = new Vector3(
                (Mathf.PerlinNoise(time, seed) - 0.5f) * 2f * shakeAmount,
                (Mathf.PerlinNoise(seed, time) - 0.5f) * 2f * shakeAmount,
                0f);

            float angle = (Mathf.PerlinNoise(time * 0.7f, seed + 5f) - 0.5f) * 2f * shakeRotation;

            Vector3[] vertices = info.meshInfo[character.materialReferenceIndex].vertices;
            int v = character.vertexIndex;

            Vector3 center = (vertices[v] + vertices[v + 2]) * 0.5f;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            for (int j = 0; j < 4; j++)
                vertices[v + j] = center + rotation * (vertices[v + j] - center) + offset;
        }

        textMeshPro.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    private void StopBark()
    {
        if (barkRoutine != null)
        {
            StopCoroutine(barkRoutine);
            barkRoutine = null;
        }

        speaker = null;
        Hide();
    }

    private void Hide()
    {
        if (background != null)
            background.SetActive(false);

        if (textMeshPro != null)
        {
            textMeshPro.text = "";
            textMeshPro.gameObject.SetActive(false);
        }
    }
}