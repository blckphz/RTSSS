using System;
using System.Collections.Generic;

public enum MapReward { None, Ring, Artifact }

[Serializable]
public class GameSaveData
{
    // Version 2 added playerHealth.
    // Version 3 keeps pet names and stable encounter IDs independent of UI text.
    // Version 4 adds the campaign world and the equipped companion preset.
    public const int CurrentSaveVersion = 4;

    // Saves written before playerHealth existed have no value for it.
    public const int UnknownHealth = -1;

    public int saveVersion = CurrentSaveVersion;

    // Identifies which WorldSO this save belongs to (kept from RTSSS).
    public string worldId;

    public string selectedSquadId;
    public string petName;
    public int worldIndex;
    public bool alternateLoadout;
    public MapReward pendingReward;

    // Hero health at the moment of the save.
    // UnknownHealth means "start the hero at full health".
    public int playerHealth = UnknownHealth;

    public List<SavedNode> nodes = new List<SavedNode>();

    // Each entry is UpgradeSO.SaveId, or the asset name when the
    // upgrade has no SaveId.
    // Repeated ring IDs represent additional copies. Artifacts remain unique.
    public List<string> purchasedUpgradeIds =
        new List<string>();

    // Run counters shown in upgrade tooltips (see RunStats).
    // Older saves have none, which simply means zero.
    public List<SavedRunStat> runStats =
        new List<SavedRunStat>();

    public bool HasPlayerHealth()
    {
        return saveVersion >= 2 && playerHealth > 0;
    }
}

[Serializable]
public class SavedNode
{
    public int row;
    public int column;

    public float x;
    public float y;

    public string encounterName;
    public string encounterId;

    public bool isUnlocked;
    public bool isCompleted;

    public List<int> nextNodes = new List<int>();
}
