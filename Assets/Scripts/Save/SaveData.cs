
using System;
using System.Collections.Generic;

/// <summary>
/// Everything that is written to the save file.
/// Only simple types and lists: this class is turned into JSON.
/// </summary>
[Serializable]
public class SaveData
{
    public const int CurrentVersion = 2;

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

    // NEW: Stand upgrade progress.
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

        // Legacy progress in seconds.
        public float progress;

        // NEW: Progress independent of baking duration.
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

    // NEW: Runtime upgrade levels for one stand.
    [Serializable]
    public class StandUpgradeState
    {
        public string id;

        public int priceLevel;
        public int bakingLevel;
        public int profitLevel;
    }
}
