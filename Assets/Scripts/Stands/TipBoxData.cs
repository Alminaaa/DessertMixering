using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TipBoxData", menuName = "Dessert Mixering/Tip Box Data")]
public class TipBoxData : ScriptableObject
{
    [Serializable]
    public class TipUpgradeLevel
    {
        [Min(0)] public int cost;
        [Min(0)] public int tipAmount;
    }

    [Min(0)] public int baseTipAmount = 4;
    public List<TipUpgradeLevel> tipLevels = new List<TipUpgradeLevel>();
    public int MaxLevel => tipLevels != null ? tipLevels.Count : 0;

    public TipUpgradeLevel GetNextUpgrade(int level) =>
        level >= 0 && level < MaxLevel ? tipLevels[level] : null;

    public int GetTipAmount(int level)
    {
        if (level <= 0 || MaxLevel == 0) return Mathf.Max(0, baseTipAmount);
        var entry = tipLevels[Mathf.Clamp(level, 1, MaxLevel) - 1];
        return Mathf.Max(0, entry != null ? entry.tipAmount : baseTipAmount);
    }
}
