using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public class TalleyManager : MonoBehaviour
{
    public static TalleyManager Instance { get; private set; }

    private const string TotalEnemiesKilledKey = "TotalEnemiesKilled";

    [Header("Kills")]
    [SerializeField] private int enemiesKilledThisMatch = 0;
    [SerializeField] private int totalEnemiesKilled = 0;

    // Tracks kills by enemy name
    private Dictionary<string, int> enemyKillCounts =
        new Dictionary<string, int>();

    [Header("UI")]
    [SerializeField] private TMP_Text thisMatchKillsText;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DontDestroyOnLoad(gameObject);

        LoadTotalKills();
        UpdateKillText();
    }

    private void OnEnable()
    {
        HealthManager.OnDie += HandleUnitDied;
    }

    private void OnDisable()
    {
        HealthManager.OnDie -= HandleUnitDied;
    }

    private void HandleUnitDied(HealthManager healthManager)
    {
        if (healthManager == null)
            return;

        if (healthManager.IsPlayerCharacter())
            return;

        // Get enemy name
        string enemyName = healthManager.gameObject.name;

        // Remove Unity's clone suffix
        enemyName = enemyName.Replace("(Clone)", "").Trim();

        // Update individual enemy count
        if (!enemyKillCounts.ContainsKey(enemyName))
        {
            enemyKillCounts[enemyName] = 0;
        }

        enemyKillCounts[enemyName]++;

        // Update totals
        enemiesKilledThisMatch++;
        totalEnemiesKilled++;

        SaveTotalKills();
        UpdateKillText();
    }

    public void StartNewMatch()
    {
        enemiesKilledThisMatch = 0;
        enemyKillCounts.Clear();

        UpdateKillText();
    }

    private void UpdateKillText()
    {
        if (thisMatchKillsText == null)
            return;

        StringBuilder text = new StringBuilder();

        text.AppendLine("Enemies Killed:");

        foreach (var enemy in enemyKillCounts)
        {
            text.AppendLine(
                enemy.Key + ": " + enemy.Value
            );
        }

        text.AppendLine();
        text.Append("Total: " + enemiesKilledThisMatch);

        thisMatchKillsText.text = text.ToString();
    }

    private void SaveTotalKills()
    {
        // Only set here: Unity writes PlayerPrefs to disk when the game
        // quits (and GameSaverScript flushes them too). Writing the
        // whole PlayerPrefs to disk on every kill caused hitches.
        PlayerPrefs.SetInt(
            TotalEnemiesKilledKey,
            totalEnemiesKilled
        );
    }

    private void LoadTotalKills()
    {
        totalEnemiesKilled =
            PlayerPrefs.GetInt(TotalEnemiesKilledKey, 0);
    }

    public int GetEnemiesKilledThisMatch()
    {
        return enemiesKilledThisMatch;
    }

    public int GetTotalEnemiesKilled()
    {
        return totalEnemiesKilled;
    }

    public void ResetTotalKills()
    {
        totalEnemiesKilled = 0;
        SaveTotalKills();
    }

    public void ResetAllKills()
    {
        enemiesKilledThisMatch = 0;
        totalEnemiesKilled = 0;
        enemyKillCounts.Clear();

        SaveTotalKills();
        UpdateKillText();
    }
}
