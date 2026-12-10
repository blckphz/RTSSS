using System;
using System.Collections.Generic;

// Counters for the current run: how much a turret was healed, how many
// tiles the hero jumped, ... Upgrades show them in their tooltip.
//
// Anything can count something new: RunStats.Add("my_key", amount).
// The counters start at zero with a new run and are saved with the run.
public static class RunStats
{
    // ============================================================
    // KEYS
    // ============================================================

    public const string TurretHealthRestored = "turret_health_restored";
    public const string TurretHeals = "turret_heals";

    public const string HeroTilesJumped = "hero_tiles_jumped";
    public const string HeroJumps = "hero_jumps";

    public const string EnemiesKnockedBack = "enemies_knocked_back";
    public const string EnemyTilesPushed = "enemy_tiles_pushed";

    public const string BombStuns = "bomb_stuns";

    public const string TurretCharges = "turret_charges";

    // ============================================================
    // COUNTERS
    // ============================================================

    private static readonly Dictionary<string, float> values =
        new Dictionary<string, float>();

    public static void Add(string key, float amount = 1f)
    {
        if (string.IsNullOrEmpty(key) || amount == 0f)
            return;

        values.TryGetValue(key, out float current);
        values[key] = current + amount;
    }

    public static float Get(string key)
    {
        if (string.IsNullOrEmpty(key))
            return 0f;

        return values.TryGetValue(key, out float value) ? value : 0f;
    }

    public static int GetInt(string key)
    {
        return (int)Math.Round(Get(key));
    }

    // Called when a new run starts.
    public static void Reset()
    {
        values.Clear();
    }

    // ============================================================
    // SAVE / LOAD
    // ============================================================

    public static List<SavedRunStat> ToSaveList()
    {
        List<SavedRunStat> list = new List<SavedRunStat>();

        foreach (KeyValuePair<string, float> pair in values)
        {
            list.Add(new SavedRunStat
            {
                key = pair.Key,
                value = pair.Value
            });
        }

        return list;
    }

    public static void LoadFromSave(List<SavedRunStat> saved)
    {
        values.Clear();

        if (saved == null)
            return;

        for (int i = 0; i < saved.Count; i++)
        {
            SavedRunStat stat = saved[i];

            if (stat != null && !string.IsNullOrEmpty(stat.key))
                values[stat.key] = stat.value;
        }
    }
}

// One counter in the save file.
[Serializable]
public class SavedRunStat
{
    public string key;
    public float value;
}
