
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Owns the price level, partial payments and
/// progression limits of one product stand.
///
/// Levels follow the design table: the game starts at level 1 (row 1).
/// </summary>
[RequireComponent(typeof(OvenStand))]
public class StandUpgrade : MonoBehaviour, ISaveable
{
    public enum UpgradeType
    {
        ProductPrice
    }

    [Header("Upgrade Data")]
    [SerializeField] private StandUpgradeData data;

    [Header("Items")]
    [SerializeField] private ItemData productItem;
    [SerializeField] private ItemData moneyItem;

    [Header("Progression Limits")]

    [Tooltip("Highest level this product can ever reach in this kitchen.")]
    [SerializeField, Min(1)]
    private int kitchenLevelLimit = 30;

    [Tooltip("Highest level the player may reach right now. Quests raise it.")]
    [SerializeField, Min(1)]
    private int unlockedPriceLevelLimit = 10;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;

    public StandUpgradeData Data => data;
    public ItemData ProductItem => productItem;
    public ItemData MoneyItem => moneyItem;

    /// <summary>The level every product starts at (row 1 of the table).</summary>
    public const int StartLevel = 1;

    public int PriceLevel { get; private set; } = StartLevel;
    public int PricePaid { get; private set; }

    // ------------------------------------------------ Level limits

    public int DataMaxPriceLevel =>
        data != null ? data.MaxPriceLevel : 0;

    public int MaxPriceLevel =>
        Mathf.Clamp(
            kitchenLevelLimit,
            StartLevel,
            Mathf.Max(StartLevel, DataMaxPriceLevel));

    public int UnlockedPriceLevelLimit =>
        Mathf.Clamp(
            unlockedPriceLevelLimit,
            StartLevel,
            MaxPriceLevel);

    public bool IsPriceMaxed =>
        PriceLevel >= MaxPriceLevel;

    public bool IsPriceLocked =>
        !IsPriceMaxed &&
        PriceLevel >= UnlockedPriceLevelLimit;

    // ------------------------------------------------ Price

    public int BaseSellPrice =>
        productItem != null
            ? Mathf.Max(0, productItem.sellPrice)
            : 0;

    public int CurrentSellPrice =>
        data != null
            ? data.GetSellPrice(
                PriceLevel,
                BaseSellPrice)
            : BaseSellPrice;

    public int NextSellPrice =>
        !IsPriceMaxed && data != null
            ? data.GetSellPrice(
                PriceLevel + 1,
                CurrentSellPrice)
            : CurrentSellPrice;

    /// <summary>Cost to go from the current level to the next one.</summary>
    public int NextPriceUpgradeCost =>
        !IsPriceMaxed && data != null
            ? data.GetUpgradeCost(PriceLevel)
            : 0;

    public int RemainingCost =>
        Mathf.Max(0, NextPriceUpgradeCost - PricePaid);

    public float PaymentProgress01 =>
        IsPriceMaxed
            ? 1f
            : NextPriceUpgradeCost > 0
                ? Mathf.Clamp01(
                    (float)PricePaid / NextPriceUpgradeCost)
                : 0f;

    // ------------------------------------------------ Validation

    public bool HasValidUpgrade
    {
        get
        {
            if (IsPriceMaxed || IsPriceLocked)
                return false;

            return isActiveAndEnabled &&
                   data != null &&
                   productItem != null &&
                   moneyItem != null &&
                   NextSellPrice >= CurrentSellPrice;
        }
    }

    // ------------------------------------------------ Events

    public event Action Upgraded;

    public event Action<UpgradeType> PaymentChanged;

    public event Action<UpgradeType, int> UpgradePurchased;

    public event Action<int> LevelLimitChanged;

    private OvenStand oven;

    private static readonly List<StandUpgrade> activeStands =
        new List<StandUpgrade>();

    public string SaveId
    {
        get
        {
            if (oven == null)
                oven = GetComponent<OvenStand>();

            return oven != null
                ? oven.SaveId
                : string.Empty;
        }
    }

    // ------------------------------------------------ Initialization

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeStands.Clear();
    }

    private void Awake()
    {
        if (data == null ||
            productItem == null ||
            moneyItem == null ||
            string.IsNullOrWhiteSpace(SaveId))
        {
            Debug.LogError(
                $"[StandUpgrade] {name}: " +
                "Missing references or save ID.",
                this);
        }
    }

    private void OnEnable()
    {
        StandUpgrade existing =
            FindForProduct(productItem);

        if (existing != null && existing != this)
        {
            Debug.LogWarning(
                $"[StandUpgrade] Duplicate product: " +
                $"{productItem.displayName}",
                this);
        }

        if (!activeStands.Contains(this))
            activeStands.Add(this);
    }

    private void OnDisable()
    {
        activeStands.Remove(this);
    }

    // ------------------------------------------------ Progression

    /// <summary>
    /// Sets the currently accessible upgrade level limit.
    ///
    /// Does not purchase levels, remove money,
    /// reset progress or change the selling price.
    ///
    /// Future quest progression will call this method.
    /// </summary>
    public void SetUnlockedPriceLevelLimit(int newLimit)
    {
        int previousLimit =
            UnlockedPriceLevelLimit;

        unlockedPriceLevelLimit = Mathf.Clamp(
            newLimit,
            StartLevel,
            MaxPriceLevel);

        if (previousLimit == UnlockedPriceLevelLimit)
            return;

        LevelLimitChanged?.Invoke(
            UnlockedPriceLevelLimit);

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | " +
            $"Unlocked level limit: " +
            $"{UnlockedPriceLevelLimit}/{MaxPriceLevel}",
            this);
#endif
    }

    // ------------------------------------------------ Product lookup

    public static StandUpgrade FindForProduct(ItemData item)
    {
        if (item == null)
            return null;

        foreach (var stand in activeStands)
        {
            if (stand != null &&
                stand.isActiveAndEnabled &&
                stand.Data != null &&
                stand.ProductItem == item)
            {
                return stand;
            }
        }

        return null;
    }

    // ------------------------------------------------ Payment

    public bool CanUpgradePrice()
    {
        var player = PlayerInventory.Instance;

        return HasValidUpgrade &&
               player != null &&
               (RemainingCost == 0 ||
                player.Has(moneyItem, RemainingCost));
    }

    /// <summary>
    /// Pays part of the next available upgrade.
    /// </summary>
    public int PayUpgrade(int requestedAmount)
    {
        if (!HasValidUpgrade ||
            PlayerInventory.Instance == null)
            return 0;

        if (SaveManager.Instance != null &&
            !SaveManager.Instance.IsLoaded)
            return 0;

        var player = PlayerInventory.Instance;

        if (RemainingCost == 0)
        {
            CompleteUpgrade();
            return 0;
        }

        int amount = Mathf.Min(
            Mathf.Max(0, requestedAmount),
            RemainingCost,
            player.GetCount(moneyItem));

        if (amount <= 0 ||
            !player.TryRemove(moneyItem, amount))
            return 0;

        PricePaid += amount;

        SaveManager.MarkDirty();

        if (RemainingCost == 0)
        {
            CompleteUpgrade();
        }
        else
        {
            PaymentChanged?.Invoke(
                UpgradeType.ProductPrice);
        }

        return amount;
    }

    public bool TryUpgradePrice()
    {
        if (!CanUpgradePrice())
            return false;

        int previousLevel = PriceLevel;

        PayUpgrade(RemainingCost);

        return PriceLevel > previousLevel;
    }

    private void CompleteUpgrade()
    {
        // Check the progression limit again.
        if (!HasValidUpgrade ||
            RemainingCost != 0)
            return;

        PriceLevel++;
        PricePaid = 0;

        SaveManager.MarkDirty();

        SoundPlayer.Play(upgradeSFX);

        VfxSpawner.Spawn(
            upgradeVFX,
            transform.position,
            upgradeVFXColor);

        UpgradePurchased?.Invoke(
            UpgradeType.ProductPrice,
            PriceLevel);

        Upgraded?.Invoke();

        PaymentChanged?.Invoke(
            UpgradeType.ProductPrice);
    }

    // ------------------------------------------------ Save / Load

    public void OnNewGame()
    {
        PriceLevel = StartLevel;
        PricePaid = 0;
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
                pricePaid = PricePaid
            });
    }

    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();

        if (saveData.standUpgrades == null ||
            string.IsNullOrWhiteSpace(SaveId))
            return;

        foreach (var state in saveData.standUpgrades)
        {
            if (state == null ||
                state.id != SaveId)
                continue;

            // Saves older than version 7 started counting at 0.
            int savedLevel =
                saveData.version < SaveData.FirstVersionWithLevelsFromOne
                    ? state.priceLevel + 1
                    : state.priceLevel;

            // Never clamp purchased levels to the
            // temporary progression limit.
            PriceLevel = Mathf.Clamp(
                savedLevel,
                StartLevel,
                MaxPriceLevel);

            PricePaid = Mathf.Clamp(
                state.pricePaid,
                0,
                NextPriceUpgradeCost);

            break;
        }
    }

    // ------------------------------------------------ Editor tests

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
                "Upgrade unavailable.",
                this);
        }
    }

    [ContextMenu("Test / Increase Level Limit By 10")]
    private void TestIncreaseLimit()
    {
        if (!Application.isPlaying)
            return;

        SetUnlockedPriceLevelLimit(
            UnlockedPriceLevelLimit + 10);
    }

    [ContextMenu("Test / Unlock All Price Levels")]
    private void TestUnlockAllLevels()
    {
        if (!Application.isPlaying)
            return;

        SetUnlockedPriceLevelLimit(
            MaxPriceLevel);
    }

    [ContextMenu("Test / Lock Further Upgrades")]
    private void TestLockUpgrades()
    {
        if (!Application.isPlaying)
            return;

        SetUnlockedPriceLevelLimit(
            PriceLevel);
    }

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"[StandUpgrade] {SaveId}\n" +
            $"Current Level: {PriceLevel}\n" +
            $"Data Max Level: {DataMaxPriceLevel}\n" +
            $"Kitchen Max Level: {MaxPriceLevel}\n" +
            $"Unlocked Level Limit: " +
                $"{UnlockedPriceLevelLimit}\n" +
            $"Selling Price: {CurrentSellPrice}\n" +
            $"Paid: {PricePaid}/{NextPriceUpgradeCost}\n" +
            $"Is Locked: {IsPriceLocked}\n" +
            $"Is Maxed: {IsPriceMaxed}",
            this);
    }

#endif
}
