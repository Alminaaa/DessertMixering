
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages the purchased upgrades of one oven stand.
/// Static configuration comes from StandUpgradeData.
/// Runtime upgrade levels are kept separately for each stand.
///
/// Put this on the root object of the oven stand.
/// </summary>
[RequireComponent(typeof(OvenStand))]
public class StandUpgrade : MonoBehaviour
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
    [Tooltip("The cooked dessert whose selling price is upgraded.")]
    [SerializeField] private ItemData productItem;

    [Tooltip("Currency used for normal stand upgrades.")]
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

    // ------------------------------------------------ Price properties

    public int PriceLevel { get; private set; }

    public int MaxPriceLevel =>
        data != null ? data.MaxPriceLevel : 0;

    public bool IsPriceMaxed =>
        PriceLevel >= MaxPriceLevel;

    public int BaseSellPrice =>
        productItem != null
            ? Mathf.Max(0, productItem.sellPrice)
            : 0;

    /// <summary>
    /// Product price after normal price upgrades,
    /// without the permanent profit multiplier.
    /// </summary>
    public int UpgradedProductPrice =>
        data != null
            ? data.GetSellPrice(PriceLevel, BaseSellPrice)
            : BaseSellPrice;

    /// <summary>
    /// Final selling price, including permanent profit upgrades.
    /// Used by CashDesk.GetPrice().
    /// </summary>
    public int CurrentSellPrice =>
        CalculateFinalPrice(
            UpgradedProductPrice,
            CurrentProfitMultiplier);

    public int NextSellPrice
    {
        get
        {
            StandUpgradeData.PriceUpgradeLevel next =
                GetNextPriceUpgrade();

            return next != null
                ? CalculateFinalPrice(
                    next.sellPrice,
                    CurrentProfitMultiplier)
                : CurrentSellPrice;
        }
    }

    public int NextPriceUpgradeCost
    {
        get
        {
            StandUpgradeData.PriceUpgradeLevel next =
                GetNextPriceUpgrade();

            return next != null
                ? Mathf.Max(0, next.cost)
                : 0;
        }
    }

    // ------------------------------------------------ Baking properties

    public int BakingLevel { get; private set; }

    public int MaxBakingLevel =>
        data != null ? data.MaxBakingLevel : 0;

    public bool IsBakingMaxed =>
        BakingLevel >= MaxBakingLevel;

    public float BaseBakeTime { get; private set; }

    public float CurrentBakeTime =>
        data != null
            ? data.GetBakeTime(BakingLevel, BaseBakeTime)
            : BaseBakeTime;

    public float NextBakeTime
    {
        get
        {
            StandUpgradeData.BakingUpgradeLevel next =
                GetNextBakingUpgrade();

            return next != null
                ? Mathf.Max(0.1f, next.bakeTime)
                : CurrentBakeTime;
        }
    }

    public int NextBakingUpgradeCost
    {
        get
        {
            StandUpgradeData.BakingUpgradeLevel next =
                GetNextBakingUpgrade();

            return next != null
                ? Mathf.Max(0, next.cost)
                : 0;
        }
    }

    // ------------------------------------------------ Profit properties

    public int ProfitLevel { get; private set; }

    public int MaxProfitLevel =>
        data != null ? data.MaxProfitLevel : 0;

    public bool IsProfitMaxed =>
        ProfitLevel >= MaxProfitLevel;

    /// <summary>
    /// Total permanent multiplier, never stacked repeatedly.
    /// </summary>
    public float CurrentProfitMultiplier =>
        data != null
            ? data.GetProfitMultiplier(ProfitLevel)
            : 1f;

    public float NextProfitMultiplier
    {
        get
        {
            StandUpgradeData.ProfitUpgradeLevel next =
                GetNextProfitUpgrade();

            return next != null
                ? Mathf.Max(1f, next.multiplier)
                : CurrentProfitMultiplier;
        }
    }

    public int NextProfitUpgradeCost
    {
        get
        {
            StandUpgradeData.ProfitUpgradeLevel next =
                GetNextProfitUpgrade();

            return next != null
                ? Mathf.Max(0, next.cost)
                : 0;
        }
    }

    public ItemData NextProfitRequiredItem
    {
        get
        {
            StandUpgradeData.ProfitUpgradeLevel next =
                GetNextProfitUpgrade();

            return next != null
                ? next.requiredItem
                : null;
        }
    }

    /// <summary>
    /// Final selling price after purchasing the next profit upgrade.
    /// Used by the upgrade UI.
    /// </summary>
    public int NextProfitSellPrice =>
        CalculateFinalPrice(
            UpgradedProductPrice,
            NextProfitMultiplier);

    // ------------------------------------------------ Threshold properties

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

    // ------------------------------------------------ Events

    /// <summary>
    /// Fired after any successful stand upgrade.
    /// Used by the upgrade UI.
    /// </summary>
    public event Action Upgraded;

    /// <summary>
    /// Provides the upgrade type and the purchased level.
    /// Used by the future quest system.
    /// </summary>
    public event Action<UpgradeType, int> UpgradePurchased;

    /// <summary>
    /// Fired when a price or baking milestone is reached.
    /// </summary>
    public event Action<UpgradeType, int> ThresholdReached;

    private OvenStand oven;

    private static readonly List<StandUpgrade> activeStands =
        new List<StandUpgrade>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeStands.Clear();
    }

    private void Awake()
    {
        oven = GetComponent<OvenStand>();

        // Capture the original baking time only once.
        BaseBakeTime = Mathf.Max(
            0.1f, oven.bakeTimePerItem);

        if (data == null)
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: Upgrade Data is missing.",
                this);
        }

        if (productItem == null)
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: Product Item is missing.",
                this);
        }

        if (moneyItem == null)
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: Money Item is missing.",
                this);
        }
    }

    private void OnEnable()
    {
        foreach (StandUpgrade stand in activeStands)
        {
            if (stand != null &&
                stand != this &&
                productItem != null &&
                stand.ProductItem == productItem)
            {
                Debug.LogWarning(
                    $"[StandUpgrade] Multiple active stands use " +
                    $"the same product: {productItem.displayName}.",
                    this);

                break;
            }
        }

        if (!activeStands.Contains(this))
            activeStands.Add(this);
    }

    private void OnDisable()
    {
        activeStands.Remove(this);
    }

    // ------------------------------------------------ Price queries

    public StandUpgradeData.PriceUpgradeLevel GetNextPriceUpgrade()
    {
        return data != null
            ? data.GetNextPriceUpgrade(PriceLevel)
            : null;
    }

    public bool CanUpgradePrice()
    {
        if (!isActiveAndEnabled ||
            productItem == null ||
            moneyItem == null)
            return false;

        StandUpgradeData.PriceUpgradeLevel next =
            GetNextPriceUpgrade();

        if (next == null || next.cost < 0)
            return false;

        PlayerInventory inventory = PlayerInventory.Instance;

        if (inventory == null)
            return false;

        return next.cost == 0 ||
               inventory.Has(moneyItem, next.cost);
    }

    // ------------------------------------------------ Price purchase

    public bool TryUpgradePrice()
    {
        if (!CanUpgradePrice())
            return false;

        StandUpgradeData.PriceUpgradeLevel next =
            GetNextPriceUpgrade();

        PlayerInventory inventory = PlayerInventory.Instance;

        if (next.cost > 0 &&
            !inventory.TryRemove(moneyItem, next.cost))
            return false;

        PriceLevel++;

        NotifyUpgrade(
            UpgradeType.ProductPrice,
            PriceLevel,
            PriceThresholdInterval);

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | " +
            $"Price Level: {PriceLevel}/{MaxPriceLevel} | " +
            $"New Selling Price: {CurrentSellPrice}",
            this);
#endif

        return true;
    }

    // ------------------------------------------------ Baking queries

    public StandUpgradeData.BakingUpgradeLevel GetNextBakingUpgrade()
    {
        return data != null
            ? data.GetNextBakingUpgrade(BakingLevel)
            : null;
    }

    public bool CanUpgradeBaking()
    {
        if (!isActiveAndEnabled ||
            oven == null ||
            moneyItem == null)
            return false;

        StandUpgradeData.BakingUpgradeLevel next =
            GetNextBakingUpgrade();

        if (next == null ||
            next.cost < 0 ||
            next.bakeTime < 0.1f)
            return false;

        // A speed upgrade must not make the oven slower.
        if (next.bakeTime >= CurrentBakeTime)
            return false;

        PlayerInventory inventory = PlayerInventory.Instance;

        if (inventory == null)
            return false;

        return next.cost == 0 ||
               inventory.Has(moneyItem, next.cost);
    }

    // ------------------------------------------------ Baking purchase

    public bool TryUpgradeBaking()
    {
        if (!CanUpgradeBaking())
            return false;

        StandUpgradeData.BakingUpgradeLevel next =
            GetNextBakingUpgrade();

        PlayerInventory inventory = PlayerInventory.Instance;

        if (next.cost > 0 &&
            !inventory.TryRemove(moneyItem, next.cost))
            return false;

        BakingLevel++;

        ApplyBakingUpgrade();

        NotifyUpgrade(
            UpgradeType.BakingSpeed,
            BakingLevel,
            BakingThresholdInterval);

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | " +
            $"Baking Level: {BakingLevel}/{MaxBakingLevel} | " +
            $"New Bake Time: {CurrentBakeTime:F2}s",
            this);
#endif

        return true;
    }

    private void ApplyBakingUpgrade()
    {
        if (oven == null)
            return;

        oven.SetBakeTime(CurrentBakeTime);
    }

    // ------------------------------------------------ Profit queries

    public StandUpgradeData.ProfitUpgradeLevel GetNextProfitUpgrade()
    {
        return data != null
            ? data.GetNextProfitUpgrade(ProfitLevel)
            : null;
    }

    /// <summary>
    /// Checks the currency, cost, maximum level
    /// and validity of the next profit upgrade.
    /// </summary>
    public bool CanUpgradeProfit()
    {
        if (!isActiveAndEnabled ||
            productItem == null)
            return false;

        StandUpgradeData.ProfitUpgradeLevel next =
            GetNextProfitUpgrade();

        if (next == null ||
            next.requiredItem == null ||
            next.cost <= 0)
            return false;

        // The next multiplier must improve the current one.
        if (float.IsNaN(next.multiplier) ||
            float.IsInfinity(next.multiplier) ||
            next.multiplier <= CurrentProfitMultiplier)
            return false;

        PlayerInventory inventory = PlayerInventory.Instance;

        if (inventory == null)
            return false;

        return inventory.Has(
            next.requiredItem,
            next.cost);
    }

    // ------------------------------------------------ Profit purchase

    /// <summary>
    /// Purchases the next permanent profit multiplier.
    /// The required currency is defined by the data asset.
    /// </summary>
    public bool TryUpgradeProfit()
    {
        if (!CanUpgradeProfit())
            return false;

        StandUpgradeData.ProfitUpgradeLevel next =
            GetNextProfitUpgrade();

        PlayerInventory inventory = PlayerInventory.Instance;

        if (!inventory.TryRemove(
                next.requiredItem,
                next.cost))
            return false;

        ProfitLevel++;

        // Permanent profit is a separate upgrade type.
        // It does not advance price or baking thresholds.
        NotifyUpgrade(
            UpgradeType.PermanentProfit,
            ProfitLevel,
            0);

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | " +
            $"Profit Level: {ProfitLevel}/{MaxProfitLevel} | " +
            $"Multiplier: x{CurrentProfitMultiplier:F2} | " +
            $"New Selling Price: {CurrentSellPrice}",
            this);
#endif

        return true;
    }

    // ------------------------------------------------ Final price calculation

    /// <summary>
    /// Applies the total multiplier to the upgraded product price.
    /// Never modifies the ItemData asset.
    /// </summary>
    private static int CalculateFinalPrice(
        int productPrice,
        float multiplier)
    {
        productPrice = Mathf.Max(0, productPrice);
        multiplier = Mathf.Max(1f, multiplier);

        double finalPrice =
            (double)productPrice * multiplier;

        if (finalPrice >= int.MaxValue)
            return int.MaxValue;

        return Mathf.Max(
            0,
            Mathf.RoundToInt((float)finalPrice));
    }

    // ------------------------------------------------ Threshold logic

    private static bool IsThresholdLevel(
        int level,
        int interval)
    {
        return level > 0 &&
               interval > 0 &&
               level % interval == 0;
    }

    /// <summary>
    /// Returns the next milestone level.
    /// Returns 0 if no further milestone exists.
    /// </summary>
    private static int GetNextThresholdLevel(
        int currentLevel,
        int maxLevel,
        int interval)
    {
        interval = Mathf.Max(1, interval);

        if (currentLevel >= maxLevel)
            return 0;

        int nextLevel =
            ((currentLevel / interval) + 1) * interval;

        return nextLevel <= maxLevel
            ? nextLevel
            : 0;
    }

    /// <summary>
    /// Returns progress toward the next milestone.
    /// Resets after a milestone unless max level is reached.
    /// </summary>
    private static float GetThresholdProgress(
        int currentLevel,
        int maxLevel,
        int interval)
    {
        interval = Mathf.Max(1, interval);

        if (maxLevel <= 0)
            return 0f;

        if (currentLevel >= maxLevel)
            return 1f;

        int previousThreshold =
            (currentLevel / interval) * interval;

        int targetLevel = Mathf.Min(
            previousThreshold + interval,
            maxLevel);

        int requiredLevels =
            targetLevel - previousThreshold;

        if (requiredLevels <= 0)
            return 1f;

        int completedLevels =
            currentLevel - previousThreshold;

        return Mathf.Clamp01(
            (float)completedLevels / requiredLevels);
    }

    // ------------------------------------------------ Upgrade notification

    private void NotifyUpgrade(
        UpgradeType type,
        int newLevel,
        int thresholdInterval)
    {
        bool reachedThreshold =
            IsThresholdLevel(
                newLevel,
                thresholdInterval);

        if (reachedThreshold)
        {
            PlayThresholdEffects();

            ThresholdReached?.Invoke(type, newLevel);

#if UNITY_EDITOR
            Debug.Log(
                $"[StandUpgrade] {name} | " +
                $"THRESHOLD REACHED! | " +
                $"{type} | Level {newLevel}",
                this);
#endif
        }
        else
        {
            PlayUpgradeEffects();
        }

        UpgradePurchased?.Invoke(type, newLevel);

        Upgraded?.Invoke();
    }

    // ------------------------------------------------ Product lookup

    public static StandUpgrade FindForProduct(ItemData item)
    {
        if (item == null)
            return null;

        foreach (StandUpgrade stand in activeStands)
        {
            if (stand == null ||
                !stand.isActiveAndEnabled ||
                stand.Data == null)
                continue;

            if (stand.ProductItem == item)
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
        AudioClip sound = thresholdSFX != null
            ? thresholdSFX
            : upgradeSFX;

        ParticleSystem effect = thresholdVFX != null
            ? thresholdVFX
            : upgradeVFX;

        Color color = thresholdVFX != null
            ? thresholdVFXColor
            : upgradeVFXColor;

        SoundPlayer.Play(sound);

        VfxSpawner.Spawn(
            effect,
            transform.position,
            color,
            thresholdVFXScale);
    }

    // ------------------------------------------------ Editor testing

#if UNITY_EDITOR

    [ContextMenu("Test / Upgrade Product Price")]
    private void TestUpgradePrice()
    {
        if (!Application.isPlaying)
            return;

        if (!TryUpgradePrice())
        {
            Debug.LogWarning(
                $"[StandUpgrade] {name}: " +
                "Price upgrade could not be purchased. " +
                "Check money, references and max level.",
                this);
        }
    }

    [ContextMenu("Test / Upgrade Baking Speed")]
    private void TestUpgradeBaking()
    {
        if (!Application.isPlaying)
            return;

        if (!TryUpgradeBaking())
        {
            Debug.LogWarning(
                $"[StandUpgrade] {name}: " +
                "Baking upgrade could not be purchased. " +
                "Check money, references, bake time and max level.",
                this);
        }
    }

    [ContextMenu("Test / Upgrade Permanent Profit")]
    private void TestUpgradeProfit()
    {
        if (!Application.isPlaying)
            return;

        if (!TryUpgradeProfit())
        {
            Debug.LogWarning(
                $"[StandUpgrade] {name}: " +
                "Profit upgrade could not be purchased. " +
                "Check currency, multiplier and max level.",
                this);
        }
    }

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (!Application.isPlaying)
            return;

        string requiredItemName =
            NextProfitRequiredItem != null
                ? NextProfitRequiredItem.displayName
                : "None";

        Debug.Log(
            $"[StandUpgrade] {name}\n" +

            $"--- PRODUCT PRICE ---\n" +
            $"Price Level: {PriceLevel}/{MaxPriceLevel}\n" +
            $"Base Price: {BaseSellPrice}\n" +
            $"Upgraded Product Price: {UpgradedProductPrice}\n" +
            $"Final Selling Price: {CurrentSellPrice}\n" +
            $"Next Price: {NextSellPrice}\n" +
            $"Next Cost: {NextPriceUpgradeCost}\n" +
            $"Can Upgrade Price: {CanUpgradePrice()}\n" +

            $"--- BAKING SPEED ---\n" +
            $"Baking Level: {BakingLevel}/{MaxBakingLevel}\n" +
            $"Base Bake Time: {BaseBakeTime:F2}s\n" +
            $"Current Bake Time: {CurrentBakeTime:F2}s\n" +
            $"Next Bake Time: {NextBakeTime:F2}s\n" +
            $"Next Cost: {NextBakingUpgradeCost}\n" +
            $"Can Upgrade Baking: {CanUpgradeBaking()}\n" +

            $"--- PERMANENT PROFIT ---\n" +
            $"Profit Level: {ProfitLevel}/{MaxProfitLevel}\n" +
            $"Current Multiplier: x{CurrentProfitMultiplier:F2}\n" +
            $"Next Multiplier: x{NextProfitMultiplier:F2}\n" +
            $"Next Final Price: {NextProfitSellPrice}\n" +
            $"Next Cost: {NextProfitUpgradeCost}\n" +
            $"Required Item: {requiredItemName}\n" +
            $"Can Upgrade Profit: {CanUpgradeProfit()}\n" +

            $"--- THRESHOLDS ---\n" +
            $"Price Thresholds Reached: {PriceThresholdsReached}\n" +
            $"Baking Thresholds Reached: {BakingThresholdsReached}\n" +
            $"Next Price Threshold: {NextPriceThresholdLevel}\n" +
            $"Next Baking Threshold: {NextBakingThresholdLevel}\n" +
            $"Price Progress: {PriceThresholdProgress01:P0}\n" +
            $"Baking Progress: {BakingThresholdProgress01:P0}\n" +
            $"Next Price Is Threshold: {IsNextPriceUpgradeThreshold}\n" +
            $"Next Baking Is Threshold: {IsNextBakingUpgradeThreshold}",
            this);
    }

#endif
}
