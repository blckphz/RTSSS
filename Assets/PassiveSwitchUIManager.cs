
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class PassiveSwitchUIManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private Image passiveImage;
    [SerializeField] private TMP_Text passiveNameText;
    [SerializeField] private TMP_Text passiveDescriptionText;

    [Header("Current Character")]
    public CharacterSO currentCharacter;

    [Header("Passives")]
    public PassiveSO[] allPassives;
    public PassiveSO currentPassive;

    private int currentPassiveIndex = 0;

    // ============================================================
    // SET CHARACTER
    // ============================================================

    public void SetCharacter(CharacterSO character)
    {
        currentCharacter = character;

        currentPassive = null;
        currentPassiveIndex = 0;
        allPassives = null;

        if (currentCharacter == null)
        {
            ClearUI();
            return;
        }

        List<PassiveSO> characterPassives = currentCharacter.GetPassives();

        if (characterPassives == null || characterPassives.Count == 0)
        {
            ClearUI();
            return;
        }

        allPassives = characterPassives.ToArray();

        SetPassive(0);
    }

    // ============================================================
    // SET PASSIVE
    // ============================================================

    public void SetPassive(int index)
    {
        if (allPassives == null || allPassives.Length == 0)
            return;

        if (index < 0 || index >= allPassives.Length)
            return;

        if (allPassives[index] == null)
            return;

        currentPassiveIndex = index;
        currentPassive = allPassives[index];

        UpdateUI();
    }

    // ============================================================
    // UPDATE UI
    // ============================================================

    private void UpdateUI()
    {
        if (currentPassive == null)
            return;

        if (passiveImage != null)
        {
            passiveImage.sprite = currentPassive.GetPassiveIcon();
            passiveImage.enabled = passiveImage.sprite != null;
        }

        if (passiveNameText != null)
        {
            passiveNameText.text = currentPassive.GetPassiveName();
        }

        if (passiveDescriptionText != null)
        {
            passiveDescriptionText.text = currentPassive.GetDescription();
        }
    }

    // ============================================================
    // CLEAR UI
    // ============================================================

    private void ClearUI()
    {
        currentPassive = null;
        currentPassiveIndex = 0;

        if (passiveImage != null)
        {
            passiveImage.sprite = null;
            passiveImage.enabled = false;
        }

        if (passiveNameText != null)
            passiveNameText.text = "";

        if (passiveDescriptionText != null)
            passiveDescriptionText.text = "";
    }

    // ============================================================
    // NEXT / PREVIOUS
    // ============================================================

    public void NextPassive()
    {
        if (allPassives == null || allPassives.Length <= 1)
            return;

        int nextIndex = (currentPassiveIndex + 1) % allPassives.Length;

        SetPassive(nextIndex);
    }

    public void PreviousPassive()
    {
        if (allPassives == null || allPassives.Length <= 1)
            return;

        int previousIndex =
            (currentPassiveIndex - 1 + allPassives.Length)
            % allPassives.Length;

        SetPassive(previousIndex);
    }

    // ============================================================
    // GETTERS
    // ============================================================

    public PassiveSO GetCurrentPassive()
    {
        return currentPassive;
    }

    public CharacterSO GetCurrentCharacter()
    {
        return currentCharacter;
    }

    public int GetCurrentPassiveIndex()
    {
        return currentPassiveIndex;
    }
}
