using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BusinessUpgradeUI : MonoBehaviour
{
    public static BusinessUpgradeUI Instance { get; private set; }

    [Header("Panel / Controls")]
    [SerializeField] private GameObject upgradePanel;
    [SerializeField] private GameObject joystickArea;
    [SerializeField] private Button closeButton;

    [Header("Station Info")]
    [SerializeField] private Image stationIcon;
    [SerializeField] private Sprite ovenIcon;
    [SerializeField] private Sprite tipBoxIcon;
    [SerializeField] private TMP_Text stationNameText;
    [SerializeField] private Image levelProgress;
    [SerializeField] private TMP_Text stationLevelText;

    [Header("Summary")]
    [SerializeField] private TMP_Text productNameText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private TMP_Text timeText;

    [Header("Price Upgrade Row")]
    [SerializeField] private TMP_Text priceTitleText;
    [SerializeField] private TMP_Text priceLevelText;
    [SerializeField] private TMP_Text priceCurrentText;
    [SerializeField] private TMP_Text priceNextText;
    [SerializeField] private Button priceUpgradeButton;
    [SerializeField] private TMP_Text priceCostText;

    [Header("Speed Upgrade Row (Inactive)")]
    [SerializeField] private TMP_Text speedTitleText;
    [SerializeField] private TMP_Text speedLevelText;
    [SerializeField] private TMP_Text speedCurrentText;
    [SerializeField] private TMP_Text speedNextText;
    [SerializeField] private Button speedUpgradeButton;
    [SerializeField] private TMP_Text speedCostText;

    public bool IsOpen { get; private set; }
    private InteractionZone activeZone;
    private StandUpgrade activeStand;
    private OvenStand activeOven;
    private TipBox activeTipBox;
    private float previousTimeScale;
    private bool previousJoystickState;

    private static bool SaveReady =>
        SaveManager.Instance == null || SaveManager.Instance.IsLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        // The controller must live outside the panel it hides.
        if (upgradePanel == null || upgradePanel == gameObject ||
            transform.IsChildOf(upgradePanel.transform) ||
            closeButton == null || priceUpgradeButton == null ||
            speedUpgradeButton == null ||
            (joystickArea != null && (joystickArea == gameObject ||
             transform.IsChildOf(joystickArea.transform))))
        {
            Debug.LogError("[BusinessUpgradeUI] Check panel, button and controller references.", this);
            enabled = false;
            return;
        }

        Instance = this;
        upgradePanel.SetActive(false);
        closeButton.onClick.AddListener(Close);
        priceUpgradeButton.onClick.AddListener(PurchasePriceUpgrade);
        speedUpgradeButton.interactable = false;
    }

    public bool TryOpen(InteractionZone source, StandUpgrade stand)
    {
        if (!CanOpen(source) || stand == null ||
            !stand.isActiveAndEnabled || stand.Data == null)
            return false;

        OvenStand oven = stand.GetComponent<OvenStand>();
        if (oven == null || !oven.IsAvailable)
            return false;

        activeStand = stand;
        activeOven = oven;
        activeTipBox = null;
        Open(source);
        return true;
    }

    public bool TryOpen(InteractionZone source, TipBox tipBox)
    {
        if (!CanOpen(source) || tipBox == null || !tipBox.IsAvailable)
            return false;

        activeStand = null;
        activeOven = null;
        activeTipBox = tipBox;
        Open(source);
        return true;
    }

    private bool CanOpen(InteractionZone source)
    {
        return isActiveAndEnabled && !IsOpen && SaveReady &&
               Time.timeScale > 0f && source != null &&
               source.isActiveAndEnabled && source.IsPlayerInside &&
               source.Player != null;
    }

    private void Open(InteractionZone source)
    {
        activeZone = source;
        previousTimeScale = Time.timeScale;
        previousJoystickState = joystickArea != null && joystickArea.activeSelf;
        IsOpen = true;

        if (joystickArea != null)
            joystickArea.SetActive(false);

        Time.timeScale = 0f;
        upgradePanel.SetActive(true);
        RefreshUI();
    }

    public void Close()
    {
        if (!IsOpen)
            return;

        IsOpen = false;
        activeZone = null;
        activeStand = null;
        activeOven = null;
        activeTipBox = null;

        if (upgradePanel != null)
            upgradePanel.SetActive(false);

        Time.timeScale = previousTimeScale;
        if (joystickArea != null)
            joystickArea.SetActive(previousJoystickState);
    }

    public void CloseFor(InteractionZone source)
    {
        if (IsOpen && source == activeZone)
            Close();
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        bool validStand = activeStand != null && activeStand.isActiveAndEnabled &&
                          activeStand.Data != null && activeOven != null && activeOven.IsAvailable;
        bool validTip = activeTipBox != null && activeTipBox.IsAvailable;

        if (!SaveReady || activeZone == null ||
            !activeZone.isActiveAndEnabled || !activeZone.IsPlayerInside ||
            activeZone.Player == null || !upgradePanel.activeInHierarchy ||
            (!validStand && !validTip))
        {
            Close();
            return;
        }

        RefreshUI();
    }

    private void RefreshUI()
    {
        if (activeStand != null && activeOven != null)
        {
            var stand = activeStand;
            string productName = stand.ProductItem != null
                ? stand.ProductItem.displayName : "Dessert";
            string standName = string.IsNullOrWhiteSpace(stand.Data.standName)
                ? activeOven.gameObject.name : stand.Data.standName;

            SetStation(ovenIcon != null ? ovenIcon : stand.Data.standIcon,
                standName, productName, stand.PriceLevel, stand.UnlockedPriceLevelLimit);

            SetText(timeText, activeOven.bakeTimePerItem.ToString("0.0") + "s");
            SetText(speedCurrentText, activeOven.bakeTimePerItem.ToString("0.0") + "s");

            SetPriceRow("Product Price", stand.PriceLevel, stand.CurrentSellPrice,
                stand.NextSellPrice, stand.RemainingCost, stand.IsPriceMaxed,
                stand.IsPriceLocked, stand.HasValidUpgrade, stand.CanUpgradePrice());
        }
        else if (activeTipBox != null)
        {
            var tip = activeTipBox;
            SetStation(tipBoxIcon, "TipBox", "Tip per Sale",
                tip.TipLevel, tip.UnlockedTipLevelLimit);

            SetText(timeText, "-");
            SetText(speedCurrentText, "-");

            SetPriceRow("Tip Amount", tip.TipLevel, tip.CurrentTipAmount,
                tip.NextTipAmount, tip.RemainingCost, tip.IsMaxed,
                tip.IsLocked, tip.HasValidUpgrade, CanBuyTip(tip));
        }

        SetText(speedTitleText, activeTipBox != null ? "Speed Upgrade" : "Baking Speed");
        SetText(speedLevelText, "-");
        SetText(speedNextText, "-");
        SetText(speedCostText, "SOON");
        speedUpgradeButton.interactable = false;
    }

    private void SetStation(Sprite icon, string stationName, string productName,
        int level, int limit)
    {
        if (stationIcon != null && stationIcon.sprite != icon)
            stationIcon.sprite = icon;
        SetText(stationNameText, stationName);
        SetText(productNameText, productName);
        SetText(stationLevelText, $"Lv. {level}/{limit}");
        if (levelProgress != null)
            levelProgress.fillAmount = Mathf.Clamp01((float)level / Mathf.Max(1, limit));
    }

    private void SetPriceRow(string title, int level, int current, int next,
        int cost, bool maxed, bool locked, bool valid, bool affordable)
    {
        SetText(priceTitleText, title);
        SetText(priceLevelText, $"Lv. {level}");
        SetText(priceText, current.ToString());
        SetText(priceCurrentText, current.ToString());
        SetText(priceNextText, maxed ? "-" : next.ToString());

        string costLabel = maxed ? "MAX" : locked ? "LOCKED" :
            !valid ? "N/A" : cost.ToString();
        SetText(priceCostText, costLabel);
        priceUpgradeButton.interactable = SaveReady && valid && affordable;
    }

    private bool CanBuyTip(TipBox tip)
    {
        var player = PlayerInventory.Instance;
        return SaveReady && tip != null && tip.HasValidUpgrade &&
               player != null && (tip.RemainingCost == 0 ||
               player.GetCount(tip.MoneyItem) >= tip.RemainingCost);
    }

    private void PurchasePriceUpgrade()
    {
        if (!IsOpen || !SaveReady || activeZone == null ||
            !activeZone.isActiveAndEnabled || !activeZone.IsPlayerInside)
            return;

        if (activeStand != null && activeOven != null && activeOven.IsAvailable)
            activeStand.TryUpgradePrice();
        else if (CanBuyTip(activeTipBox))
            activeTipBox.PayUpgrade(activeTipBox.RemainingCost);

        if (IsOpen)
            RefreshUI();
    }

    private static void SetText(TMP_Text label, string value)
    {
        if (label != null && label.text != value)
            label.text = value;
    }

    private void OnDisable()
    {
        Close();
    }

    private void OnDestroy()
    {
        if (closeButton != null)
            closeButton.onClick.RemoveListener(Close);
        if (priceUpgradeButton != null)
            priceUpgradeButton.onClick.RemoveListener(PurchasePriceUpgrade);
        if (Instance == this)
            Instance = null;
    }
}
