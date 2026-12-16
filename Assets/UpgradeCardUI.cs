
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeCardUI : MonoBehaviour
{
    [Header("Card Components")]
    [SerializeField] private Button cardButton;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rarityText;
    [SerializeField] private Image backgroundImage;

    public Button CardButton => cardButton;
    public TMP_Text NameText => nameText;
    public Image IconImage => iconImage;
    public TMP_Text DescriptionText => descriptionText;
    public TMP_Text RarityText => rarityText;
    public Image BackgroundImage => backgroundImage;

    private void Reset()
    {
        cardButton = GetComponent<Button>();
    }

    public bool Validate()
    {
        bool valid = true;

        if (cardButton == null)
        {
            Debug.LogError("[UpgradeCardUI] Missing Button.", this);
            valid = false;
        }

        if (nameText == null)
        {
            Debug.LogError("[UpgradeCardUI] Name Text is missing.", this);
            valid = false;
        }

        if (iconImage == null)
        {
            Debug.LogError("[UpgradeCardUI] Icon Image is missing.", this);
            valid = false;
        }

        if (descriptionText == null)
        {
            Debug.LogError("[UpgradeCardUI] Description Text is missing.", this);
            valid = false;
        }

        if (rarityText == null)
        {
            Debug.LogError("[UpgradeCardUI] Rarity Text is missing.", this);
            valid = false;
        }

        return valid;
    }
}
