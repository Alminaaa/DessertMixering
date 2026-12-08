
using System;
using System.Collections.Generic;

[Serializable]
public class SaveData
{
    public const int CurrentVersion = 3;

    public int version = CurrentVersion;

    public string savedAtUtc;

    public List<ItemCount> inventory =
        new List<ItemCount>();

    public List<OvenState> ovens =
        new List<OvenState>();

    public List<CounterState> counters =
        new List<CounterState>();

    public List<UnlockZoneState> unlockZones =
        new List<UnlockZoneState>();

    public List<StandUpgradeState> standUpgrades =
        new List<StandUpgradeState>();

    [Serializable]
    public class ItemCount
    {
        public string id;
        public int count;
    }

    [Serializable]
    public class OvenState
    {
        public string id;
        public int queued;
        public int cooked;

        public float progress;

        public bool hasNormalizedProgress;
        public float normalizedProgress;
    }

    [Serializable]
    public class CounterState
    {
        public string id;
        public int stock;
    }

    [Serializable]
    public class UnlockZoneState
    {
        public string id;
        public int state;
        public int paid;
    }

    [Serializable]
    public class StandUpgradeState
    {
        public string id;

        public int priceLevel;
        public int bakingLevel;
        public int profitLevel;

        // Partial upgrade payments.
        public int pricePaid;
        public int bakingPaid;
        public int profitPaid;
    }
}
