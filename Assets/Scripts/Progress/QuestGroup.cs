using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What a quest task asks the player to do.</summary>
public enum QuestGoal
{
    // Counted from the moment the task starts ("sell 10" = 10 more sales).
    Sell,
    EarnMoney,
    SpendMoney,
    Collect,
    Bake,
    PlaceOnCounter,
    BuyPriceUpgrades,
    BuyTipUpgrades,
    BuyCashierUpgrades,

    // Absolute: done when the level is reached, whenever it was bought.
    ReachPriceLevel,
    ReachTipLevel,
    ReachCashierLevel,

    // Done when the unlock zone with this save id is paid.
    UnlockZone
}

/// <summary>Which upgrade a level limit reward raises.</summary>
public enum LevelLimitTarget
{
    ProductPrice,
    TipBox,
    Cashier
}

/// <summary>One task of a quest group.</summary>
[Serializable]
public class QuestTask
{
    [Tooltip("Text shown to the player, e.g. 'Sell 10 desserts'.")]
    public string description = "New task";

    [Tooltip("Icon shown in the quest list and the quest button (optional).")]
    public Sprite icon;

    public QuestGoal goal = QuestGoal.Sell;

    [Tooltip("Optional for counting goals: only this item counts (empty = every item). " +
             "Required for Reach Price Level: the product (e.g. Puding_Cooked).")]
    public ItemData item;

    [Tooltip("Only for Unlock Zone: the Save Id of the unlock zone.")]
    public string zoneId;

    [Tooltip("How many / which level. For Unlock Zone leave it at 1.")]
    [Min(1)] public int target = 1;

    [Tooltip("Money given when the task is claimed (0 = only the star).")]
    [Min(0)] public int rewardMoney;

    [Tooltip("Id of a QuestHintPoint in the scene. The hint button moves the camera there (later step).")]
    public string hintId;

    /// <summary>True for goals that count from the moment the task starts.</summary>
    public bool IsCounting => goal <= QuestGoal.BuyCashierUpgrades;
}

/// <summary>A level limit raised when a quest group is finished.</summary>
[Serializable]
public class LevelLimitReward
{
    public LevelLimitTarget target = LevelLimitTarget.ProductPrice;

    [Tooltip("Only for Product Price: which product (e.g. Puding_Cooked).")]
    public ItemData product;

    [Tooltip("The player may upgrade up to this level after the group is finished.")]
    [Min(1)] public int maxLevel = 10;
}

/// <summary>
/// One quest group = one player level.
/// Its tasks open one after another. When all are claimed the player levels up,
/// the level limit rewards are applied and QuestGates of this group open.
///
/// Create: right click in the Project window > Create > Dessert Mixering > Quest Group.
/// </summary>
[CreateAssetMenu(fileName = "QuestGroup", menuName = "Dessert Mixering/Quest Group")]
public class QuestGroup : ScriptableObject
{
    [Tooltip("Unique id used by the save file. Do not change it after release.")]
    public string id = "group";

    [Tooltip("Name for the editor / debug logs.")]
    public string displayName = "Group";

    [Tooltip("ON: a finished task is claimed by itself (tutorial). OFF: the player taps the quest button.")]
    public bool autoClaim;

    public List<QuestTask> tasks = new List<QuestTask>();

    [Tooltip("Level limits raised when every task of this group is claimed.")]
    public List<LevelLimitReward> levelLimitRewards = new List<LevelLimitReward>();

    public int TaskCount => tasks != null ? tasks.Count : 0;
}
