
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class PerkUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private UpdateManager updateManager;
    [SerializeField] private tooltipManager tooltip;

    [Header("Perk Image Slots")]
    [SerializeField] private Image[] perkImages;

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

        List<UpgradeSO> purchased =
            updateManager.GetPurchasedUpgrades();

        if (!ArePerksTheSame(purchased))
        {
            RefreshPerks();
        }
    }

    // =========================================================
    // SHOW PERK TOOLTIP
    // =========================================================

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

    // =========================================================
    // HIDE PERK TOOLTIP
    // =========================================================

    public void HidePerkTooltip()
    {
        if (tooltip != null)
            tooltip.HideTooltip();
    }

    // =========================================================
    // REFRESH PERKS
    // =========================================================

    public void RefreshPerks()
    {
        if (updateManager == null)
            updateManager = UpdateManager.Instance;

        if (updateManager == null)
            return;

        List<UpgradeSO> purchased =
            updateManager.GetPurchasedUpgrades();

        displayedPerks = new List<UpgradeSO>(purchased);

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
            }
            else
            {
                perkImages[i].sprite = null;
                perkImages[i].enabled = false;
                perkImages[i].gameObject.SetActive(false);
            }
        }
    }

    // =========================================================
    // CHECK IF PERKS CHANGED
    // =========================================================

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

// =============================================================
// PERK HOVER HANDLER
// =============================================================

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
