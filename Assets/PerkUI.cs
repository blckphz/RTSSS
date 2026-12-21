using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class PerkUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UpdateManager updateManager;
    [SerializeField] private tooltipManager tooltip;

    [Header("Perk Image Slots")]
    [SerializeField] private Image[] perkImages;

    [Header("Stack Badges")]
    [Tooltip("One per perk slot, in the same order. Shown when a ring was bought more than once.")]
    [SerializeField] private GameObject[] countBadges;
    [SerializeField] private TMP_Text[] countTexts;

    private int displayedTotal = -1;

    private List<UpgradeSO> displayedPerks =
        new List<UpgradeSO>();

    private void Start()
    {
        if (updateManager == null)
            updateManager = UpdateManager.Instance;

        FindTooltip();

        // Add hover handlers to all perk images
        for (int i = 0; i < perkImages.Length; i++)
        {
            if (perkImages[i] == null)
                continue;

            PerkHoverHandler handler =
                perkImages[i].GetComponent<PerkHoverHandler>();

            if (handler == null)
            {
                handler = perkImages[i].gameObject
                    .AddComponent<PerkHoverHandler>();
            }

            handler.Initialize(this, i);
        }

        RefreshPerks();
    }

    private void Update()
    {
        if (updateManager == null)
            return;

        List<UpgradeSO> purchased = DistinctPerks();

        if (!ArePerksTheSame(purchased) ||
            updateManager.GetPurchasedUpgrades().Count != displayedTotal)
        {
            RefreshPerks();
        }
    }

    public void ShowPerkTooltip(int index)
    {
        if (index < 0 || index >= displayedPerks.Count)
            return;

        UpgradeSO perk = displayedPerks[index];

        FindTooltip();

        if (perk == null || tooltip == null)
            return;

        // Name and what it did this run (tiles jumped, HP healed...).
        tooltip.ShowUpgradeTooltip(perk);
    }

    private void FindTooltip()
    {
        if (tooltip == null)
            tooltip = FindFirstObjectByType<tooltipManager>();
    }

    public void HidePerkTooltip()
    {
        if (tooltip != null)
            tooltip.HideTooltip();
    }

    public void RefreshPerks()
    {
        if (updateManager == null)
            updateManager = UpdateManager.Instance;

        if (updateManager == null)
            return;

        // One icon per upgrade, even when a ring was bought several times.
        List<UpgradeSO> purchased = DistinctPerks();

        displayedPerks = new List<UpgradeSO>(purchased);
        displayedTotal = updateManager.GetPurchasedUpgrades().Count;

        for (int i = 0; i < perkImages.Length; i++)
        {
            if (perkImages[i] == null)
                continue;

            if (i < purchased.Count &&
                purchased[i] != null &&
                purchased[i].Icon != null)
            {
                perkImages[i].sprite = purchased[i].Icon;
                perkImages[i].enabled = true;
                perkImages[i].gameObject.SetActive(true);
                SetCount(i, updateManager.GetPurchaseCount(purchased[i]));
            }
            else
            {
                perkImages[i].sprite = null;
                perkImages[i].enabled = false;
                perkImages[i].gameObject.SetActive(false);
                SetCount(i, 0);
            }
        }
    }

    // "x2", "x3"... on a slot; hidden for a single copy.
    private void SetCount(int slot, int count)
    {
        if (countBadges != null && slot < countBadges.Length && countBadges[slot] != null)
            countBadges[slot].SetActive(count > 1);

        if (countTexts != null && slot < countTexts.Length && countTexts[slot] != null)
            countTexts[slot].text = "x" + count;
    }

    private List<UpgradeSO> DistinctPerks()
    {
        var result = new List<UpgradeSO>();
        foreach (UpgradeSO upgrade in updateManager.GetPurchasedUpgrades())
        {
            if (!result.Contains(upgrade))
                result.Add(upgrade);
        }
        return result;
    }

    private bool ArePerksTheSame(List<UpgradeSO> purchased)
    {
        if (purchased.Count != displayedPerks.Count)
            return false;

        for (int i = 0; i < purchased.Count; i++)
        {
            if (purchased[i] != displayedPerks[i])
                return false;
        }

        return true;
    }
}

public class PerkHoverHandler : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler
{
    private PerkUI perkUI;
    private int perkIndex;

    public void Initialize(PerkUI ui, int index)
    {
        perkUI = ui;
        perkIndex = index;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        perkUI?.ShowPerkTooltip(perkIndex);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        perkUI?.HidePerkTooltip();
    }
}
