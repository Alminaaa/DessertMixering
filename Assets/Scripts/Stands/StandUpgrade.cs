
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

    public int CurrentSellPrice =>
        data != null
            ? data.GetSellPrice(PriceLevel, BaseSellPrice)
            : BaseSellPrice;

    public int NextSellPrice
    {
        get
        {
            StandUpgradeData.PriceUpgradeLevel next =
                GetNextPriceUpgrade();

            return next != null
                ? Mathf.Max(0, next.sellPrice)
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

    /// <summary>
    /// Fired after any successful stand upgrade.
    /// Used by the upgrade UI and future quest system.
    /// </summary>
    public event Action Upgraded;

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

        PlayUpgradeEffects();

        Upgraded?.Invoke();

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

    /// <summary>
    /// Purchases the next baking speed upgrade.
    /// </summary>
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

        PlayUpgradeEffects();

        Upgraded?.Invoke();

#if UNITY_EDITOR
        Debug.Log(
            $"[StandUpgrade] {name} | " +
            $"Baking Level: {BakingLevel}/{MaxBakingLevel} | " +
            $"New Bake Time: {CurrentBakeTime:F2}s",
            this);
#endif

        return true;
    }

    /// <summary>
    /// Applies the current upgrade level to the oven.
    /// The oven preserves its own baking progress.
    /// </summary>
    private void ApplyBakingUpgrade()
    {
        if (oven == null)
            return;

        oven.SetBakeTime(CurrentBakeTime);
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

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"[StandUpgrade] {name}\n" +

            $"--- PRODUCT PRICE ---\n" +
            $"Price Level: {PriceLevel}/{MaxPriceLevel}\n" +
            $"Base Price: {BaseSellPrice}\n" +
            $"Current Price: {CurrentSellPrice}\n" +
            $"Next Price: {NextSellPrice}\n" +
            $"Next Cost: {NextPriceUpgradeCost}\n" +
            $"Can Upgrade Price: {CanUpgradePrice()}\n" +

            $"--- BAKING SPEED ---\n" +
            $"Baking Level: {BakingLevel}/{MaxBakingLevel}\n" +
            $"Base Bake Time: {BaseBakeTime:F2}s\n" +
            $"Current Bake Time: {CurrentBakeTime:F2}s\n" +
            $"Next Bake Time: {NextBakeTime:F2}s\n" +
            $"Next Cost: {NextBakingUpgradeCost}\n" +
            $"Can Upgrade Baking: {CanUpgradeBaking()}",
            this);
    }

#endif
}
