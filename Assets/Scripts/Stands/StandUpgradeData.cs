using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Price table of one product (one row per level), filled from the design table.
///
/// Row 1 = level 1 = the level the game starts at.
///   sellPrice: what one dessert sells for AT this level
///   cost:      what it costs to go FROM this level to the next one
/// The last row is the maximum level (its cost is never used).
/// </summary>
[CreateAssetMenu(fileName = "StandUpgradeData", menuName = "Dessert Mixering/Stand Upgrade Data")]
public class StandUpgradeData : ScriptableObject
{
    public string standName;
    public Sprite standIcon;

    [Serializable]
    public class PriceUpgradeLevel
    {
        [Tooltip("Cost to go from THIS level to the next one.")]
        [Min(0)] public int cost;

        [Tooltip("Sell price AT this level.")]
        [Min(0)] public int sellPrice;
    }

    [Header("Product Price Levels (row 1 = level 1 = start)")]
    [FormerlySerializedAs("priceUpgrades")]
    [FormerlySerializedAs("productPriceLevels")]
    public List<PriceUpgradeLevel> priceLevels = new List<PriceUpgradeLevel>();

    /// <summary>Number of levels in the table (= highest possible level).</summary>
    public int MaxPriceLevel => priceLevels != null ? priceLevels.Count : 0;

    /// <summary>The row of this level (1-based), or null if it does not exist.</summary>
    public PriceUpgradeLevel GetLevel(int level)
    {
        return level >= 1 && level <= MaxPriceLevel ? priceLevels[level - 1] : null;
    }

    /// <summary>Sell price at this level. Uses the fallback when the table is empty.</summary>
    public int GetSellPrice(int level, int fallback)
    {
        if (MaxPriceLevel == 0)
            return Mathf.Max(0, fallback);

        PriceUpgradeLevel entry = GetLevel(Mathf.Clamp(level, 1, MaxPriceLevel));
        return entry != null ? Mathf.Max(0, entry.sellPrice) : Mathf.Max(0, fallback);
    }

    /// <summary>Cost to go from this level to the next one (0 at the last level).</summary>
    public int GetUpgradeCost(int level)
    {
        if (level >= MaxPriceLevel)
            return 0;

        PriceUpgradeLevel entry = GetLevel(level);
        return entry != null ? Mathf.Max(0, entry.cost) : 0;
    }
}
