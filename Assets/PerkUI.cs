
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

    [Header("Player")]
    [Tooltip("Player 1 = 0, Player 2 = 1")]
    [SerializeField] private int displayedPlayer = 0;

    [Header("Perk Image Slots")]
    [SerializeField] private Image[] perkImages;

    [Header("Stack Badges")]
    [SerializeField] private GameObject[] countBadges;
    [SerializeField] private TMP_Text[] countTexts;

    private int displayedTotal = -1;

    private List<UpgradeSO> displayedPerks =
        new List<UpgradeSO>();

    private void Awake()
    {
        displayedPlayer = Mathf.Clamp(displayedPlayer, 0, 1);
    }

    private void OnEnable()
    {
        RoundManager.ActivePlayerChanged += HandleActivePlayerChanged;

        // Initialize using the currently active player.
        SetPlayer(RoundManager.ActivePlayer);
    }

    private void OnDisable()
    {
        RoundManager.ActivePlayerChanged -= HandleActivePlayerChanged;
    }

    private void Start()
    {
        if (updateManager == null)
            updateManager = UpdateManager.Instance;

        FindTooltip();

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
            updateManager = UpdateManager.Instance;

        if (updateManager == null)
            return;

        List<UpgradeSO> purchased = DistinctPerks();

        int total =
            updateManager.GetPurchasedUpgrades(displayedPlayer).Count;

        if (!ArePerksTheSame(purchased) ||
            total != displayedTotal)
        {
            RefreshPerks();
        }
    }

    // Called whenever RoundManager changes the active player.
    private void HandleActivePlayerChanged(int player)
    {
        SetPlayer(player);
    }

    // Switch the shared display to the selected player.
    public void SetPlayer(int player)
    {
        displayedPlayer = Mathf.Clamp(player, 0, 1);

        displayedPerks.Clear();
        displayedTotal = -1;

        HidePerkTooltip();
        RefreshPerks();
    }

    public int GetDisplayedPlayer()
    {
        return displayedPlayer;
    }

    public void ShowPerkTooltip(int index)
    {
        if (index < 0 || index >= displayedPerks.Count)
            return;

        UpgradeSO perk = displayedPerks[index];

        FindTooltip();

        if (perk == null || tooltip == null)
            return;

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

        List<UpgradeSO> purchased = DistinctPerks();

        displayedPerks = new List<UpgradeSO>(purchased);

        displayedTotal =
            updateManager.GetPurchasedUpgrades(displayedPlayer).Count;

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

                SetCount(
                    i,
                    updateManager.GetPurchaseCount(
                        purchased[i],
                        displayedPlayer
                    )
                );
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

    private void SetCount(int slot, int count)
    {
        if (countBadges != null &&
            slot < countBadges.Length &&
            countBadges[slot] != null)
        {
            countBadges[slot].SetActive(count > 1);
        }

        if (countTexts != null &&
            slot < countTexts.Length &&
            countTexts[slot] != null)
        {
            countTexts[slot].text = "x" + count;
        }
    }

    private List<UpgradeSO> DistinctPerks()
    {
        var result = new List<UpgradeSO>();

        foreach (UpgradeSO upgrade in
                 updateManager.GetPurchasedUpgrades(displayedPlayer))
        {
            if (upgrade != null && !result.Contains(upgrade))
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
