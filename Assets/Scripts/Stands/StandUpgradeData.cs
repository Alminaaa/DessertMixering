using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "StandUpgradeData", menuName = "Dessert Mixering/Stand Upgrade Data")]
public class StandUpgradeData : ScriptableObject
{
    public string standName;
    public Sprite standIcon;

    [Serializable]
    public class PriceUpgradeLevel
    {
        [Min(0)] public int cost;
        [Min(0)] public int sellPrice;
    }

    [Header("Product Price Upgrades")]
    [FormerlySerializedAs("priceUpgrades")]
    [FormerlySerializedAs("productPriceLevels")]
    public List<PriceUpgradeLevel> priceLevels = new List<PriceUpgradeLevel>();

    public int MaxPriceLevel => priceLevels != null ? priceLevels.Count : 0;

    public PriceUpgradeLevel GetNextPriceUpgrade(int level)
    {
        return level >= 0 && level < MaxPriceLevel ? priceLevels[level] : null;
    }

    public int GetSellPrice(int level, int basePrice)
    {
        if (level <= 0 || MaxPriceLevel == 0)
            return Mathf.Max(0, basePrice);

        var entry = priceLevels[Mathf.Clamp(level, 1, MaxPriceLevel) - 1];
        return entry != null ? Mathf.Max(0, entry.sellPrice) : Mathf.Max(0, basePrice);
    }
}
