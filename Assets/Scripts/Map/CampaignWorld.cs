using UnityEngine;

[CreateAssetMenu(menuName = "Campaign/World")]
public sealed class CampaignWorld : ScriptableObject
{
    [System.Serializable]
    public struct Fork
    {
        public EncounterDefinition[] choices;
    }

    public string worldName;
    public string arrivalText;
    public Color paperTint = Color.white;
    public EncounterDefinition entrance;
    public Fork[] forks;
    public EncounterDefinition boss;

    public int Rows => forks.Length + 2;

    public bool IsPlayable()
    {
        if (entrance == null || boss == null || forks == null || forks.Length == 0)
            return false;

        foreach (var fork in forks)
        {
            if (fork.choices == null || fork.choices.Length == 0 ||
                System.Array.Exists(fork.choices, choice => choice == null))
                return false;
        }
        return true;
    }
}
