using System;
using System.Collections.Generic;

/// <summary>
/// Everything that is written to the save file.
/// Later parts add their own fields here (stands, unlocked areas, quests...).
/// Only simple types and lists: this class is turned into JSON.
/// </summary>
[Serializable]
public class SaveData
{
    /// <summary>Raise this when the save format changes, so old saves can be upgraded.</summary>
    public const int CurrentVersion = 10;

    /// <summary>
    /// From version 7, upgrade levels start at 1 (row 1 of the design table).
    /// Older saves started at 0, so their levels are moved up by one when loading.
    /// </summary>
    public const int FirstVersionWithLevelsFromOne = 7;

    public int version = CurrentVersion;

    /// <summary>When the file was written (UTC, ISO format). Useful for offline earnings later.</summary>
    public string savedAtUtc;

    public List<ItemCount> inventory = new List<ItemCount>();

    // Comrade state is additive: all previous quest and economy fields remain.
    public List<ComradeWorkerState> comradeWorkers = new List<ComradeWorkerState>();
    public List<ComradeUpgradeState> comradeUpgrades = new List<ComradeUpgradeState>();

    public List<StorageState> storages = new List<StorageState>();

    public List<OvenState> ovens = new List<OvenState>();

    public List<CounterState> counters = new List<CounterState>();

    public List<UnlockZoneState> unlockZones = new List<UnlockZoneState>();

    public List<StandUpgradeState> standUpgrades = new List<StandUpgradeState>();

    public List<TipBoxState> tipBoxes = new List<TipBoxState>();

    public List<CashierState> cashiers = new List<CashierState>();

    /// <summary>Totals counted by GameStats (desserts sold, money earned...).</summary>
    public List<StatValue> stats = new List<StatValue>();

    /// <summary>Character upgrade levels (CharacterProgress): key = stat name, value = level.</summary>
    public List<StatValue> characterStats = new List<StatValue>();

    /// <summary>The tutorial mixer was picked up (MixerPickup). Added in version 8.</summary>
    public bool mixerPicked;

    /// <summary>Player level and quest progress (QuestManager).</summary>
    public QuestState quest = new QuestState();

    [Serializable]
    public class QuestState
    {
        /// <summary>False in saves written before the quests existed.</summary>
        public bool hasData;
        public int level;
        public string groupId;
        public int taskIndex;
        public bool taskComplete;
        public long taskBaseline;

        /// <summary>Per task of the current group: claimed, and the stat total when the level started.</summary>
        public List<bool> claimed = new List<bool>();
        public List<long> baselines = new List<long>();
    }

    [Serializable]
    public class StatValue
    {
        public string key;
        public long value;
    }

    [Serializable]
    public class CashierState
    {
        public string id;
        public int level;
        public int paid;
        public bool workDisabled;
    }

    [Serializable]
    public class TipBoxState
    {
        public string id;
        public int level;
        public int paid;

        /// <summary>Tips waiting in the box to be collected.</summary>
        public int stored;
    }

    [Serializable]
    public class StandUpgradeState
    {
        public string id;
        public int priceLevel;
        public int pricePaid;
    }

    [Serializable]
    public class ComradeWorkerState
    {
        public string id;
        public string kind;
        public string assignmentId;
        public bool delivering;
        public bool retiring;
        public bool hasPosition;
        public float x;
        public float y;
        public List<ItemCount> items = new List<ItemCount>();
    }

    [Serializable]
    public class ComradeUpgradeState
    {
        public string type;
        public int level;
        public int paid;
    }

    [Serializable]
    public class StorageState
    {
        public string id;
        public List<ItemCount> items = new List<ItemCount>();
    }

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
}
