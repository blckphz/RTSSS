using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The "Field notes" page of the New Game screen. Shows the picked class:
// hero, abilities, companion, and the loadout unlocked by beating the
// game. The page itself is built in MainMenuScene; this only fills it in.
public class CharEquipmentManager : MonoBehaviour
{
    [Header("Squad Picker")]
    [SerializeField] private squadsetter picker;

    [Header("Hero")]
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text stats;
    [SerializeField] private TMP_Text skills;

    [Header("Companion")]
    [SerializeField] private Image portrait;
    [SerializeField] private TMP_Text companion;
    [SerializeField] private TMP_Text companionStats;

    [Header("Loadout")]
    [SerializeField] private Button switchButton;
    [SerializeField] private TMP_Text switchLabel;
    [SerializeField] private TMP_Text unlockNote;

    [Header("Text")]
    [SerializeField] private Color abilityNumberColor = new Color32(138, 67, 36, 255);

    private void Awake()
    {
        if (picker == null)
            picker = FindFirstObjectByType<squadsetter>();

        if (switchLabel == null && switchButton != null)
            switchLabel = switchButton.GetComponentInChildren<TMP_Text>(true);

        if (portrait != null)
        {
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
        }
    }

    public void Show(SquadSO squad, bool alternate)
    {
        if (squad == null || squad.squadMembers == null || squad.squadMembers.Length < 2)
            return;

        CharacterSO hero = squad.squadMembers[0];
        CharacterSO pet = squad.Companion(alternate);

        if (hero == null || pet == null)
            return;

        if (title != null)
            title.text = hero.characterName;

        if (stats != null)
            stats.text = $"{hero.maxHealth} HP     /     {hero.moveRange} steps";

        if (skills != null)
        {
            string number = ColorUtility.ToHtmlStringRGB(abilityNumberColor);
            var abilities = hero.GetAbilities();
            var rows = new StringBuilder();

            for (int i = 0; i < abilities.Count; i++)
            {
                if (abilities[i] == null)
                    continue;

                if (rows.Length > 0)
                    rows.AppendLine();

                rows.Append($"<color=#{number}>{i + 1}.</color>   {abilities[i].GetAbilityName()}");
            }

            skills.text = rows.ToString();
        }

        if (portrait != null)
        {
            portrait.sprite = pet.icon;
            portrait.enabled = pet.icon != null;
        }

        if (companion != null)
            companion.text = pet.characterName;

        AbilitySO weapon = alternate && squad.alternateFirstAbility != null
            ? squad.alternateFirstAbility
            : pet.GetAbilityCount() > 0 ? pet.GetAbilities()[0] : null;

        if (companionStats != null)
        {
            string attack = weapon != null ? weapon.GetAbilityName() : "";
            companionStats.text = $"{pet.maxHealth} HP   /   {attack}";
        }

        ShowLoadout(squad, hero, pet, alternate);
    }

    private void ShowLoadout(SquadSO squad, CharacterSO hero, CharacterSO pet, bool alternate)
    {
        bool hasAlternative = squad.HasAlternative;
        bool unlocked = squad.IsUnlocked;

        if (switchButton != null)
            switchButton.interactable = unlocked;

        if (!hasAlternative)
        {
            SetText(switchLabel, "No other loadout");
            SetText(unlockNote, "");
            return;
        }

        if (!unlocked)
        {
            SetText(switchLabel, "Locked   /   " + squad.RewardName);
            SetText(unlockNote, "Beat the game with " + hero.characterName + ".");
            return;
        }

        string original = squad.alternateCompanion != null
            ? squad.squadMembers[1].characterName
            : squad.squadMembers[1].GetAbilities()[0].GetAbilityName();

        SetText(switchLabel, "Switch to " + (alternate ? original : squad.RewardName));

        SetText(unlockNote, pet.unitType == UnitType.Flying
            ? "Flies over obstacles and shoots from afar."
            : pet.moveRange > 0 ? "A quick companion for close combat."
            : alternate ? "Lob a bomb into a group of enemies."
            : "Fire piercing arrows in a straight line.");
    }

    private static void SetText(TMP_Text text, string value)
    {
        if (text != null)
            text.text = value;
    }

    // The switch button in MainMenuScene calls this.
    public void ChangeFirstAbility()
    {
        if (picker != null)
            picker.ToggleLoadout();
    }
}