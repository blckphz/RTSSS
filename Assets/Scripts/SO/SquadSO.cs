using UnityEngine;

[CreateAssetMenu(fileName = "SQUAD", menuName = "SQUAD/NEWSQUAD")]
public class SquadSO : ScriptableObject
{
    [Header("Save Settings")]
    public string squadId;

    public CharacterSO[] squadMembers;
}