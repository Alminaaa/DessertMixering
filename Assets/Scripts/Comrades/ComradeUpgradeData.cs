using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ComradeUpgradeData", menuName = "Dessert Mixering/Comrade Upgrade Data")]
public class ComradeUpgradeData : ScriptableObject
{
    public enum UpgradeType
    {
        MixerAttackDamage, MixerAttackSpeed, MixerInventoryCapacity,
        CarrierMovementSpeed, CarrierInventoryCapacity
    }

    [Serializable]
    public class Level
    {
        [Min(1)] public int cost = 100;
        [Min(0.01f)] public float bonus = 1f;
    }

    [Serializable]
    public class Track
    {
        public UpgradeType type;
        public List<Level> levels = new List<Level>();
    }

    [Tooltip("Level 1 is the base stat. Each entry buys the next level and sets the total additive bonus.")]
    public List<Track> tracks = new List<Track>();

    public Track GetTrack(UpgradeType type)
    {
        if (tracks == null) return null;
        foreach (Track track in tracks)
            if (track != null && track.type == type) return track;
        return null;
    }

    public int GetMaxLevel(UpgradeType type)
    {
        return 1 + (GetTrack(type)?.levels?.Count ?? 0);
    }

    public Level GetNext(UpgradeType type, int currentLevel)
    {
        var levels = GetTrack(type)?.levels;
        int index = currentLevel - 1;
        return levels != null && index >= 0 && index < levels.Count ? levels[index] : null;
    }

    public float GetBonus(UpgradeType type, int level)
    {
        var levels = GetTrack(type)?.levels;
        if (level <= 1 || levels == null || levels.Count == 0) return 0f;
        var entry = levels[Mathf.Clamp(level - 2, 0, levels.Count - 1)];
        return entry != null ? Mathf.Max(0f, entry.bonus) : 0f;
    }

    // Starter balancing values; edit these in the Inspector later.
    [ContextMenu("Setup Starter Upgrade Data")]
    private void SetupStarterData()
    {
#if UNITY_EDITOR
        if (Application.isPlaying) return;
        UnityEditor.Undo.RecordObject(this, "Setup Comrade Upgrade Data");
#endif
        tracks = new List<Track>
        {
            MakeTrack(UpgradeType.MixerAttackDamage, new[]{100,200,400,800}, new[]{1f,2f,3f,4f}),
            MakeTrack(UpgradeType.MixerAttackSpeed, new[]{80,160,320,640}, new[]{0.5f,1f,1.5f,2f}),
            MakeTrack(UpgradeType.MixerInventoryCapacity, new[]{60,120,240,480}, new[]{2f,4f,6f,8f}),
            MakeTrack(UpgradeType.CarrierMovementSpeed, new[]{80,160,320,640}, new[]{0.5f,1f,1.5f,2f}),
            MakeTrack(UpgradeType.CarrierInventoryCapacity, new[]{60,120,240,480}, new[]{3f,6f,9f,12f})
        };
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
        UnityEditor.AssetDatabase.SaveAssets();
#endif
    }

    private static Track MakeTrack(UpgradeType type, int[] costs, float[] bonuses)
    {
        var track = new Track { type = type };
        for (int i = 0; i < costs.Length; i++)
            track.levels.Add(new Level { cost = costs[i], bonus = bonuses[i] });
        return track;
    }
}
