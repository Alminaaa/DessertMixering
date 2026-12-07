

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

    /// <summary>
    /// Fired after a successful upgrade.
    /// Used by the upgrade UI and future quest system.
    /// </summary>
    public event Action Upgraded;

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
        if (data == null)
            Debug.LogError(
                $"[StandUpgrade] {name}: Upgrade Data is missing.",
                this);

        if (productItem == null)
            Debug.LogError(
                $"[StandUpgrade] {name}: Product Item is missing.",
                this);

        if (moneyItem == null)
            Debug.LogError(
                $"[StandUpgrade] {name}: Money Item is missing.",
                this);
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

    // ------------------------------------------------ Purchase

    /// <summary>
    /// Purchases the next product price upgrade.
    /// Returns false if the upgrade cannot be purchased.
    /// </summary>
    public bool TryUpgradePrice()
    {
        if (!CanUpgradePrice())
            return false;

        StandUpgradeData.PriceUpgradeLevel next =
            GetNextPriceUpgrade();

        PlayerInventory inventory = PlayerInventory.Instance;

        // Free upgrades do not need an inventory transaction.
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

    // ------------------------------------------------ Product lookup

    /// <summary>
    /// Finds the active upgrade component for this product.
    /// </summary>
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

    [ContextMenu("Test / Show Upgrade Info")]
    private void TestShowUpgradeInfo()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"[StandUpgrade] {name}\n" +
            $"Price Level: {PriceLevel}/{MaxPriceLevel}\n" +
            $"Base Price: {BaseSellPrice}\n" +
            $"Current Price: {CurrentSellPrice}\n" +
            $"Next Price: {NextSellPrice}\n" +
            $"Next Cost: {NextPriceUpgradeCost}\n" +
            $"Can Upgrade: {CanUpgradePrice()}",
            this);
    }
#endif
}
