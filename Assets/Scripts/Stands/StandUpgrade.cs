using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns the price level and partial payments of one product stand.</summary>
[RequireComponent(typeof(OvenStand))]
public class StandUpgrade : MonoBehaviour, ISaveable
{
    public enum UpgradeType { ProductPrice }

    [Header("Upgrade Data")]
    [SerializeField] private StandUpgradeData data;
    [Header("Items")]
    [SerializeField] private ItemData productItem;
    [SerializeField] private ItemData moneyItem;
    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;

    public StandUpgradeData Data => data;
    public ItemData ProductItem => productItem;
    public ItemData MoneyItem => moneyItem;
    public int PriceLevel { get; private set; }
    public int PricePaid { get; private set; }
    public int MaxPriceLevel => data != null ? data.MaxPriceLevel : 0;
    public bool IsPriceMaxed => PriceLevel >= MaxPriceLevel;
    public int BaseSellPrice => productItem != null ? Mathf.Max(0, productItem.sellPrice) : 0;
    public int CurrentSellPrice => data != null ? data.GetSellPrice(PriceLevel, BaseSellPrice) : BaseSellPrice;
    public int NextSellPrice => GetNextPriceUpgrade() != null ? Mathf.Max(0, GetNextPriceUpgrade().sellPrice) : CurrentSellPrice;
    public int NextPriceUpgradeCost => Mathf.Max(0, GetNextPriceUpgrade()?.cost ?? 0);
    public int RemainingCost => Mathf.Max(0, NextPriceUpgradeCost - PricePaid);
    public float PaymentProgress01 => IsPriceMaxed ? 1f : NextPriceUpgradeCost > 0 ? Mathf.Clamp01((float)PricePaid / NextPriceUpgradeCost) : 0f;
    public bool HasValidUpgrade
    {
        get
        {
            var next = GetNextPriceUpgrade();
            return isActiveAndEnabled && productItem != null && moneyItem != null && next != null && next.cost >= 0 && next.sellPrice >= CurrentSellPrice;
        }
    }

    public event Action Upgraded;
    public event Action<UpgradeType> PaymentChanged;
    public event Action<UpgradeType, int> UpgradePurchased;

    private OvenStand oven;
    private static readonly List<StandUpgrade> activeStands = new List<StandUpgrade>();
    public string SaveId
    {
        get
        {
            if (oven == null) oven = GetComponent<OvenStand>();
            return oven != null ? oven.SaveId : string.Empty;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => activeStands.Clear();

    private void Awake()
    {
        if (data == null || productItem == null || moneyItem == null || string.IsNullOrWhiteSpace(SaveId))
            Debug.LogError($"[StandUpgrade] {name}: Missing references or save ID.", this);
    }

    private void OnEnable()
    {
        if (FindForProduct(productItem) != null && FindForProduct(productItem) != this)
            Debug.LogWarning($"[StandUpgrade] Duplicate product: {productItem.displayName}", this);
        if (!activeStands.Contains(this)) activeStands.Add(this);
    }

    private void OnDisable() => activeStands.Remove(this);

    public static StandUpgrade FindForProduct(ItemData item)
    {
        if (item == null) return null;
        foreach (var stand in activeStands)
            if (stand != null && stand.isActiveAndEnabled && stand.Data != null && stand.ProductItem == item)
                return stand;
        return null;
    }

    public StandUpgradeData.PriceUpgradeLevel GetNextPriceUpgrade() => data != null ? data.GetNextPriceUpgrade(PriceLevel) : null;

    public bool CanUpgradePrice()
    {
        var player = PlayerInventory.Instance;
        return HasValidUpgrade && player != null && (RemainingCost == 0 || player.Has(moneyItem, RemainingCost));
    }

    public int PayUpgrade(int requestedAmount)
    {
        if (!HasValidUpgrade || PlayerInventory.Instance == null) return 0;
        var player = PlayerInventory.Instance;
        if (RemainingCost == 0)
        {
            CompleteUpgrade();
            return 0;
        }

        int amount = Mathf.Min(Mathf.Max(0, requestedAmount), RemainingCost, player.GetCount(moneyItem));
        if (amount <= 0 || !player.TryRemove(moneyItem, amount)) return 0;

        PricePaid += amount;
        SaveManager.MarkDirty();
        if (RemainingCost == 0) CompleteUpgrade();
        else PaymentChanged?.Invoke(UpgradeType.ProductPrice);
        return amount;
    }

    public bool TryUpgradePrice()
    {
        if (!CanUpgradePrice()) return false;
        int previous = PriceLevel;
        PayUpgrade(RemainingCost);
        return PriceLevel > previous;
    }

    private void CompleteUpgrade()
    {
        if (!HasValidUpgrade || RemainingCost != 0) return;
        PriceLevel++;
        PricePaid = 0;
        SaveManager.MarkDirty();
        SoundPlayer.Play(upgradeSFX);
        VfxSpawner.Spawn(upgradeVFX, transform.position, upgradeVFXColor);
        UpgradePurchased?.Invoke(UpgradeType.ProductPrice, PriceLevel);
        Upgraded?.Invoke();
        PaymentChanged?.Invoke(UpgradeType.ProductPrice);
    }

    public void OnNewGame()
    {
        PriceLevel = 0;
        PricePaid = 0;
    }

    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(SaveId)) return;
        if (saveData.standUpgrades == null) saveData.standUpgrades = new List<SaveData.StandUpgradeState>();
        saveData.standUpgrades.Add(new SaveData.StandUpgradeState { id = SaveId, priceLevel = PriceLevel, pricePaid = PricePaid });
    }

    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();
        if (saveData.standUpgrades == null || string.IsNullOrWhiteSpace(SaveId)) return;
        foreach (var state in saveData.standUpgrades)
        {
            if (state == null || state.id != SaveId) continue;
            PriceLevel = Mathf.Clamp(state.priceLevel, 0, MaxPriceLevel);
            PricePaid = Mathf.Clamp(state.pricePaid, 0, NextPriceUpgradeCost);
            break;
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Upgrade Product Price")]
    private void TestUpgradePrice()
    {
        if (Application.isPlaying && !TryUpgradePrice())
            Debug.LogWarning($"[StandUpgrade] {name}: Upgrade unavailable.", this);
    }

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (Application.isPlaying)
            Debug.Log($"[StandUpgrade] {SaveId} | Price Level: {PriceLevel}/{MaxPriceLevel} | Selling Price: {CurrentSellPrice} | Paid: {PricePaid}/{NextPriceUpgradeCost}", this);
    }
#endif
}
