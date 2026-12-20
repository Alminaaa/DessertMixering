using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Quests > Create Quest Data
///
/// Creates (or refreshes) the quest groups of the first kitchen from the design task list,
/// and the QuestDatabase that holds them in order, in Assets/Data/Quests.
/// Existing assets are updated in place, so scene references stay connected.
/// Running it again resets every task and reward to these values.
/// </summary>
public static class QuestDataSetup
{
    private const string Folder = "Assets/Data/Quests";
    private const string ItemFolder = "Assets/Data/Items";

    [MenuItem("Tools/Quests/Create Quest Data")]
    private static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<QuestDatabase>(Folder + "/QuestDatabase.asset") != null &&
            !EditorUtility.DisplayDialog(
                "Create Quest Data",
                "Quest data already exists. Every task and reward will be reset to the design list. Continue?",
                "Reset", "Cancel"))
        {
            return;
        }

        ItemData pudingRaw = LoadItem("Puding_Raw");
        ItemData sutlacRaw = LoadItem("Sutlac_Raw");
        ItemData pudingCooked = LoadItem("Puding_Cooked");
        ItemData sutlacCooked = LoadItem("Sutlac_Cooked");

        if (pudingRaw == null || sutlacRaw == null || pudingCooked == null || sutlacCooked == null)
            return;

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        // ---------------------------------------------------- Tutorial (level 0)
        QuestGroup tutorial = GetGroup("Quest_0_Tutorial", "kitchen1_tutorial", "Tutorial", true);
        tutorial.tasks = new List<QuestTask>
        {
            Zone("Unlock the oven", "unlock_oven_puding"),
            Zone("Unlock the stand", "unlock_counter_puding"),
            Task("Collect 10 desserts", QuestGoal.Collect, 10),
            Task("Bake 10 desserts", QuestGoal.Bake, 10),
            Task("Place 10 desserts on the stand", QuestGoal.PlaceOnCounter, 10),
            Task("Sell 10 desserts", QuestGoal.Sell, 10)
        };
        tutorial.levelLimitRewards = new List<LevelLimitReward>();

        // ---------------------------------------------------- 1 (A)
        QuestGroup a = GetGroup("Quest_1_A", "kitchen1_a", "A", false);
        a.tasks = new List<QuestTask>
        {
            Task("Sell 15 desserts", QuestGoal.Sell, 15),
            Task("Earn 200 money", QuestGoal.EarnMoney, 200),
            Task("Sell 30 desserts", QuestGoal.Sell, 30),
            Task("Earn 500 money", QuestGoal.EarnMoney, 500)
        };
        a.levelLimitRewards = new List<LevelLimitReward>
        {
            Limit(LevelLimitTarget.ProductPrice, pudingCooked, 10)
        };

        // ---------------------------------------------------- 2 (B)
        QuestGroup b = GetGroup("Quest_2_B", "kitchen1_b", "B", false);
        b.tasks = new List<QuestTask>
        {
            Task("Upgrade dessert prices 5 times", QuestGoal.BuyPriceUpgrades, 5),
            Task("Earn 600 money", QuestGoal.EarnMoney, 600),
            Task("Spend 1000 money", QuestGoal.SpendMoney, 1000),
            Task("Make 30 sales", QuestGoal.Sell, 30),
            // Design list: "upgrade prices 10 times". Only 9 upgrades fit under the level 10 limit,
            // so this asks for the level instead.
            Task("Raise the donut price to level 10", QuestGoal.ReachPriceLevel, 10, pudingCooked)
        };
        b.levelLimitRewards = new List<LevelLimitReward>
        {
            Limit(LevelLimitTarget.TipBox, null, 5),
            Limit(LevelLimitTarget.ProductPrice, pudingCooked, 20)
        };

        // ---------------------------------------------------- 3 (C)
        QuestGroup c = GetGroup("Quest_3_C", "kitchen1_c", "C", false);
        c.tasks = new List<QuestTask>
        {
            // Design list: "upgrade the tip box 5 times". Only 4 upgrades fit under the level 5 limit,
            // so this asks for the level instead.
            Task("Raise the tip box to level 5", QuestGoal.ReachTipLevel, 5),
            Task("Earn 2000 money", QuestGoal.EarnMoney, 2000),
            Task("Collect 40 desserts", QuestGoal.Collect, 40),
            Task("Make 50 sales", QuestGoal.Sell, 50),
            Task("Spend 5000 money", QuestGoal.SpendMoney, 5000),
            Task("Raise the donut price to level 20", QuestGoal.ReachPriceLevel, 20, pudingCooked)
        };
        c.levelLimitRewards = new List<LevelLimitReward>
        {
            Limit(LevelLimitTarget.ProductPrice, sutlacCooked, 15),
            Limit(LevelLimitTarget.TipBox, null, 10)
        };

        // ---------------------------------------------------- 4 (D)
        QuestGroup d = GetGroup("Quest_4_D", "kitchen1_d", "D", false);
        d.tasks = new List<QuestTask>
        {
            Task("Collect 20 croissants", QuestGoal.Collect, 20, sutlacRaw),
            Task("Raise the croissant price to level 5", QuestGoal.ReachPriceLevel, 5, sutlacCooked),
            Task("Earn 3000 money", QuestGoal.EarnMoney, 3000),
            Task("Sell 60 desserts", QuestGoal.Sell, 60),
            Task("Spend 7000 money", QuestGoal.SpendMoney, 7000),
            Task("Raise the tip box to level 10", QuestGoal.ReachTipLevel, 10),
            Task("Raise the croissant price to level 15", QuestGoal.ReachPriceLevel, 15, sutlacCooked)
        };
        d.levelLimitRewards = new List<LevelLimitReward>
        {
            Limit(LevelLimitTarget.ProductPrice, sutlacCooked, 20),
            Limit(LevelLimitTarget.ProductPrice, pudingCooked, 30),
            Limit(LevelLimitTarget.TipBox, null, 15),
            Limit(LevelLimitTarget.Cashier, null, 15)
        };

        // ---------------------------------------------------- 5 (E)
        QuestGroup e = GetGroup("Quest_5_E", "kitchen1_e", "E", false);
        e.tasks = new List<QuestTask>
        {
            Task("Raise the cashier speed to level 10", QuestGoal.ReachCashierLevel, 10),
            Task("Raise the croissant price to level 20", QuestGoal.ReachPriceLevel, 20, sutlacCooked),
            Task("Raise the donut price to level 30", QuestGoal.ReachPriceLevel, 30, pudingCooked),
            Task("Raise the tip box to level 15", QuestGoal.ReachTipLevel, 15),
            Task("Sell 100 desserts", QuestGoal.Sell, 100),
            Task("Earn 10000 money", QuestGoal.EarnMoney, 10000),
            Task("Raise the cashier speed to level 15", QuestGoal.ReachCashierLevel, 15),
            Zone("Unlock the next kitchen", "unlock_kitchen_2")
        };
        e.levelLimitRewards = new List<LevelLimitReward>();

        // ---------------------------------------------------- Database
        QuestDatabase database = GetOrCreate<QuestDatabase>("QuestDatabase");
        database.regionName = "Donut Kitchen";
        database.groups = new List<QuestGroup> { tutorial, a, b, c, d, e };

        foreach (Object asset in new Object[] { tutorial, a, b, c, d, e, database })
            EditorUtility.SetDirty(asset);

        AssetDatabase.SaveAssets();
        Selection.activeObject = database;
        EditorGUIUtility.PingObject(database);

        Debug.Log("[QuestDataSetup] Quest data is ready in " + Folder + " (tutorial + 5 groups).");
    }

    // ---------------------------------------------------------------- Helpers

    private static QuestTask Task(string description, QuestGoal goal, int target, ItemData item = null)
    {
        return new QuestTask { description = description, goal = goal, target = target, item = item };
    }

    private static QuestTask Zone(string description, string zoneId)
    {
        return new QuestTask { description = description, goal = QuestGoal.UnlockZone, zoneId = zoneId, target = 1 };
    }

    private static LevelLimitReward Limit(LevelLimitTarget target, ItemData product, int maxLevel)
    {
        return new LevelLimitReward { target = target, product = product, maxLevel = maxLevel };
    }

    private static QuestGroup GetGroup(string fileName, string id, string displayName, bool autoClaim)
    {
        QuestGroup group = GetOrCreate<QuestGroup>(fileName);
        group.id = id;
        group.displayName = displayName;
        group.autoClaim = autoClaim;
        return group;
    }

    private static T GetOrCreate<T>(string fileName) where T : ScriptableObject
    {
        string path = Folder + "/" + fileName + ".asset";
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);

        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }

        return asset;
    }

    private static ItemData LoadItem(string fileName)
    {
        ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemFolder + "/" + fileName + ".asset");

        if (item == null)
            Debug.LogError("[QuestDataSetup] Item not found: " + ItemFolder + "/" + fileName + ".asset");

        return item;
    }
}
