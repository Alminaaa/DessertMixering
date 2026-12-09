
#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Populates existing stand upgrade assets using
/// the official economy design table.
/// Editor only. Not included in the mobile build.
/// </summary>
public static class EconomyDataSetup
{
    // ------------------------------------------------ Puding

    private static readonly int[] PudingCosts =
    {
        15, 18, 21, 25, 29,
        34, 40, 47, 55, 64,
        75, 88, 103, 121, 142,
        166, 194, 227, 266, 311,
        364, 426, 498, 583, 682,
        798, 934, 1093, 1279, 1496
    };

    private static readonly int[] PudingPrices =
    {
        10, 11, 12, 13, 14,
        15, 16, 17, 19, 21,
        23, 25, 27, 29, 32,
        35, 38, 41, 45, 49,
        53, 58, 63, 69, 75,
        82, 89, 97, 106, 116
    };

    // ------------------------------------------------ Sutlac

    private static readonly int[] SutlacCosts =
    {
        25, 29, 34, 40, 47,
        55, 64, 75, 88, 103,
        121, 142, 166, 194, 227,
        266, 311, 364, 426, 498,
        583, 682, 798, 934, 1093,
        1279, 1496, 1750, 2048, 2396
    };

    private static readonly int[] SutlacPrices =
    {
        15, 16, 17, 19, 21,
        23, 25, 27, 29, 32,
        35, 38, 41, 45, 49,
        53, 58, 63, 69, 75,
        82, 89, 97, 106, 116,
        126, 137, 149, 162, 177
    };

    // ------------------------------------------------ Menu commands

    [MenuItem("Tools/Economy/Setup Puding Data")]
    private static void SetupPudingData()
    {
        PopulateSelectedAsset(
            "Puding",
            PudingCosts,
            PudingPrices);
    }

    [MenuItem("Tools/Economy/Setup Sutlac Data")]
    private static void SetupSutlacData()
    {
        PopulateSelectedAsset(
            "Sutlac",
            SutlacCosts,
            SutlacPrices);
    }

    // ------------------------------------------------ Validation

    [MenuItem("Tools/Economy/Setup Puding Data", true)]
    [MenuItem("Tools/Economy/Setup Sutlac Data", true)]
    private static bool ValidateSelection()
    {
        return Selection.activeObject is StandUpgradeData;
    }

    // ------------------------------------------------ Data population

    private static void PopulateSelectedAsset(
        string productName,
        int[] costs,
        int[] prices)
    {
        StandUpgradeData data =
            Selection.activeObject as StandUpgradeData;

        if (data == null)
        {
            Debug.LogError(
                "[EconomyDataSetup] Select a StandUpgradeData asset.");

            return;
        }

        if (costs.Length != prices.Length)
        {
            Debug.LogError(
                "[EconomyDataSetup] Invalid economy table.");

            return;
        }

        if (Application.isPlaying)
        {
            Debug.LogWarning(
                "[EconomyDataSetup] Exit Play Mode first.");

            return;
        }

        bool confirmed = EditorUtility.DisplayDialog(
            "Economy Data Setup",
            $"Selected asset: {data.name}\n\n" +
            $"Apply {productName} economy data?\n" +
            $"This replaces the existing price levels " +
            $"with {costs.Length} new levels.",
            "Apply",
            "Cancel");

        if (!confirmed)
            return;

        Undo.RecordObject(
            data,
            $"Setup {productName} Economy Data");

        data.priceLevels =
            new List<StandUpgradeData.PriceUpgradeLevel>();

        for (int i = 0; i < costs.Length; i++)
        {
            data.priceLevels.Add(
                new StandUpgradeData.PriceUpgradeLevel
                {
                    cost = costs[i],
                    sellPrice = prices[i]
                });
        }

        EditorUtility.SetDirty(data);

        AssetDatabase.SaveAssets();

        Debug.Log(
            $"[EconomyDataSetup] {data.name} updated.\n" +
            $"Product: {productName}\n" +
            $"Total levels: {data.priceLevels.Count}\n" +
            $"First upgrade cost: {costs[0]}\n" +
            $"Final selling price: {prices[prices.Length - 1]}",
            data);
    }
}

#endif
