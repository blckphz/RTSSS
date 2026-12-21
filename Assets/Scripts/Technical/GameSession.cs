using UnityEngine;

public class GameSession : MonoBehaviour
{
    public static GameSession Instance { get; private set; }

    public SquadSO SelectedSquad { get; private set; }
    public const int PetNameLimit = 16;
    public string PetName { get; private set; }
    public bool AlternateLoadout { get; private set; }

    private SquadSO runtimeSquad;
    private CharacterSO runtimeCompanion;

    private void Equip(SquadSO squad, bool alternate)
    {
        ClearRuntimeCopies();
        SelectedSquad = squad;
        AlternateLoadout = alternate && squad.HasAlternative && squad.IsUnlocked;
        if (!AlternateLoadout)
            return;

        // A run owns its equipment. Never change the shared character asset.
        runtimeSquad = Instantiate(squad);
        runtimeSquad.name = squad.name;
        if (squad.alternateCompanion != null)
        {
            runtimeSquad.squadMembers[1] = squad.alternateCompanion;
        }
        else
        {
            runtimeCompanion = Instantiate(squad.squadMembers[1]);
            runtimeCompanion.name = squad.squadMembers[1].name;
            runtimeCompanion.ReplaceAbility(0, squad.alternateFirstAbility);
            runtimeSquad.squadMembers[1] = runtimeCompanion;
        }
        SelectedSquad = runtimeSquad;
    }

    private void ClearRuntimeCopies()
    {
        if (runtimeCompanion != null)
            Destroy(runtimeCompanion);
        if (runtimeSquad != null)
            Destroy(runtimeSquad);
        runtimeSquad = null;
        runtimeCompanion = null;
        AlternateLoadout = false;
    }

    private void SetPetName(string name)
    {
        // Plain text inside rich-text tooltips.
        string value = (name ?? "").Replace("<", "").Replace(">", "")
            .Replace("\r", "").Replace("\n", "").Trim();

        if (value.Length > PetNameLimit)
            value = value.Substring(0, char.IsHighSurrogate(value[PetNameLimit - 1])
                ? PetNameLimit - 1 : PetNameLimit);

        PetName = value;
    }

    // The companion shows the name the player gave it.
    public string DisplayName(CharacterSO character)
    {
        if (character == null)
            return string.Empty;

        if (!string.IsNullOrEmpty(PetName) && SelectedSquad != null &&
            SelectedSquad.squadMembers != null && SelectedSquad.squadMembers.Length > 1 &&
            SelectedSquad.squadMembers[1] == character)
        {
            return PetName;
        }

        return character.characterName;
    }

    // The game scene still has to build the map for this run:
    // generate it (new run) or load it (IsLoadingSavedRun).
    // Owned by LevelMapManager.
    public bool NewRunPending { get; private set; }

    public bool IsLoadingSavedRun { get; private set; }

    // A new run has started and the starting upgrade has not been
    // picked yet. Owned by GameStateManager.
    //
    // This is separate from NewRunPending on purpose: the map and
    // the starting upgrade are set up by two different components
    // whose Start order Unity does not guarantee, so neither may
    // clear the flag the other one reads.
    public bool StartingUpgradePending { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // New game
    public void SetSelectedSquad(SquadSO squad, string petName = null, bool alternate = false)
    {
        if (squad == null)
            return;

        Equip(squad, alternate && squad.IsUnlocked);
        SetPetName(petName);
        NewRunPending = true;
        IsLoadingSavedRun = false;
        StartingUpgradePending = true;
    }

    // Load game
    public void BeginLoadingSavedRun()
    {
        NewRunPending = true;
        IsLoadingSavedRun = true;
        StartingUpgradePending = false;
    }

    public void RestoreSelectedSquad(SquadSO squad, string petName = null, bool alternate = false)
    {
        if (squad == null)
            return;

        // Continue exactly the saved loadout.
        Equip(squad, alternate);
        SetPetName(petName);
        NewRunPending = false;
        IsLoadingSavedRun = true;
        StartingUpgradePending = false;
    }

    public void FinishLoadingSavedRun()
    {
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    public SquadSO GetSelectedSquad()
    {
        return SelectedSquad;
    }

    // Start new run
    public void StartNewRun()
    {
        if (SelectedSquad == null)
            return;

        NewRunPending = true;
        IsLoadingSavedRun = false;
        StartingUpgradePending = true;
    }

    // Map for the new run is generated
    public void NewRunMapGenerated()
    {
        NewRunPending = false;
        IsLoadingSavedRun = false;
    }

    // Finish starting upgrades
    public void StartingUpgradesComplete()
    {
        StartingUpgradePending = false;
    }

    // Clear session
    public void ClearSelectedSquad()
    {
        ClearRuntimeCopies();
        SelectedSquad = null;
        PetName = null;
        NewRunPending = false;
        IsLoadingSavedRun = false;
        StartingUpgradePending = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            ClearRuntimeCopies();

        if (Instance == this)
            Instance = null;
    }
}
