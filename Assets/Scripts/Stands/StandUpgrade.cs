
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages the purchased upgrades of one oven stand.
/// Static configuration comes from StandUpgradeData.
/// Runtime levels are saved through ISaveable.
///
/// Put this on the root object of the oven stand.
/// </summary>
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

    public event Action Upgraded;

    public event Action<UpgradeType, int> UpgradePurchased;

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
        EnsureInitialized();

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

        if (string.IsNullOrWhiteSpace(SaveId))
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: Oven Save ID is missing.",
                this);
        }
    }

    /// <summary>
    /// SaveManager may access an inactive stand before Awake.
    /// Initialize references without resetting saved levels.
    /// </summary>
    private void EnsureInitialized()
    {
        if (oven == null)
            oven = GetComponent<OvenStand>();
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
        EnsureInitialized();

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
        EnsureInitialized();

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
            (int)Math.Round(
                finalPrice,
                MidpointRounding.ToEven));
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
        // Save every successful upgrade, including free upgrades.
        SaveManager.MarkDirty();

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

    // ------------------------------------------------ Save / Load

    /// <summary>
    /// Resets all upgrades when starting a new game.
    /// </summary>
    public void OnNewGame()
    {
        EnsureInitialized();

        PriceLevel = 0;
        BakingLevel = 0;
        ProfitLevel = 0;

        ApplyBakingUpgrade();
    }

    /// <summary>
    /// Writes the purchased levels into the save file.
    /// The oven's Save ID identifies this stand.
    /// </summary>
    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(SaveId))
        {
            Debug.LogWarning(
                $"[StandUpgrade] {name}: Cannot save without an ID.",
                this);

            return;
        }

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
                profitLevel = ProfitLevel
            });
    }

    /// <summary>
    /// Restores upgrade levels and reapplies gameplay values.
    /// Does not charge money or play purchase effects.
    /// </summary>
    public void LoadFrom(SaveData saveData)
    {
        EnsureInitialized();

        PriceLevel = 0;
        BakingLevel = 0;
        ProfitLevel = 0;

        if (saveData.standUpgrades != null &&
            !string.IsNullOrWhiteSpace(SaveId))
        {
            foreach (SaveData.StandUpgradeState state
                     in saveData.standUpgrades)
            {
                if (state == null || state.id != SaveId)
                    continue;

                PriceLevel = Mathf.Clamp(
                    state.priceLevel,
                    0,
                    MaxPriceLevel);

                BakingLevel = Mathf.Clamp(
                    state.bakingLevel,
                    0,
                    MaxBakingLevel);

                ProfitLevel = Mathf.Clamp(
                    state.profitLevel,
                    0,
                    MaxProfitLevel);

                break;
            }
        }

        // Applies the restored duration while preserving progress.
        ApplyBakingUpgrade();

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] Loaded {SaveId} | " +
            $"Price: {PriceLevel} | " +
            $"Baking: {BakingLevel} | " +
            $"Profit: {ProfitLevel}",
            this);
#endif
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
                "Price upgrade could not be purchased.",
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
                "Baking upgrade could not be purchased.",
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
                "Profit upgrade could not be purchased.",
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

            $"Save ID: {SaveId}\n" +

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
