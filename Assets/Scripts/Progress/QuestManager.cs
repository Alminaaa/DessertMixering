using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs the quests and the player level.
///
/// - The player level = number of finished quest groups (tutorial group = level 0).
/// - The tasks of the current group open one after another; only one is active.
/// - A finished task waits to be claimed (the quest button, later step).
///   Groups with "Auto Claim" (tutorial) claim by themselves.
/// - Claiming gives one star (level bar +1), the money reward and opens the next task.
/// - When every task of the group is claimed, the level goes up, the level limits
///   of the group are applied and QuestGates of the group open.
///
/// Counting goals ("sell 10") count from the moment the task opens.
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

    /// <summary>Index of the active task inside the current group (= tasks claimed in this group).</summary>
    public int TaskIndex { get; private set; }

    /// <summary>The active task is finished and waits to be claimed.</summary>
    public bool IsTaskComplete { get; private set; }

    public QuestGroup CurrentGroup => database != null ? database.GetGroup(Level) : null;

    public QuestTask CurrentTask
    {
        get
        {
            QuestGroup group = CurrentGroup;
            return group != null && TaskIndex >= 0 && TaskIndex < group.TaskCount ? group.tasks[TaskIndex] : null;
        }
    }

    /// <summary>True when every group of the region is finished.</summary>
    public bool AllGroupsDone => database != null && Level >= database.GroupCount;

    /// <summary>Stars collected for the current level (level bar left number).</summary>
    public int StarsInLevel => TaskIndex;

    /// <summary>Stars needed for the next level (level bar right number).</summary>
    public int StarsRequired => CurrentGroup != null ? CurrentGroup.TaskCount : 0;

    /// <summary>Progress of the active task (clamped to its target).</summary>
    public long CurrentProgress { get; private set; }

    public int CurrentTarget => CurrentTask != null ? Mathf.Max(1, CurrentTask.target) : 0;

    public float CurrentProgress01 => CurrentTarget > 0 ? Mathf.Clamp01((float)CurrentProgress / CurrentTarget) : 0f;

    /// <summary>Anything about the quests changed (progress, task, level). For the UI.</summary>
    public event Action Changed;

    /// <summary>The active task is finished (before it is claimed).</summary>
    public event Action<QuestTask> TaskCompleted;

    /// <summary>A task was claimed: one star.</summary>
    public event Action<QuestTask> TaskClaimed;

    /// <summary>A group was finished: the group and the new level.</summary>
    public event Action<QuestGroup, int> GroupCompleted;

    private long taskBaseline;
    private bool isReady;
    private bool startTaskAfterLoad;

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

        // A save from before the quests: the first task counts from the loaded totals.
        if (startTaskAfterLoad)
        {
            startTaskAfterLoad = false;
            StartTask();
            SaveManager.MarkDirty();
        }

        // A group without tasks may already be finished.
        SkipEmptyGroups();

        // An auto claim task saved as finished is claimed now.
        if (IsTaskComplete && CurrentGroup != null && CurrentGroup.autoClaim)
            ClaimCurrentTask();

        RefreshProgress(true);
        LogState("Loaded");
    }

    private void Update()
    {
        if (isReady)
            RefreshProgress(false);
    }

    // ---------------------------------------------------------------- Reading

    /// <summary>True when the group is finished (its rewards and gates are open).</summary>
    public bool IsGroupCompleted(QuestGroup group)
    {
        if (database == null || group == null)
            return false;

        int index = database.IndexOf(group);
        return index >= 0 && index < Level;
    }

    /// <summary>Progress of any task, e.g. for the quest list (counting goals only count for the active task).</summary>
    public long GetProgress(QuestTask task)
    {
        if (task == null)
            return 0;

        if (task == CurrentTask)
            return CurrentProgress;

        return task.IsCounting ? 0 : Math.Min(ReadValue(task), Mathf.Max(1, task.target));
    }

    // ---------------------------------------------------------------- Claiming

    /// <summary>
    /// Claims the finished active task: one star, money reward, next task.
    /// Returns false if there is nothing to claim.
    /// </summary>
    public bool ClaimCurrentTask()
    {
        QuestTask task = CurrentTask;

        if (!isReady || task == null || !IsTaskComplete)
            return false;

        if (task.rewardMoney > 0 && moneyItem != null && PlayerInventory.Instance != null)
            PlayerInventory.Instance.TryAdd(moneyItem, task.rewardMoney);

        TaskIndex++;
        IsTaskComplete = false;

        Log($"Claimed: '{task.description}' ({StarsInLevel}/{StarsRequired})");
        TaskClaimed?.Invoke(task);

        QuestGroup group = CurrentGroup;

        if (group != null && TaskIndex >= group.TaskCount)
            CompleteGroup(group);
        else
            StartTask();

        SaveManager.MarkDirty();
        RefreshProgress(true);
        return true;
    }

    private void CompleteGroup(QuestGroup group)
    {
        Level++;
        TaskIndex = 0;
        IsTaskComplete = false;

        Log($"Group finished: {group.displayName}. Level {Level}");

        ApplyLevelLimits();
        GroupCompleted?.Invoke(group, Level);

        SkipEmptyGroups();
        StartTask();
    }

    private void SkipEmptyGroups()
    {
        QuestGroup group = CurrentGroup;

        while (group != null && group.TaskCount == 0)
        {
            Debug.LogWarning($"[Quest] Group '{group.displayName}' has no tasks. It is finished at once.", group);
            CompleteGroupWithoutTasks(group);
            group = CurrentGroup;
        }
    }

    private void CompleteGroupWithoutTasks(QuestGroup group)
    {
        Level++;
        TaskIndex = 0;
        IsTaskComplete = false;
        ApplyLevelLimits();
        GroupCompleted?.Invoke(group, Level);
        SaveManager.MarkDirty();
    }

    /// <summary>Opens the active task: counting goals start from the current totals.</summary>
    private void StartTask()
    {
        IsTaskComplete = false;
        QuestTask task = CurrentTask;
        taskBaseline = task != null && task.IsCounting ? ReadValue(task) : 0;

        if (task != null)
            Log($"New task: '{task.description}'");
    }

    // ---------------------------------------------------------------- Progress

    private void RefreshProgress(bool forceEvent)
    {
        QuestTask task = CurrentTask;
        long progress = 0;

        if (task != null)
        {
            long value = ReadValue(task);
            progress = task.IsCounting ? value - taskBaseline : value;
            progress = Math.Max(0, Math.Min(progress, Mathf.Max(1, task.target)));
        }

        bool changed = progress != CurrentProgress;
        CurrentProgress = progress;

        if (task != null && !IsTaskComplete && progress >= Mathf.Max(1, task.target))
        {
            IsTaskComplete = true;
            changed = true;
            SaveManager.MarkDirty();

            Log($"Task done: '{task.description}'");
            TaskCompleted?.Invoke(task);

            if (CurrentGroup != null && CurrentGroup.autoClaim)
            {
                ClaimCurrentTask();
                return;
            }
        }

        if (changed || forceEvent)
            Changed?.Invoke();
    }

    /// <summary>The raw value a task is measured with (a stat total, a level, 0/1 for zones).</summary>
    private long ReadValue(QuestTask task)
    {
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
        TaskIndex = 0;
        IsTaskComplete = false;
        CurrentProgress = 0;

        // Totals are 0 in a new game, so the baseline is 0 too.
        taskBaseline = 0;
        startTaskAfterLoad = false;
    }

    public void WriteTo(SaveData data)
    {
        data.quest = new SaveData.QuestState
        {
            hasData = true,
            level = Level,
            groupId = CurrentGroup != null ? CurrentGroup.id : string.Empty,
            taskIndex = TaskIndex,
            taskComplete = IsTaskComplete,
            taskBaseline = taskBaseline
        };
    }

    public void LoadFrom(SaveData data)
    {
        OnNewGame();

        SaveData.QuestState state = data.quest;

        if (state == null || !state.hasData || database == null)
        {
            // Save from before the quests: the quests start when everything is loaded.
            startTaskAfterLoad = true;
            return;
        }

        int groupIndex = database.IndexOfId(state.groupId);
        Level = groupIndex >= 0 ? groupIndex : Mathf.Clamp(state.level, 0, database.GroupCount);

        QuestGroup group = CurrentGroup;
        TaskIndex = group != null ? Mathf.Clamp(state.taskIndex, 0, Mathf.Max(0, group.TaskCount - 1)) : 0;
        IsTaskComplete = state.taskComplete;
        taskBaseline = Math.Max(0, state.taskBaseline);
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
            ? $"{prefix}. Level {Level}, stars {StarsInLevel}/{StarsRequired}, task '{task.description}' {CurrentProgress}/{CurrentTarget}{(IsTaskComplete ? " (done, waiting to be claimed)" : "")}"
            : $"{prefix}. Level {Level}, all quest groups finished.");
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Print Quest State")]
    private void TestPrintState()
    {
        if (Application.isPlaying)
            LogState("State");
    }

    [ContextMenu("Test / Claim Task")]
    private void TestClaim()
    {
        if (!Application.isPlaying)
            return;

        if (!ClaimCurrentTask())
            Debug.LogWarning("[Quest] Nothing to claim: the active task is not finished.", this);
    }

    [ContextMenu("Test / Finish Task (Claim With Button)")]
    private void TestFinishOnly()
    {
        if (!Application.isPlaying || !isReady || CurrentTask == null || IsTaskComplete)
            return;

        // Same as reaching the goal: the quest button turns green and waits for a tap.
        IsTaskComplete = true;
        SaveManager.MarkDirty();
        TaskCompleted?.Invoke(CurrentTask);

        if (CurrentGroup != null && CurrentGroup.autoClaim)
            ClaimCurrentTask();
        else
            Changed?.Invoke();
    }

    [ContextMenu("Test / Finish And Claim Task")]
    private void TestFinishAndClaim()
    {
        if (!Application.isPlaying || CurrentTask == null)
            return;

        if (!IsTaskComplete)
        {
            IsTaskComplete = true;
            TaskCompleted?.Invoke(CurrentTask);
        }

        ClaimCurrentTask();
    }

    [ContextMenu("Test / Finish Current Group")]
    private void TestFinishGroup()
    {
        if (!Application.isPlaying || !isReady)
            return;

        int startLevel = Level;

        // Claims every task of the current group, one after another (with a safety limit).
        for (int i = 0; i < 100 && Level == startLevel && CurrentTask != null; i++)
            TestFinishAndClaim();
    }
#endif
}
