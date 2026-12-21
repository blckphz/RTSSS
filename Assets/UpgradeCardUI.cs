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
            valid = false;
        }

        if (nameText == null)
        {
            valid = false;
        }

        if (iconImage == null)
        {
            valid = false;
        }

        if (descriptionText == null)
        {
            valid = false;
        }

        if (rarityText == null)
        {
            valid = false;
        }

        return valid;
    }
}
