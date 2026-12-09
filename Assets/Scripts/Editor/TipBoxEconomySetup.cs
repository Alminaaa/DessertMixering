#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class TipBoxEconomySetup
{
    [MenuItem("Tools/Economy/Setup Tip Box Data")]
    private static void Setup()
    {
        var data = Selection.activeObject as TipBoxData;
        if (data == null || Application.isPlaying) return;
        if (!EditorUtility.DisplayDialog("Tip Box Economy", $"Replace levels in {data.name}?", "Apply", "Cancel")) return;
        int[] costs = {60,70,82,96,112,131,153,179,209,245,287,336,393,460,538};
        int[] tips = {5,6,7,8,9,11,13,15,18,21,25,30,35,41,48};
        Undo.RecordObject(data, "Setup Tip Box Data");
        data.baseTipAmount = 4;
        data.tipLevels = new List<TipBoxData.TipUpgradeLevel>();
        for (int i = 0; i < costs.Length; i++)
            data.tipLevels.Add(new TipBoxData.TipUpgradeLevel { cost = costs[i], tipAmount = tips[i] });
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }
}
#endif
