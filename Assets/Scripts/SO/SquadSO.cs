using UnityEngine;

[CreateAssetMenu(fileName = "SQUAD", menuName = "SQUAD/NEWSQUAD")]
public class SquadSO : ScriptableObject
{
    [Header("Save Settings")]
    public string squadId;

    public CharacterSO[] squadMembers;

    [Header("Character Select")]
    [Tooltip("Played when this squad is switched to in the character select. Empty = the normal switch sound.")]
    public AudioClip selectSting;
    [Range(0f, 1f)] public float selectStingVolume = 0.8f;

    [Header("First clear reward")]
    [Tooltip("Set either a replacement companion or a new first ability for the existing companion.")]
    public CharacterSO alternateCompanion;
    public AbilitySO alternateFirstAbility;

    public bool HasAlternative => squadMembers != null && squadMembers.Length >= 2 &&
        squadMembers[1] != null && (alternateCompanion != null ||
        (alternateFirstAbility != null && squadMembers[1].GetAbilityCount() > 0));

    public string RewardName => alternateCompanion != null ? alternateCompanion.characterName :
        alternateFirstAbility != null ? alternateFirstAbility.GetAbilityName() : string.Empty;

    private string ClearKey => "campaign.cleared." + squadId;
    public bool IsUnlocked => HasAlternative && !string.IsNullOrEmpty(squadId) &&
        PlayerPrefs.GetInt(ClearKey, 0) == 1;

    public bool UnlockAfterFinalBoss()
    {
        if (!HasAlternative || string.IsNullOrEmpty(squadId) || IsUnlocked)
            return false;

        // Class progress survives death and deletion of the current run.
        PlayerPrefs.SetInt(ClearKey, 1);
        PlayerPrefs.Save();
        return true;
    }

    public CharacterSO Companion(bool alternate)
    {
        if (squadMembers == null || squadMembers.Length < 2)
            return null;

        return alternate && alternateCompanion != null ? alternateCompanion : squadMembers[1];
    }
}