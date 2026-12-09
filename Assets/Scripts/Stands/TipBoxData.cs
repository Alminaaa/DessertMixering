using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tip table (one row per level), filled from the design table.
///
/// Row 1 = level 1 = the level the tip box starts at.
///   tipAmount: tip per sale AT this level
///   cost:      what it costs to go FROM this level to the next one
/// </summary>
[CreateAssetMenu(fileName = "TipBoxData", menuName = "Dessert Mixering/Tip Box Data")]
public class TipBoxData : ScriptableObject
{
    [Serializable]
    public class TipUpgradeLevel
    {
        [Tooltip("Cost to go from THIS level to the next one.")]
        [Min(0)] public int cost;

        [Tooltip("Tip per sale AT this level.")]
        [Min(0)] public int tipAmount;
    }

    [Header("Tip Levels (row 1 = level 1 = start)")]
    public List<TipUpgradeLevel> tipLevels = new List<TipUpgradeLevel>();

    public int MaxLevel => tipLevels != null ? tipLevels.Count : 0;

    /// <summary>The row of this level (1-based), or null if it does not exist.</summary>
    public TipUpgradeLevel GetLevel(int level)
    {
        return level >= 1 && level <= MaxLevel ? tipLevels[level - 1] : null;
    }

    public int GetTipAmount(int level)
    {
        if (MaxLevel == 0)
            return 0;

        TipUpgradeLevel entry = GetLevel(Mathf.Clamp(level, 1, MaxLevel));
        return entry != null ? Mathf.Max(0, entry.tipAmount) : 0;
    }

    /// <summary>Cost to go from this level to the next one (0 at the last level).</summary>
    public int GetUpgradeCost(int level)
    {
        if (level >= MaxLevel)
            return 0;

        TipUpgradeLevel entry = GetLevel(level);
        return entry != null ? Mathf.Max(0, entry.cost) : 0;
    }
}
