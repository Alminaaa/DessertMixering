using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ComradeWorkersUI : MonoBehaviour
{
    [Serializable]
    public class CountControls
    {
        public Button minusButton;
        public TMP_Text countText;
        public Button plusButton;

        public void Refresh(int count, bool canRemove, bool canAdd)
        {
            string value = count.ToString();
            if (countText != null && countText.text != value)
                countText.text = value;

            if (minusButton != null)
                minusButton.interactable = canRemove;

            if (plusButton != null)
                plusButton.interactable = canAdd;
        }
    }

    [Header("Scene References")]
    [SerializeField] private ComradeAssignment assignment;
    [SerializeField] private EnemyArea pudingArea;
    [SerializeField] private EnemyArea sutlacArea;

    [Header("Mixer Controls")]
    [SerializeField] private CountControls mixerPuding = new CountControls();
    [SerializeField] private CountControls mixerSutlac = new CountControls();

    [Header("Cooked Carrier Controls")]
    [SerializeField] private string pudingRouteId = "puding_cooked";
    [SerializeField] private string sutlacRouteId = "sutlac_cooked";
    [SerializeField] private CountControls carrierPuding = new CountControls();
    [SerializeField] private CountControls carrierSutlac = new CountControls();

    [Header("Cashier Controls")]
    [SerializeField] private CashierNPC cashier;
    [SerializeField] private CountControls cashierControls = new CountControls();
    [SerializeField] private Button cashierUpgradeButton;
    [SerializeField] private TMP_Text cashierUpgradeCostText;
    [SerializeField] private TMP_Text cashierLevelText;

    [Header("Role Upgrades")]
    [SerializeField] private ComradeUpgrade upgrades;
    [SerializeField] private Button mixerUpgradeButton;
    [SerializeField] private TMP_Text mixerUpgradeCostText;
    [SerializeField] private TMP_Text mixerLevelText;
    [SerializeField] private Button carrierUpgradeButton;
    [SerializeField] private TMP_Text carrierUpgradeCostText;
    [SerializeField] private TMP_Text carrierLevelText;

    [Header("Optional Feedback")]
    [SerializeField] private TMP_Text statusText;

    private bool Ready =>
        assignment != null && assignment.isActiveAndEnabled &&
        (SaveManager.Instance == null || SaveManager.Instance.IsLoaded);

    private void OnEnable()
    {
        if (assignment == null)
            assignment = FindFirstObjectByType<ComradeAssignment>();

        if (cashier == null)
        {
            var cashiers = FindObjectsByType<CashierNPC>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (cashiers.Length == 1)
                cashier = cashiers[0];
        }

        if (assignment != null)
        {
            if (upgrades == null) upgrades = assignment.GetComponent<ComradeUpgrade>();
            var save = assignment.GetComponent<ComradeSave>();
            if (save != null)
            {
                if (pudingArea == null) pudingArea = save.FindArea("area_puding");
                if (sutlacArea == null) sutlacArea = save.FindArea("area_sutlac");
            }
        }
        ResolveCardReferences();
        BindButtons(true);
        SetStatus("");
        RefreshUI();
    }

    private void OnDisable()
    {
        BindButtons(false);
    }

    // Refresh while the menu is open, including when gameplay is paused.
    private void Update()
    {
        RefreshUI();
    }

    private void BindButtons(bool add)
    {
        Bind(mixerPuding, AddPudingMixer, RemovePudingMixer, add);
        Bind(mixerSutlac, AddSutlacMixer, RemoveSutlacMixer, add);
        Bind(carrierPuding, AddPudingCarrier, RemovePudingCarrier, add);
        Bind(carrierSutlac, AddSutlacCarrier, RemoveSutlacCarrier, add);
        Bind(cashierControls, StartCashier, StopCashier, add);
        BindUpgrade(mixerUpgradeButton, UpgradeMixer, add);
        BindUpgrade(carrierUpgradeButton, UpgradeCarrier, add);
        if (cashierUpgradeButton != null)
        {
            if (add) cashierUpgradeButton.onClick.AddListener(UpgradeCashier);
            else cashierUpgradeButton.onClick.RemoveListener(UpgradeCashier);
        }
    }

    private static void Bind(CountControls controls,
        UnityEngine.Events.UnityAction plus,
        UnityEngine.Events.UnityAction minus, bool add)
    {
        if (controls == null) return;

        if (controls.plusButton != null)
        {
            if (add) controls.plusButton.onClick.AddListener(plus);
            else controls.plusButton.onClick.RemoveListener(plus);
        }

        if (controls.minusButton != null)
        {
            if (add) controls.minusButton.onClick.AddListener(minus);
            else controls.minusButton.onClick.RemoveListener(minus);
        }
    }

    private void AddPudingMixer() => ChangeMixer(pudingArea, true);
    private void RemovePudingMixer() => ChangeMixer(pudingArea, false);
    private void AddSutlacMixer() => ChangeMixer(sutlacArea, true);
    private void RemoveSutlacMixer() => ChangeMixer(sutlacArea, false);

    private void AddPudingCarrier() => ChangeCarrier(pudingRouteId, true);
    private void RemovePudingCarrier() => ChangeCarrier(pudingRouteId, false);
    private void AddSutlacCarrier() => ChangeCarrier(sutlacRouteId, true);
    private void RemoveSutlacCarrier() => ChangeCarrier(sutlacRouteId, false);

    private void RefreshUI()
    {
        RefreshCashier();
        RefreshRole(true, mixerUpgradeButton, mixerUpgradeCostText, mixerLevelText);
        RefreshRole(false, carrierUpgradeButton, carrierUpgradeCostText, carrierLevelText);
        if (!Ready)
        {
            mixerPuding?.Refresh(0, false, false);
            mixerSutlac?.Refresh(0, false, false);
            carrierPuding?.Refresh(0, false, false);
            carrierSutlac?.Refresh(0, false, false);
            return;
        }

        RefreshMixer(mixerPuding, pudingArea);
        RefreshMixer(mixerSutlac, sutlacArea);
        RefreshCarrier(carrierPuding, pudingRouteId);
        RefreshCarrier(carrierSutlac, sutlacRouteId);
    }

    private void RefreshMixer(CountControls controls, EnemyArea area)
    {
        int count = area != null ? assignment.GetAssignedCount(area) : 0;
        controls?.Refresh(count, count > 0, CanAddMixer(area));
    }

    private bool CanAddMixer(EnemyArea area)
    {
        return Ready && area != null && area.isActiveAndEnabled &&
               assignment.CanAddMixerToArea(area);
    }

    private bool IsCookedRoute(string routeId)
    {
        if (!Ready) return false;
        var route = assignment.FindCarrierRoute(routeId);
        return route != null &&
               route.mode == CarrierComrade.TransportMode.CookedDelivery;
    }

    private bool CanAddCarrier(string routeId)
    {
        return IsCookedRoute(routeId) &&
               assignment.CanAddCookedCarrier(routeId);
    }

    private bool CanRemoveCarrier(string routeId)
    {
        if (!IsCookedRoute(routeId)) return false;

        foreach (var carrier in assignment.Carriers)
        {
            if (carrier != null && carrier.isActiveAndEnabled &&
                !carrier.Retiring &&
                assignment.GetCarrierRouteId(carrier) == routeId)
                return true;
        }

        return false;
    }

    private void RefreshCarrier(CountControls controls, string routeId)
    {
        int count = IsCookedRoute(routeId)
            ? assignment.GetAssignedCarrierCount(routeId) : 0;

        controls?.Refresh(count, CanRemoveCarrier(routeId),
            CanAddCarrier(routeId));
    }

    private void ChangeMixer(EnemyArea area, bool add)
    {
        if (!Ready || area == null) return;

        bool success = add
            ? CanAddMixer(area) && assignment.AddMixerToArea(area)
            : assignment.RemoveMixerFromArea(area);

        SetStatus(success ? "" : "No available mixer or assignment.");
        RefreshUI();
    }

    private void ChangeCarrier(string routeId, bool add)
    {
        if (!IsCookedRoute(routeId)) return;

        bool success = add
            ? CanAddCarrier(routeId) && assignment.AddCarrierToRoute(routeId)
            : CanRemoveCarrier(routeId) && assignment.RemoveCarrierFromRoute(routeId);

        SetStatus(success ? "" : "No available carrier or route.");
        RefreshUI();
    }

    private bool CashierReady =>
        cashier != null && cashier.IsAvailable &&
        (SaveManager.Instance == null || SaveManager.Instance.IsLoaded);

    private void RefreshCashier()
    {
        bool ready = CashierReady;
        bool working = ready && cashier.IsWorking;
        cashierControls?.Refresh(working ? 1 : 0, working, ready && !working);

        if (cashierLevelText != null)
            cashierLevelText.text = ready ? $"Lv. {cashier.SpeedLevel}" : "LOCKED";

        string label = "LOCKED";
        bool canPurchase = false;
        if (ready)
        {
            if (cashier.IsMaxed) label = "MAX";
            else if (cashier.IsLocked) label = "LOCKED";
            else if (cashier.HasValidUpgrade)
            {
                label = cashier.RemainingCost.ToString();
                canPurchase = CanUpgradeCashier();
            }
            else label = "UNAVAILABLE";
        }

        if (ready && cashierLevelText == null) label = $"Lv. {cashier.SpeedLevel}\n{label}";
        if (cashierUpgradeCostText != null &&
            cashierUpgradeCostText.text != label)
            cashierUpgradeCostText.text = label;

        if (cashierUpgradeButton != null)
            cashierUpgradeButton.interactable = canPurchase;
    }

    private void StartCashier() => ChangeCashier(true);
    private void StopCashier() => ChangeCashier(false);

    private void ChangeCashier(bool working)
    {
        if (!CashierReady) return;
        cashier.SetWorking(working);
        SetStatus("");
        RefreshUI();
    }

    private bool CanUpgradeCashier()
    {
        return CashierReady && cashier.HasValidUpgrade &&
               PlayerInventory.Instance != null &&
               PlayerInventory.Instance.GetCount(cashier.MoneyItem) >= cashier.RemainingCost;
    }

    private void UpgradeCashier()
    {
        if (!CanUpgradeCashier()) return;
        int previous = cashier.SpeedLevel;
        cashier.PayUpgrade(cashier.RemainingCost);
        SetStatus(cashier.SpeedLevel > previous ? "" : "Upgrade unavailable.");
        RefreshUI();
    }

    // The provided Canvas has these exact card paths. Inspector assignments
    // take precedence, but prefab-to-scene references can remain empty.
    private void ResolveCardReferences()
    {
        ResolveCount(mixerPuding, "WorkerCard_01/DonutControls");
        ResolveCount(mixerSutlac, "WorkerCard_01/CroissantControls");
        ResolveCount(carrierPuding, "WorkerCard_02/DonutControls");
        ResolveCount(carrierSutlac, "WorkerCard_02/CroissantControls");
        ResolveCount(cashierControls, "WorkerCard_03/LightningControls");
        ResolveAction("WorkerCard_01/ActionButton", ref mixerUpgradeButton, ref mixerUpgradeCostText);
        ResolveAction("WorkerCard_02/ActionButton", ref carrierUpgradeButton, ref carrierUpgradeCostText);
        ResolveAction("WorkerCard_03/ActionButton", ref cashierUpgradeButton, ref cashierUpgradeCostText);
    }

    private T At<T>(string path) where T : Component
    {
        var child = transform.Find(path);
        return child != null ? child.GetComponent<T>() : null;
    }

    private void ResolveCount(CountControls controls, string path)
    {
        if (controls == null) return;
        if (controls.minusButton == null) controls.minusButton = At<Button>(path + "/MinusButton");
        if (controls.plusButton == null) controls.plusButton = At<Button>(path + "/PlusButton");
        if (controls.countText == null) controls.countText = At<TMP_Text>(path + "/CountText");
    }

    private void ResolveAction(string path, ref Button button, ref TMP_Text label)
    {
        if (button == null) button = At<Button>(path);
        if (label == null && button != null) label = button.GetComponentInChildren<TMP_Text>(true);
    }

    private static void BindUpgrade(Button button, UnityEngine.Events.UnityAction action, bool add)
    {
        if (button == null) return;
        if (add) button.onClick.AddListener(action);
        else button.onClick.RemoveListener(action);
    }

    private void RefreshRole(bool mixer, Button button, TMP_Text label, TMP_Text levelLabel)
    {
        bool available = Ready && upgrades != null;
        int level = available ? upgrades.GetRoleLevel(mixer) : 1;
        string value = "LOCKED";
        bool canBuy = false;
        if (available)
        {
            if (upgrades.IsRoleMaxed(mixer)) value = "MAX";
            else if (upgrades.TryGetRoleCost(mixer, out int cost))
            {
                value = cost.ToString();
                canBuy = PlayerInventory.Instance != null &&
                    PlayerInventory.Instance.GetCount(upgrades.MoneyItem) >= cost;
            }
        }
        string levelValue = $"Lv. {level}";
        if (levelLabel != null && levelLabel.text != levelValue) levelLabel.text = levelValue;
        if (levelLabel == null) value = levelValue + "\n" + value;
        if (label != null && label.text != value) label.text = value;
        if (button != null) button.interactable = canBuy;
    }

    private void UpgradeMixer() => UpgradeRole(true);
    private void UpgradeCarrier() => UpgradeRole(false);
    private void UpgradeRole(bool mixer)
    {
        if (!Ready || upgrades == null) return;
        bool success = upgrades.TryUpgradeRole(mixer, assignment.transform.position);
        SetStatus(success ? "" : "Upgrade unavailable.");
        RefreshUI();
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }
}
