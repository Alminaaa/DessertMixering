using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cashier speed table (one row per level), filled from the design table.
///
/// Row 1 = level 1 = the level the cashier starts at.
///   paymentDuration: seconds per payment AT this level
///   cost:            what it costs to go FROM this level to the next one
/// </summary>
[CreateAssetMenu(fileName = "CashierUpgradeData", menuName = "Dessert Mixering/Cashier Upgrade Data")]
public class CashierUpgradeData : ScriptableObject
{
    [Serializable]
    public class SpeedUpgradeLevel
    {
        [Tooltip("Cost to go from THIS level to the next one.")]
        [Min(0)] public int cost;

        [Tooltip("Seconds per payment AT this level.")]
        [Min(0.05f)] public float paymentDuration;
    }

    [Header("Speed Levels (row 1 = level 1 = start)")]
    public List<SpeedUpgradeLevel> speedLevels = new List<SpeedUpgradeLevel>();

    public int MaxLevel => speedLevels != null ? speedLevels.Count : 0;

    /// <summary>The row of this level (1-based), or null if it does not exist.</summary>
    public SpeedUpgradeLevel GetLevel(int level)
    {
        return level >= 1 && level <= MaxLevel ? speedLevels[level - 1] : null;
    }

    public float GetPaymentDuration(int level, float fallback)
    {
        if (MaxLevel == 0)
            return Mathf.Max(0.05f, fallback);

        SpeedUpgradeLevel entry = GetLevel(Mathf.Clamp(level, 1, MaxLevel));
        return Mathf.Max(0.05f, entry != null ? entry.paymentDuration : fallback);
    }

    /// <summary>Cost to go from this level to the next one (0 at the last level).</summary>
    public int GetUpgradeCost(int level)
    {
        if (level >= MaxLevel)
            return 0;

        SpeedUpgradeLevel entry = GetLevel(level);
        return entry != null ? Mathf.Max(0, entry.cost) : 0;
    }
}
