using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// All quest groups of a region, in order.
/// The first group is the tutorial (player level 0). Finishing a group raises the level by one.
///
/// Create: right click in the Project window > Create > Dessert Mixering > Quest Database.
/// </summary>
[CreateAssetMenu(fileName = "QuestDatabase", menuName = "Dessert Mixering/Quest Database")]
public class QuestDatabase : ScriptableObject
{
    [Tooltip("Region name shown at the top of the quest list.")]
    public string regionName = "Pudding Kitchen";

    [Tooltip("Groups in the order they are played. Element 0 = tutorial.")]
    public List<QuestGroup> groups = new List<QuestGroup>();

    public int GroupCount => groups != null ? groups.Count : 0;

    public QuestGroup GetGroup(int index)
    {
        return groups != null && index >= 0 && index < groups.Count ? groups[index] : null;
    }

    public int IndexOf(QuestGroup group)
    {
        return group != null && groups != null ? groups.IndexOf(group) : -1;
    }

    public int IndexOfId(string groupId)
    {
        if (groups == null || string.IsNullOrEmpty(groupId))
            return -1;

        for (int i = 0; i < groups.Count; i++)
        {
            if (groups[i] != null && groups[i].id == groupId)
                return i;
        }

        return -1;
    }
}
