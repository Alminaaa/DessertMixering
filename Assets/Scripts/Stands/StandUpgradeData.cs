
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Upgrade settings for one oven stand.
/// Contains only static configuration, never runtime progress.
///
/// Create with: Project window > Create > Game > Stand Upgrade Data.
/// </summary>
[CreateAssetMenu(
    fileName = "StandUpgradeData",
    menuName = "Game/Stand Upgrade Data")]
public class StandUpgradeData : ScriptableObject
{
    [Serializable]
    public class PriceUpgradeLevel
    {
        [Tooltip("Money required to purchase this upgrade.")]
        [Min(0)]
        public int cost = 50;

        [Tooltip("Product selling price after this upgrade, before profit multiplier.")]
        [Min(0)]
        public int sellPrice = 12;
    }

    [Serializable]
    public class BakingUpgradeLevel
    {
        [Tooltip("Money required to purchase this upgrade.")]
        [Min(0)]
        public int cost = 50;

        [Tooltip("Seconds required to bake one dessert after this upgrade.")]
        [Min(0.1f)]
        public float bakeTime = 1.9f;
    }

    [Serializable]
    public class ProfitUpgradeLevel
    {
        [Tooltip("Item or currency required for this upgrade.")]
        public ItemData requiredItem;

        [Tooltip("Amount of the required item.")]
        [Min(1)]
        public int cost = 1;

        [Tooltip("Total permanent selling price multiplier after this upgrade.")]
        [Min(1f)]
        public float multiplier = 1.5f;
    }

    [Header("General")]
    public string standName = "Puding Oven";

    public Sprite standIcon;

    [Header("Product Price Upgrades")]
    [SerializeField]
    private List<PriceUpgradeLevel> priceLevels =
        new List<PriceUpgradeLevel>();

    [Header("Baking Speed Upgrades")]
    [SerializeField]
    private List<BakingUpgradeLevel> bakingLevels =
        new List<BakingUpgradeLevel>();

    [Header("Permanent Profit Upgrades")]
    [SerializeField]
    private List<ProfitUpgradeLevel> profitLevels =
        new List<ProfitUpgradeLevel>();

    [Header("Thresholds")]
    [Tooltip("Number of price upgrades required to reach a milestone.")]
    [Min(1)]
    public int priceThresholdInterval = 5;

    [Tooltip("Number of baking upgrades required to reach a milestone.")]
    [Min(1)]
    public int bakingThresholdInterval = 5;

    public IReadOnlyList<PriceUpgradeLevel> PriceLevels =>
        priceLevels;

    public IReadOnlyList<BakingUpgradeLevel> BakingLevels =>
        bakingLevels;

    public IReadOnlyList<ProfitUpgradeLevel> ProfitLevels =>
        profitLevels;

    public int MaxPriceLevel => priceLevels.Count;

    public int MaxBakingLevel => bakingLevels.Count;

    public int MaxProfitLevel => profitLevels.Count;

    /// <summary>
    /// Returns the next price upgrade, or null at max level.
    /// Level 0 means no upgrades have been purchased.
    /// </summary>
    public PriceUpgradeLevel GetNextPriceUpgrade(int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= priceLevels.Count)
            return null;

        return priceLevels[currentLevel];
    }

    /// <summary>
    /// Returns the next baking upgrade, or null at max level.
    /// </summary>
    public BakingUpgradeLevel GetNextBakingUpgrade(int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= bakingLevels.Count)
            return null;

        return bakingLevels[currentLevel];
    }

    /// <summary>
    /// Returns the next permanent profit upgrade, or null at max level.
    /// </summary>
    public ProfitUpgradeLevel GetNextProfitUpgrade(int currentLevel)
    {
        if (currentLevel < 0 || currentLevel >= profitLevels.Count)
            return null;

        return profitLevels[currentLevel];
    }

    /// <summary>
    /// Returns the selling price for the purchased upgrade level.
    /// Level 0 uses the original item price.
    /// </summary>
    public int GetSellPrice(int level, int basePrice)
    {
        if (level <= 0 || priceLevels.Count == 0)
            return Mathf.Max(0, basePrice);

        int index = Mathf.Clamp(level - 1, 0, priceLevels.Count - 1);

        return Mathf.Max(0, priceLevels[index].sellPrice);
    }

    /// <summary>
    /// Returns the baking time for the purchased upgrade level.
    /// Level 0 uses the oven's original baking time.
    /// </summary>
    public float GetBakeTime(int level, float baseBakeTime)
    {
        if (level <= 0 || bakingLevels.Count == 0)
            return Mathf.Max(0.1f, baseBakeTime);

        int index = Mathf.Clamp(level - 1, 0, bakingLevels.Count - 1);

        return Mathf.Max(0.1f, bakingLevels[index].bakeTime);
    }

    /// <summary>
    /// Returns the total profit multiplier.
    /// Level 0 means no multiplier.
    /// </summary>
    public float GetProfitMultiplier(int level)
    {
        if (level <= 0 || profitLevels.Count == 0)
            return 1f;

        int index = Mathf.Clamp(level - 1, 0, profitLevels.Count - 1);

        return Mathf.Max(1f, profitLevels[index].multiplier);
    }
}
