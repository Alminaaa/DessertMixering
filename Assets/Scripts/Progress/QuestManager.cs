using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs the quests and the player level.
///
/// - Player level = number of finished quest groups (tutorial group = level 0).
/// - Normal groups: every task of the level is open at once and counts from the moment
///   the level starts ("spend 3000" counts money spent since the level began).
///   A finished task waits until the player claims it (quest button or quest list).
/// - Auto Claim groups (tutorial): tasks open one after another and claim by themselves.
/// - Claiming gives one star (level bar +1) and the money reward.
/// - When every task is claimed the level goes up, the level limits of the group
///   are applied and QuestGates of the group open.
///
/// Level limits are worked out again from the finished groups on every load,
/// so the Unlocked Level Limit values set in the Inspector are replaced.
///
/// Put this on its own scene object (only one in the scene).
/// </summary>
public class QuestManager : MonoBehaviour, ISaveable
{
    [Tooltip("All quest groups of this region, in order.")]
    [SerializeField] private QuestDatabase database;

    [Tooltip("The money item (Money), used for task money rewards.")]
    [SerializeField] private ItemData moneyItem;

    [Tooltip("ON: the level limits of the stands, tip box and cashier come from finished groups.")]
    [SerializeField] private bool controlLevelLimits = true;

    [Tooltip("Write quest changes to the Console (editor only).")]
    [SerializeField] private bool logChanges = true;

    public static QuestManager Instance { get; private set; }

    public QuestDatabase Database => database;

    /// <summary>Player level = number of finished groups.</summary>
    public int Level { get; private set; }

    public QuestGroup CurrentGroup => database != null ? database.GetGroup(Level) : null;

    /// <summary>True when every group of the region is finished.</summary>
    public bool AllGroupsDone => database != null && Level >= database.GroupCount;

    /// <summary>Tasks of the current group.</summary>
    public int TaskCount => CurrentGroup != null ? CurrentGroup.TaskCount : 0;

    /// <summary>Stars collected for the current level (level bar left number).</summary>
    public int StarsInLevel
    {
        get
        {
            int count = 0;
            for (int i = 0; i < TaskCount; i++)
                if (IsClaimed(i)) count++;
            return count;
        }
    }

    /// <summary>Stars needed for the next level (level bar right number).</summary>
    public int StarsRequired => TaskCount;

    // ---- The "shown" task: the one the quest button and the tutorial bar show.

    /// <summary>Index of the task to show: a finished one first, else the one closest to done. -1 if none.</summary>
    public int ShownTaskIndex { get; private set; } = -1;

    public QuestTask CurrentTask => GetTask(ShownTaskIndex);
    public long CurrentProgress => ShownTaskIndex >= 0 ? GetProgress(ShownTaskIndex) : 0;
    public int CurrentTarget => ShownTaskIndex >= 0 ? GetTarget(ShownTaskIndex) : 0;
    public bool IsTaskComplete => ShownTaskIndex >= 0 && IsComplete(ShownTaskIndex);

    /// <summary>Anything about the quests changed (progress, claims, level). For the UI.</summary>
    public event Action Changed;

    /// <summary>A task was just finished (before it is claimed).</summary>
    public event Action<QuestTask> TaskCompleted;

    /// <summary>A task was claimed: one star.</summary>
    public event Action<QuestTask> TaskClaimed;

    /// <summary>A group was finished: the group and the new level.</summary>
    public event Action<QuestGroup, int> GroupCompleted;

    // Per task of the current group.
    private readonly List<bool> claimed = new List<bool>();
    private readonly List<long> baselines = new List<long>();
    private readonly List<long> progress = new List<long>();
    private readonly List<bool> completeNotified = new List<bool>();
    private readonly List<bool> forcedComplete = new List<bool>();

    private bool isReady;
    private bool needsFreshBaselines;

    private readonly List<StandUpgrade> stands = new List<StandUpgrade>();
    private readonly List<TipBox> tipBoxes = new List<TipBox>();
    private readonly List<CashierNPC> cashiers = new List<CashierNPC>();
    private readonly Dictionary<string, UnlockZone> unlockZones = new Dictionary<string, UnlockZone>();
    private readonly HashSet<string> warnedMissingZones = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Quest] There is more than one QuestManager in the scene. This one is disabled.", this);
            enabled = false;
            return;
        }

        Instance = this;

        if (database == null)
            Debug.LogError("[Quest] No Quest Database assigned.", this);

        if (moneyItem == null)
            Debug.LogWarning("[Quest] Money Item is not set: money rewards will not be given.", this);

        CacheSceneObjects();

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (Instance == this)
            Instance = null;
    }

    private void CacheSceneObjects()
    {
        // Include inactive objects: locked parts of the kitchen are hidden at start.
        stands.AddRange(FindObjectsByType<StandUpgrade>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        tipBoxes.AddRange(FindObjectsByType<TipBox>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        cashiers.AddRange(FindObjectsByType<CashierNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        foreach (UnlockZone zone in FindObjectsByType<UnlockZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (string.IsNullOrWhiteSpace(zone.SaveId))
                continue;

            if (unlockZones.ContainsKey(zone.SaveId))
                Debug.LogWarning($"[Quest] Two unlock zones use the save id '{zone.SaveId}'.", zone);
            else
                unlockZones.Add(zone.SaveId, zone);
        }
    }

    private void OnGameLoaded()
    {
        ApplyLevelLimits();
        isReady = true;

        // A save from before this system: count from the loaded totals.
        if (needsFreshBaselines)
        {
            needsFreshBaselines = false;
            TakeBaselines(false);
            SaveManager.MarkDirty();
        }

        SkipEmptyGroups();
        Refresh(true, true);
        LogState("Loaded");
    }

    private void Update()
    {
        if (isReady)
            Refresh(false, false);
    }

    // ---------------------------------------------------------------- Reading

    public QuestTask GetTask(int index)
    {
        QuestGroup group = CurrentGroup;
        return group != null && index >= 0 && index < group.TaskCount ? group.tasks[index] : null;
    }

    public bool IsClaimed(int index) => index >= 0 && index < claimed.Count && claimed[index];

    /// <summary>True for tutorial tasks that open later (one after another).</summary>
    public bool IsLocked(int index)
    {
        QuestGroup group = CurrentGroup;

        if (group == null || !group.autoClaim)
            return false;

        return index > FirstUnclaimed();
    }

    public long GetProgress(int index) => index >= 0 && index < progress.Count ? progress[index] : 0;

    public int GetTarget(int index)
    {
        QuestTask task = GetTask(index);
        return task != null ? Mathf.Max(1, task.target) : 0;
    }

    public float GetProgress01(int index)
    {
        int target = GetTarget(index);
        return target > 0 ? Mathf.Clamp01((float)GetProgress(index) / target) : 0f;
    }

    public bool IsComplete(int index)
    {
        if (index < 0 || index >= progress.Count)
            return false;

        return forcedComplete[index] || progress[index] >= GetTarget(index);
    }

    /// <summary>True when the group is finished (its rewards and gates are open).</summary>
    public bool IsGroupCompleted(QuestGroup group)
    {
        if (database == null || group == null)
            return false;

        int index = database.IndexOf(group);
        return index >= 0 && index < Level;
    }

    /// <summary>Progress of a task by reference (for older callers).</summary>
    public long GetProgress(QuestTask task)
    {
        QuestGroup group = CurrentGroup;
        int index = group != null && group.tasks != null ? group.tasks.IndexOf(task) : -1;
        return GetProgress(index);
    }

    // ---------------------------------------------------------------- Claiming

    /// <summary>Claims the shown task if it is finished. Returns false if there is nothing to claim.</summary>
    public bool ClaimCurrentTask()
    {
        return ClaimTask(ShownTaskIndex);
    }

    /// <summary>
    /// Claims a finished task: one star, money reward.
    /// Returns false if the task is not finished, already claimed or locked.
    /// </summary>
    public bool ClaimTask(int index)
    {
        QuestTask task = GetTask(index);

        if (!isReady || task == null || IsClaimed(index) || IsLocked(index) || !IsComplete(index))
            return false;

        claimed[index] = true;

        if (task.rewardMoney > 0 && moneyItem != null && PlayerInventory.Instance != null)
            PlayerInventory.Instance.TryAdd(moneyItem, task.rewardMoney);

        Log($"Claimed: '{task.description}' ({StarsInLevel}/{StarsRequired})");
        TaskClaimed?.Invoke(task);

        QuestGroup group = CurrentGroup;

        if (StarsInLevel >= group.TaskCount)
        {
            CompleteGroup(group);
        }
        else if (group.autoClaim)
        {
            // Tutorial: the next task counts from now.
            int next = FirstUnclaimed();
            if (next >= 0)
            {
                baselines[next] = ReadBaseline(next);
                Log($"New task: '{GetTask(next).description}'");
            }
        }

        SaveManager.MarkDirty();
        Refresh(true, false);
        return true;
    }

    private void CompleteGroup(QuestGroup group)
    {
        Level++;
        Log($"Group finished: {group.displayName}. Level {Level}");

        ApplyLevelLimits();
        StartGroup();
        GroupCompleted?.Invoke(group, Level);

        SkipEmptyGroups();
    }

    private void SkipEmptyGroups()
    {
        QuestGroup group = CurrentGroup;

        while (group != null && group.TaskCount == 0)
        {
            Debug.LogWarning($"[Quest] Group '{group.displayName}' has no tasks. It is finished at once.", group);
            Level++;
            ApplyLevelLimits();
            StartGroup();
            GroupCompleted?.Invoke(group, Level);
            SaveManager.MarkDirty();
            group = CurrentGroup;
        }
    }

    /// <summary>Opens the tasks of the current group: everything counts from now.</summary>
    private void StartGroup()
    {
        ResizeLists();

        for (int i = 0; i < claimed.Count; i++)
        {
            claimed[i] = false;
            completeNotified[i] = false;
            forcedComplete[i] = false;
            progress[i] = 0;
        }

        TakeBaselines(true);

        QuestGroup group = CurrentGroup;
        if (group != null)
            Log($"Level {Level} started: {group.TaskCount} tasks.");
    }

    /// <summary>Counting tasks start from the current totals.</summary>
    private void TakeBaselines(bool all)
    {
        for (int i = 0; i < baselines.Count; i++)
        {
            if (all || !IsClaimed(i))
                baselines[i] = ReadBaseline(i);
        }
    }

    private long ReadBaseline(int index)
    {
        QuestTask task = GetTask(index);
        return task != null && task.IsCounting ? ReadValue(task) : 0;
    }

    private void ResizeLists()
    {
        int count = TaskCount;
        Resize(claimed, count, false);
        Resize(baselines, count, 0L);
        Resize(progress, count, 0L);
        Resize(completeNotified, count, false);
        Resize(forcedComplete, count, false);
    }

    private static void Resize<T>(List<T> list, int count, T fill)
    {
        while (list.Count > count) list.RemoveAt(list.Count - 1);
        while (list.Count < count) list.Add(fill);
    }

    private int FirstUnclaimed()
    {
        for (int i = 0; i < TaskCount; i++)
            if (!IsClaimed(i)) return i;
        return -1;
    }

    // ---------------------------------------------------------------- Progress

    /// <summary>Reads every task's progress, reports new finished tasks, auto claims tutorial tasks.</summary>
    private void Refresh(bool forceEvent, bool loading)
    {
        QuestGroup group = CurrentGroup;
        ResizeLists();

        bool changed = forceEvent;

        for (int i = 0; i < TaskCount; i++)
        {
            long value = 0;

            if (IsClaimed(i))
            {
                value = GetTarget(i);
            }
            else if (!IsLocked(i))
            {
                QuestTask task = GetTask(i);
                long raw = ReadValue(task);
                value = task.IsCounting ? raw - baselines[i] : raw;
                value = Math.Max(0, Math.Min(value, GetTarget(i)));
            }

            if (value != progress[i])
            {
                progress[i] = value;
                changed = true;
            }

            bool done = !IsClaimed(i) && !IsLocked(i) && IsComplete(i);

            if (done && !completeNotified[i])
            {
                completeNotified[i] = true;
                changed = true;

                if (!loading)
                {
                    Log($"Task done: '{GetTask(i).description}'");
                    TaskCompleted?.Invoke(GetTask(i));
                }
            }
        }

        int shown = PickShownTask();
        if (shown != ShownTaskIndex)
        {
            ShownTaskIndex = shown;
            changed = true;
        }

        // Tutorial: a finished task is claimed by itself.
        if (group != null && group.autoClaim && ShownTaskIndex >= 0 && IsComplete(ShownTaskIndex))
        {
            ClaimTask(ShownTaskIndex);
            return;
        }

        if (changed)
            Changed?.Invoke();
    }

    private int PickShownTask()
    {
        QuestGroup group = CurrentGroup;

        if (group == null)
            return -1;

        if (group.autoClaim)
            return FirstUnclaimed();

        int best = -1;
        float bestValue = -1f;

        for (int i = 0; i < TaskCount; i++)
        {
            if (IsClaimed(i))
                continue;

            // Finished tasks come first, then the one closest to done.
            float value = IsComplete(i) ? 2f : GetProgress01(i);

            if (value > bestValue)
            {
                best = i;
                bestValue = value;
            }
        }

        return best;
    }

    /// <summary>The raw value a task is measured with (a stat total, a level, 0/1 for zones).</summary>
    private long ReadValue(QuestTask task)
    {
        if (task == null)
            return 0;

        switch (task.goal)
        {
            case QuestGoal.Sell: return Stat(StatKeys.Sold, task.item);
            case QuestGoal.EarnMoney: return Stat(StatKeys.MoneyEarned, null);
            case QuestGoal.SpendMoney: return Stat(StatKeys.MoneySpent, null);
            case QuestGoal.Collect: return Stat(StatKeys.Collected, task.item);
            case QuestGoal.Bake: return Stat(StatKeys.Baked, task.item);
            case QuestGoal.PlaceOnCounter: return Stat(StatKeys.PlacedOnCounter, task.item);
            case QuestGoal.BuyPriceUpgrades: return Stat(StatKeys.PriceUpgrades, task.item);
            case QuestGoal.BuyTipUpgrades: return Stat(StatKeys.TipUpgrades, null);
            case QuestGoal.BuyCashierUpgrades: return Stat(StatKeys.CashierUpgrades, null);

            case QuestGoal.ReachPriceLevel:
                StandUpgrade stand = FindStand(task.item);
                return stand != null ? stand.PriceLevel : 0;

            case QuestGoal.ReachTipLevel:
                return tipBoxes.Count > 0 && tipBoxes[0] != null ? tipBoxes[0].TipLevel : 0;

            case QuestGoal.ReachCashierLevel:
                return cashiers.Count > 0 && cashiers[0] != null ? cashiers[0].SpeedLevel : 0;

            case QuestGoal.UnlockZone:
                if (!string.IsNullOrEmpty(task.zoneId) && unlockZones.TryGetValue(task.zoneId, out UnlockZone zone) && zone != null)
                    return zone.CurrentState == UnlockZone.State.Unlocked ? 1 : 0;

                // A missing zone would block the quests forever, so it counts as done.
                if (warnedMissingZones.Add(task.zoneId ?? string.Empty))
                    Debug.LogWarning($"[Quest] No unlock zone with save id '{task.zoneId}' for task '{task.description}'. It counts as done.", this);
                return 1;
        }

        return 0;
    }

    private static long Stat(string key, ItemData item)
    {
        if (GameStats.Instance == null)
            return 0;

        return item != null ? GameStats.Instance.Get(key, item) : GameStats.Instance.Get(key);
    }

    private StandUpgrade FindStand(ItemData product)
    {
        foreach (StandUpgrade stand in stands)
        {
            if (stand != null && stand.ProductItem == product)
                return stand;
        }

        return null;
    }

    // ---------------------------------------------------------------- Level limits

    /// <summary>Sets every level limit from the finished groups (start level when no group opened it).</summary>
    private void ApplyLevelLimits()
    {
        if (!controlLevelLimits || database == null)
            return;

        foreach (StandUpgrade stand in stands)
        {
            if (stand != null)
                stand.SetUnlockedPriceLevelLimit(GetLimit(LevelLimitTarget.ProductPrice, stand.ProductItem, StandUpgrade.StartLevel));
        }

        foreach (TipBox tipBox in tipBoxes)
        {
            if (tipBox != null)
                tipBox.SetUnlockedTipLevelLimit(GetLimit(LevelLimitTarget.TipBox, null, TipBox.StartLevel));
        }

        foreach (CashierNPC cashier in cashiers)
        {
            if (cashier != null)
                cashier.SetUnlockedSpeedLevelLimit(GetLimit(LevelLimitTarget.Cashier, null, CashierNPC.StartLevel));
        }
    }

    private int GetLimit(LevelLimitTarget target, ItemData product, int startLevel)
    {
        int limit = startLevel;
        int finished = Mathf.Min(Level, database.GroupCount);

        for (int i = 0; i < finished; i++)
        {
            QuestGroup group = database.GetGroup(i);

            if (group == null || group.levelLimitRewards == null)
                continue;

            foreach (LevelLimitReward reward in group.levelLimitRewards)
            {
                if (reward == null || reward.target != target)
                    continue;

                if (target == LevelLimitTarget.ProductPrice && reward.product != product)
                    continue;

                limit = Mathf.Max(limit, reward.maxLevel);
            }
        }

        return limit;
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        Level = 0;
        ShownTaskIndex = -1;
        needsFreshBaselines = false;

        claimed.Clear();
        baselines.Clear();
        progress.Clear();
        completeNotified.Clear();
        forcedComplete.Clear();

        // Totals are 0 in a new game, so every baseline is 0 too.
        ResizeLists();
    }

    public void WriteTo(SaveData data)
    {
        data.quest = new SaveData.QuestState
        {
            hasData = true,
            level = Level,
            groupId = CurrentGroup != null ? CurrentGroup.id : string.Empty,
            claimed = new List<bool>(claimed),
            baselines = new List<long>(baselines)
        };
    }

    public void LoadFrom(SaveData data)
    {
        OnNewGame();

        SaveData.QuestState state = data.quest;

        if (state == null || !state.hasData || database == null)
        {
            // Save from before the quests: the tasks count from the loaded totals.
            needsFreshBaselines = true;
            return;
        }

        int groupIndex = database.IndexOfId(state.groupId);
        Level = groupIndex >= 0 ? groupIndex : Mathf.Clamp(state.level, 0, database.GroupCount);
        ResizeLists();

        bool hasLists = state.claimed != null && state.claimed.Count == TaskCount &&
                        state.baselines != null && state.baselines.Count == TaskCount;

        if (hasLists)
        {
            for (int i = 0; i < TaskCount; i++)
            {
                claimed[i] = state.claimed[i];
                baselines[i] = Math.Max(0, state.baselines[i]);
            }
        }
        else
        {
            // Save from the one-task-at-a-time version: earlier tasks were claimed.
            for (int i = 0; i < TaskCount; i++)
                claimed[i] = i < state.taskIndex;

            needsFreshBaselines = true;
        }
    }

    // ---------------------------------------------------------------- Logs and tests

    private void Log(string message)
    {
#if UNITY_EDITOR
        if (logChanges)
            Debug.Log("[Quest] " + message, this);
#endif
    }

    private void LogState(string prefix)
    {
        QuestTask task = CurrentTask;
        Log(task != null
            ? $"{prefix}. Level {Level}, stars {StarsInLevel}/{StarsRequired}, shown task '{task.description}' {CurrentProgress}/{CurrentTarget}"
            : $"{prefix}. Level {Level}, all quest groups finished.");
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Print Quest State")]
    private void TestPrintState()
    {
        if (!Application.isPlaying)
            return;

        LogState("State");

        for (int i = 0; i < TaskCount; i++)
            Log($"  [{i}] '{GetTask(i).description}' {GetProgress(i)}/{GetTarget(i)}{(IsClaimed(i) ? " claimed" : IsComplete(i) ? " done" : "")}");
    }

    [ContextMenu("Test / Finish Shown Task (Claim With Button)")]
    private void TestFinishOnly()
    {
        if (!Application.isPlaying || !isReady || ShownTaskIndex < 0)
            return;

        // Same as reaching the goal: the task turns green and waits for a tap.
        forcedComplete[ShownTaskIndex] = true;
        Refresh(true, false);
    }

    [ContextMenu("Test / Finish And Claim Shown Task")]
    private void TestFinishAndClaim()
    {
        if (!Application.isPlaying || !isReady || ShownTaskIndex < 0)
            return;

        int index = ShownTaskIndex;
        forcedComplete[index] = true;
        Refresh(false, false);

        if (!IsClaimed(index))
            ClaimTask(index);
    }

    /// <summary>Recording / test helper (editor only): finishes and claims the current group.</summary>
    public void DebugFinishCurrentGroup()
    {
        TestFinishGroup();
    }

    [ContextMenu("Test / Finish Current Group")]
    private void TestFinishGroup()
    {
        if (!Application.isPlaying || !isReady)
            return;

        int startLevel = Level;

        for (int i = 0; i < 100 && Level == startLevel && ShownTaskIndex >= 0; i++)
            TestFinishAndClaim();
    }
#endif
}
