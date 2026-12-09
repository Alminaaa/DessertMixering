using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CashierUpgradeData", menuName = "Dessert Mixering/Cashier Upgrade Data")]
public class CashierUpgradeData : ScriptableObject
{
    [Serializable]
    public class SpeedUpgradeLevel
    {
        [Min(0)] public int cost;
        [Min(0.05f)] public float paymentDuration;
    }

    [Min(0.05f)] public float basePaymentDuration = 5.2f;
    public List<SpeedUpgradeLevel> speedLevels = new List<SpeedUpgradeLevel>();
    public int MaxLevel => speedLevels != null ? speedLevels.Count : 0;

    public SpeedUpgradeLevel GetNextUpgrade(int level) =>
        level >= 0 && level < MaxLevel ? speedLevels[level] : null;

    public float GetPaymentDuration(int level)
    {
        if (level <= 0 || MaxLevel == 0) return Mathf.Max(0.05f, basePaymentDuration);
        var entry = speedLevels[Mathf.Clamp(level, 1, MaxLevel) - 1];
        return Mathf.Max(0.05f, entry != null ? entry.paymentDuration : basePaymentDuration);
    }
}
