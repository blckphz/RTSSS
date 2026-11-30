
using System;
using System.Collections.Generic;

[Serializable]
public class GameSaveData
{
    public int saveVersion = 1;

    public string selectedSquadId;

    public List<SavedNode> nodes = new List<SavedNode>();

    public List<string> purchasedUpgradeIds =
        new List<string>();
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
