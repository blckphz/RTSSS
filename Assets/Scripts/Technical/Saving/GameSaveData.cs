using System;
using System.Collections.Generic;

[Serializable]
public class GameSaveData
{
    // Version 3 added worldId.
    public const int CurrentSaveVersion = 3;

    // Saves written before playerHealth existed have no value for it.
    public const int UnknownHealth = -1;

    public int saveVersion = CurrentSaveVersion;

    // Identifies which WorldSO this save belongs to.
    public string worldId;

    public string selectedSquadId;

    // The companion's name and the unlocked loadout. Older saves
    // have none: default name, normal loadout.
    public string petName;
    public bool alternateLoadout;

    // Hero health at the moment of the save.
    // UnknownHealth means "start the hero at full health".
    public int playerHealth = UnknownHealth;

    public List<SavedNode> nodes = new List<SavedNode>();

    // Each entry is UpgradeSO.SaveId, or the asset name when the
    // upgrade has no SaveId.
    public List<string> purchasedUpgradeIds =
        new List<string>();

    // Run counters shown in upgrade tooltips (see RunStats).
    // Older saves have none, which simply means zero.
    public List<SavedRunStat> runStats =
        new List<SavedRunStat>();

    // A reward won but not picked yet when the game was saved, so quitting
    // on the reward screen does not lose it. Older saves have none.
    public const int NoReward = 0;
    public const int RingReward = 1;
    public const int ArtifactReward = 2;
    public int pendingReward = NoReward;

    // Local co-op: player 2. An empty coopSquadId means a solo run, which
    // is also what every older save loads as.
    public string coopSquadId;
    public string coopPetName;
    public bool coopAlternateLoadout;

    // Gameplay dice (GameRandom): where the run's sequence is, so a
    // continued run rolls on from the same place. 0 = older save.
    public int rngSeed;
    public uint rngState;
    public int coopPlayerHealth = UnknownHealth;
    public List<string> coopUpgradeIds = new List<string>();

    public bool HasCoopPlayerHealth()
    {
        return !string.IsNullOrEmpty(coopSquadId) && coopPlayerHealth > 0;
    }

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

    public bool isUnlocked;
    public bool isCompleted;

    public List<int> nextNodes = new List<int>();
}
