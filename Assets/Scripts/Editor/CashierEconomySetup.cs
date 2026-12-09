#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class CashierEconomySetup
{
    [MenuItem("Tools/Economy/Setup Cashier Speed Data")]
    private static void Setup()
    {
        var data = Selection.activeObject as CashierUpgradeData;
        if (data == null || Application.isPlaying) return;
        if (!EditorUtility.DisplayDialog("Cashier Speed Economy", $"Replace levels in {data.name}?", "Apply", "Cancel")) return;
        int[] costs = {40,52,68,88,114,148,192,250,325,423,550,715,930,1209,1572,2044,2657,3454,4490,5837};
        float[] durations = {5f,4.9f,4.7f,4.51f,4.33f,4.16f,3.99f,3.83f,3.68f,3.53f,3.39f,3.25f,3.12f,3f,2.88f,2.76f,2.65f,2.54f,2.44f,2.34f};
        Undo.RecordObject(data, "Setup Cashier Speed Data");
        data.basePaymentDuration = 5.2f;
        data.speedLevels = new List<CashierUpgradeData.SpeedUpgradeLevel>();
        for (int i = 0; i < costs.Length; i++)
            data.speedLevels.Add(new CashierUpgradeData.SpeedUpgradeLevel { cost = costs[i], paymentDuration = durations[i] });
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }
}
#endif
