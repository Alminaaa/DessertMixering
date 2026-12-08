
using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(OvenStand))]
public class StandUpgrade : MonoBehaviour, ISaveable
{
    public enum UpgradeType
    {
        ProductPrice,
        BakingSpeed,
        PermanentProfit
    }

    [Header("Upgrade Data")]
    [SerializeField] private StandUpgradeData data;

    [Header("Items")]
    [SerializeField] private ItemData productItem;
    [SerializeField] private ItemData moneyItem;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;

    [Header("Threshold Effects (Optional)")]
    [SerializeField] private AudioClip thresholdSFX;
    [SerializeField] private ParticleSystem thresholdVFX;
    [SerializeField] private Color thresholdVFXColor = Color.white;

    [SerializeField, Min(0.1f)]
    private float thresholdVFXScale = 1.5f;

    public StandUpgradeData Data => data;
    public ItemData ProductItem => productItem;

    public int PriceLevel { get; private set; }
    public int BakingLevel { get; private set; }
    public int ProfitLevel { get; private set; }

    // Partial payments for the current upgrade.
    public int PricePaid { get; private set; }
    public int BakingPaid { get; private set; }
    public int ProfitPaid { get; private set; }

    private OvenStand oven;

    public event Action Upgraded;
    public event Action<UpgradeType> PaymentChanged;
    public event Action<UpgradeType, int> UpgradePurchased;
    public event Action<UpgradeType, int> ThresholdReached;

    private static readonly List<StandUpgrade> activeStands =
        new List<StandUpgrade>();

    // ------------------------------------------------ Initialization

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeStands.Clear();
    }

    private void EnsureInitialized()
    {
        if (oven == null)
            oven = GetComponent<OvenStand>();
    }

    private void Awake()
    {
        EnsureInitialized();

        if (data == null ||
            productItem == null ||
            moneyItem == null)
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: Missing references.",
                this);
        }
    }

    private void OnEnable()
    {
        if (!activeStands.Contains(this))
            activeStands.Add(this);
    }

    private void OnDisable()
    {
        activeStands.Remove(this);
    }

    public string SaveId
    {
        get
        {
            EnsureInitialized();

            return oven != null
                ? oven.SaveId
                : string.Empty;
        }
    }

    // ------------------------------------------------ Price

    public int MaxPriceLevel =>
        data != null ? data.MaxPriceLevel : 0;

    public bool IsPriceMaxed =>
        PriceLevel >= MaxPriceLevel;

    public int BaseSellPrice =>
        productItem != null
            ? Mathf.Max(0, productItem.sellPrice)
            : 0;

    public int UpgradedProductPrice =>
        data != null
            ? data.GetSellPrice(PriceLevel, BaseSellPrice)
            : BaseSellPrice;

    public int CurrentSellPrice =>
        CalculateFinalPrice(
            UpgradedProductPrice,
            CurrentProfitMultiplier);

    public int NextSellPrice
    {
        get
        {
            var next = GetNextPriceUpgrade();

            return next != null
                ? CalculateFinalPrice(
                    next.sellPrice,
                    CurrentProfitMultiplier)
                : CurrentSellPrice;
        }
    }

    public int NextPriceUpgradeCost =>
        Mathf.Max(0, GetNextPriceUpgrade()?.cost ?? 0);

    public StandUpgradeData.PriceUpgradeLevel GetNextPriceUpgrade()
    {
        return data != null
            ? data.GetNextPriceUpgrade(PriceLevel)
            : null;
    }

    // ------------------------------------------------ Baking

    public int MaxBakingLevel =>
        data != null ? data.MaxBakingLevel : 0;

    public bool IsBakingMaxed =>
        BakingLevel >= MaxBakingLevel;

    public float BaseBakeTime
    {
        get
        {
            EnsureInitialized();

            return oven != null
                ? oven.BaseBakeTime
                : 2f;
        }
    }

    public float CurrentBakeTime =>
        data != null
            ? data.GetBakeTime(BakingLevel, BaseBakeTime)
            : BaseBakeTime;

    public float NextBakeTime
    {
        get
        {
            var next = GetNextBakingUpgrade();

            return next != null
                ? Mathf.Max(0.1f, next.bakeTime)
                : CurrentBakeTime;
        }
    }

    public int NextBakingUpgradeCost =>
        Mathf.Max(0, GetNextBakingUpgrade()?.cost ?? 0);

    public StandUpgradeData.BakingUpgradeLevel GetNextBakingUpgrade()
    {
        return data != null
            ? data.GetNextBakingUpgrade(BakingLevel)
            : null;
    }

    private void ApplyBakingUpgrade()
    {
        EnsureInitialized();

        if (oven != null)
            oven.SetBakeTime(CurrentBakeTime);
    }

    // ------------------------------------------------ Profit

    public int MaxProfitLevel =>
        data != null ? data.MaxProfitLevel : 0;

    public bool IsProfitMaxed =>
        ProfitLevel >= MaxProfitLevel;

    public float CurrentProfitMultiplier =>
        data != null
            ? data.GetProfitMultiplier(ProfitLevel)
            : 1f;

    public float NextProfitMultiplier
    {
        get
        {
            var next = GetNextProfitUpgrade();

            return next != null
                ? Mathf.Max(1f, next.multiplier)
                : CurrentProfitMultiplier;
        }
    }

    public int NextProfitUpgradeCost =>
        Mathf.Max(0, GetNextProfitUpgrade()?.cost ?? 0);

    public ItemData NextProfitRequiredItem =>
        GetNextProfitUpgrade()?.requiredItem;

    public int NextProfitSellPrice =>
        CalculateFinalPrice(
            UpgradedProductPrice,
            NextProfitMultiplier);

    public StandUpgradeData.ProfitUpgradeLevel GetNextProfitUpgrade()
    {
        return data != null
            ? data.GetNextProfitUpgrade(ProfitLevel)
            : null;
    }

    private static int CalculateFinalPrice(
        int price, float multiplier)
    {
        double result =
            Mathf.Max(0, price) *
            (double)Mathf.Max(1f, multiplier);

        if (result >= int.MaxValue)
            return int.MaxValue;

        return Mathf.Max(
            0,
            (int)Math.Round(result, MidpointRounding.ToEven));
    }

    // ------------------------------------------------ Generic upgrade queries

    public int GetLevel(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.ProductPrice:
                return PriceLevel;

            case UpgradeType.BakingSpeed:
                return BakingLevel;

            case UpgradeType.PermanentProfit:
                return ProfitLevel;

            default:
                return 0;
        }
    }

    public int GetMaxLevel(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.ProductPrice:
                return MaxPriceLevel;

            case UpgradeType.BakingSpeed:
                return MaxBakingLevel;

            case UpgradeType.PermanentProfit:
                return MaxProfitLevel;

            default:
                return 0;
        }
    }

    public bool IsMaxed(UpgradeType type)
    {
        return GetLevel(type) >= GetMaxLevel(type);
    }

    public int GetCost(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.ProductPrice:
                return NextPriceUpgradeCost;

            case UpgradeType.BakingSpeed:
                return NextBakingUpgradeCost;

            case UpgradeType.PermanentProfit:
                return NextProfitUpgradeCost;

            default:
                return 0;
        }
    }

    public ItemData GetRequiredItem(UpgradeType type)
    {
        return type == UpgradeType.PermanentProfit
            ? NextProfitRequiredItem
            : moneyItem;
    }

    public int GetPaid(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.ProductPrice:
                return PricePaid;

            case UpgradeType.BakingSpeed:
                return BakingPaid;

            case UpgradeType.PermanentProfit:
                return ProfitPaid;

            default:
                return 0;
        }
    }

    private void SetPaid(UpgradeType type, int amount)
    {
        amount = Mathf.Max(0, amount);

        switch (type)
        {
            case UpgradeType.ProductPrice:
                PricePaid = amount;
                break;

            case UpgradeType.BakingSpeed:
                BakingPaid = amount;
                break;

            case UpgradeType.PermanentProfit:
                ProfitPaid = amount;
                break;
        }
    }

    public int GetRemainingCost(UpgradeType type)
    {
        return Mathf.Max(0, GetCost(type) - GetPaid(type));
    }

    public float GetPaymentProgress01(UpgradeType type)
    {
        if (IsMaxed(type))
            return 1f;

        int cost = GetCost(type);

        return cost > 0
            ? Mathf.Clamp01((float)GetPaid(type) / cost)
            : 0f;
    }

    // ------------------------------------------------ Validation

    public bool IsUpgradeValid(UpgradeType type)
    {
        if (!isActiveAndEnabled ||
            data == null ||
            IsMaxed(type) ||
            GetRequiredItem(type) == null)
            return false;

        switch (type)
        {
            case UpgradeType.ProductPrice:
            {
                var next = GetNextPriceUpgrade();

                return productItem != null &&
                       next != null &&
                       next.cost >= 0 &&
                       next.sellPrice > UpgradedProductPrice;
            }

            case UpgradeType.BakingSpeed:
            {
                EnsureInitialized();

                var next = GetNextBakingUpgrade();

                return oven != null &&
                       next != null &&
                       next.cost >= 0 &&
                       !float.IsNaN(next.bakeTime) &&
                       !float.IsInfinity(next.bakeTime) &&
                       next.bakeTime >= 0.1f &&
                       next.bakeTime < CurrentBakeTime;
            }

            case UpgradeType.PermanentProfit:
            {
                var next = GetNextProfitUpgrade();

                return productItem != null &&
                       next != null &&
                       next.cost > 0 &&
                       !float.IsNaN(next.multiplier) &&
                       !float.IsInfinity(next.multiplier) &&
                       next.multiplier > CurrentProfitMultiplier;
            }

            default:
                return false;
        }
    }

    public bool CanUpgrade(UpgradeType type)
    {
        if (!IsUpgradeValid(type))
            return false;

        PlayerInventory inventory = PlayerInventory.Instance;

        if (inventory == null)
            return false;

        int remaining = GetRemainingCost(type);

        return remaining == 0 ||
               inventory.Has(GetRequiredItem(type), remaining);
    }

    public bool CanUpgradePrice() =>
        CanUpgrade(UpgradeType.ProductPrice);

    public bool CanUpgradeBaking() =>
        CanUpgrade(UpgradeType.BakingSpeed);

    public bool CanUpgradeProfit() =>
        CanUpgrade(UpgradeType.PermanentProfit);

    // ------------------------------------------------ Partial payment

    /// <summary>
    /// Pays part of the next upgrade.
    /// Completes the upgrade automatically when fully paid.
    /// </summary>
    public int PayUpgrade(UpgradeType type, int requestedAmount)
    {
        if (!IsUpgradeValid(type))
            return 0;

        PlayerInventory inventory = PlayerInventory.Instance;

        if (inventory == null)
            return 0;

        ItemData currency = GetRequiredItem(type);

        int remaining = GetRemainingCost(type);

        // Handles upgrades with zero remaining cost.
        if (remaining == 0)
        {
            CompleteUpgrade(type);
            return 0;
        }

        int amount = Mathf.Min(
            Mathf.Max(0, requestedAmount),
            remaining,
            inventory.GetCount(currency));

        if (amount <= 0)
            return 0;

        if (!inventory.TryRemove(currency, amount))
            return 0;

        SetPaid(type, GetPaid(type) + amount);

        SaveManager.MarkDirty();

        if (GetRemainingCost(type) == 0)
        {
            CompleteUpgrade(type);
        }
        else
        {
            PaymentChanged?.Invoke(type);
        }

        return amount;
    }

    // ------------------------------------------------ Full purchase compatibility

    /// <summary>
    /// Pays the full remaining cost immediately.
    /// Existing editor tests remain supported.
    /// </summary>
    public bool TryUpgrade(UpgradeType type)
    {
        if (!CanUpgrade(type))
            return false;

        int previousLevel = GetLevel(type);

        PayUpgrade(type, GetRemainingCost(type));

        return GetLevel(type) > previousLevel;
    }

    public bool TryUpgradePrice() =>
        TryUpgrade(UpgradeType.ProductPrice);

    public bool TryUpgradeBaking() =>
        TryUpgrade(UpgradeType.BakingSpeed);

    public bool TryUpgradeProfit() =>
        TryUpgrade(UpgradeType.PermanentProfit);

    // ------------------------------------------------ Complete upgrade

    private void CompleteUpgrade(UpgradeType type)
    {
        if (!IsUpgradeValid(type) ||
            GetRemainingCost(type) > 0)
            return;

        int thresholdInterval = 0;

        switch (type)
        {
            case UpgradeType.ProductPrice:
                PriceLevel++;
                thresholdInterval = PriceThresholdInterval;
                break;

            case UpgradeType.BakingSpeed:
                BakingLevel++;
                ApplyBakingUpgrade();
                thresholdInterval = BakingThresholdInterval;
                break;

            case UpgradeType.PermanentProfit:
                ProfitLevel++;
                break;
        }

        // Start the next upgrade with no payment.
        SetPaid(type, 0);

        SaveManager.MarkDirty();

        NotifyUpgrade(
            type,
            GetLevel(type),
            thresholdInterval);

        PaymentChanged?.Invoke(type);

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | {type} upgraded " +
            $"to Level {GetLevel(type)}",
            this);
#endif
    }

    // ------------------------------------------------ Thresholds

    public int PriceThresholdInterval =>
        data != null
            ? Mathf.Max(1, data.priceThresholdInterval)
            : 5;

    public int BakingThresholdInterval =>
        data != null
            ? Mathf.Max(1, data.bakingThresholdInterval)
            : 5;

    public int PriceThresholdsReached =>
        PriceLevel / PriceThresholdInterval;

    public int BakingThresholdsReached =>
        BakingLevel / BakingThresholdInterval;

    public int NextPriceThresholdLevel =>
        GetNextThresholdLevel(
            PriceLevel,
            MaxPriceLevel,
            PriceThresholdInterval);

    public int NextBakingThresholdLevel =>
        GetNextThresholdLevel(
            BakingLevel,
            MaxBakingLevel,
            BakingThresholdInterval);

    public float PriceThresholdProgress01 =>
        GetThresholdProgress(
            PriceLevel,
            MaxPriceLevel,
            PriceThresholdInterval);

    public float BakingThresholdProgress01 =>
        GetThresholdProgress(
            BakingLevel,
            MaxBakingLevel,
            BakingThresholdInterval);

    public bool IsNextPriceUpgradeThreshold =>
        !IsPriceMaxed &&
        IsThresholdLevel(
            PriceLevel + 1,
            PriceThresholdInterval);

    public bool IsNextBakingUpgradeThreshold =>
        !IsBakingMaxed &&
        IsThresholdLevel(
            BakingLevel + 1,
            BakingThresholdInterval);

    private static bool IsThresholdLevel(int level, int interval)
    {
        return level > 0 &&
               interval > 0 &&
               level % interval == 0;
    }

    private static int GetNextThresholdLevel(
        int current, int max, int interval)
    {
        interval = Mathf.Max(1, interval);

        if (current >= max)
            return 0;

        int next = ((current / interval) + 1) * interval;

        return next <= max ? next : 0;
    }

    private static float GetThresholdProgress(
        int current, int max, int interval)
    {
        if (max <= 0)
            return 0f;

        if (current >= max)
            return 1f;

        interval = Mathf.Max(1, interval);

        int previous = (current / interval) * interval;
        int target = Mathf.Min(previous + interval, max);

        return Mathf.Clamp01(
            (float)(current - previous) /
            Mathf.Max(1, target - previous));
    }

    private void NotifyUpgrade(
        UpgradeType type,
        int level,
        int thresholdInterval)
    {
        if (IsThresholdLevel(level, thresholdInterval))
        {
            PlayThresholdEffects();
            ThresholdReached?.Invoke(type, level);
        }
        else
        {
            PlayUpgradeEffects();
        }

        UpgradePurchased?.Invoke(type, level);
        Upgraded?.Invoke();
    }

    // ------------------------------------------------ Product lookup

    public static StandUpgrade FindForProduct(ItemData item)
    {
        if (item == null)
            return null;

        foreach (StandUpgrade stand in activeStands)
        {
            if (stand != null &&
                stand.isActiveAndEnabled &&
                stand.Data != null &&
                stand.ProductItem == item)
                return stand;
        }

        return null;
    }

    // ------------------------------------------------ Effects

    private void PlayUpgradeEffects()
    {
        SoundPlayer.Play(upgradeSFX);

        VfxSpawner.Spawn(
            upgradeVFX,
            transform.position,
            upgradeVFXColor);
    }

    private void PlayThresholdEffects()
    {
        SoundPlayer.Play(
            thresholdSFX != null
                ? thresholdSFX
                : upgradeSFX);

        VfxSpawner.Spawn(
            thresholdVFX != null
                ? thresholdVFX
                : upgradeVFX,
            transform.position,
            thresholdVFX != null
                ? thresholdVFXColor
                : upgradeVFXColor,
            thresholdVFXScale);
    }

    // ------------------------------------------------ Save / Load

    public void OnNewGame()
    {
        EnsureInitialized();

        PriceLevel = 0;
        BakingLevel = 0;
        ProfitLevel = 0;

        PricePaid = 0;
        BakingPaid = 0;
        ProfitPaid = 0;

        ApplyBakingUpgrade();
    }

    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(SaveId))
            return;

        if (saveData.standUpgrades == null)
        {
            saveData.standUpgrades =
                new List<SaveData.StandUpgradeState>();
        }

        saveData.standUpgrades.Add(
            new SaveData.StandUpgradeState
            {
                id = SaveId,

                priceLevel = PriceLevel,
                bakingLevel = BakingLevel,
                profitLevel = ProfitLevel,

                pricePaid = PricePaid,
                bakingPaid = BakingPaid,
                profitPaid = ProfitPaid
            });
    }

    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();

        if (saveData.standUpgrades != null)
        {
            foreach (var state in saveData.standUpgrades)
            {
                if (state == null || state.id != SaveId)
                    continue;

                PriceLevel = Mathf.Clamp(
                    state.priceLevel, 0, MaxPriceLevel);

                BakingLevel = Mathf.Clamp(
                    state.bakingLevel, 0, MaxBakingLevel);

                ProfitLevel = Mathf.Clamp(
                    state.profitLevel, 0, MaxProfitLevel);

                PricePaid = Mathf.Clamp(
                    state.pricePaid, 0, NextPriceUpgradeCost);

                BakingPaid = Mathf.Clamp(
                    state.bakingPaid, 0, NextBakingUpgradeCost);

                ProfitPaid = Mathf.Clamp(
                    state.profitPaid, 0, NextProfitUpgradeCost);

                break;
            }
        }

        ApplyBakingUpgrade();
    }

    // ------------------------------------------------ Editor tests

#if UNITY_EDITOR

    [ContextMenu("Test / Upgrade Product Price")]
    private void TestUpgradePrice()
    {
        if (Application.isPlaying)
            TryUpgradePrice();
    }

    [ContextMenu("Test / Upgrade Baking Speed")]
    private void TestUpgradeBaking()
    {
        if (Application.isPlaying)
            TryUpgradeBaking();
    }

    [ContextMenu("Test / Upgrade Permanent Profit")]
    private void TestUpgradeProfit()
    {
        if (Application.isPlaying)
            TryUpgradeProfit();
    }

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"[StandUpgrade] {name}\n" +
            $"Save ID: {SaveId}\n" +
            $"Price Level: {PriceLevel}/{MaxPriceLevel}\n" +
            $"Baking Level: {BakingLevel}/{MaxBakingLevel}\n" +
            $"Profit Level: {ProfitLevel}/{MaxProfitLevel}\n" +
            $"Selling Price: {CurrentSellPrice}\n" +
            $"Bake Time: {CurrentBakeTime:F2}s\n" +
            $"Multiplier: x{CurrentProfitMultiplier:F2}\n" +
            $"Price Paid: {PricePaid}/{NextPriceUpgradeCost}\n" +
            $"Baking Paid: {BakingPaid}/{NextBakingUpgradeCost}\n" +
            $"Profit Paid: {ProfitPaid}/{NextProfitUpgradeCost}",
            this);
    }

#endif
}
