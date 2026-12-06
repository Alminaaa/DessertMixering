using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// A list of every ItemData in the game. The save system uses it to turn
/// saved ids ("puding_raw") back into items.
///
/// Create one with: Project window > right click > Create > Game > Item Database
/// Fill it with: right click the component header > Find All Items In Project
/// </summary>
[CreateAssetMenu(fileName = "ItemDatabase", menuName = "Game/Item Database")]
public class ItemDatabase : ScriptableObject
{
    [SerializeField] private List<ItemData> items = new List<ItemData>();

    public IReadOnlyList<ItemData> Items => items;

    private Dictionary<string, ItemData> lookup;

    private void OnEnable()
    {
        lookup = null;
    }

    /// <summary>Returns the item with this id, or null if it does not exist.</summary>
    public ItemData Find(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;

        if (lookup == null)
            BuildLookup();

        return lookup.TryGetValue(id, out ItemData item) ? item : null;
    }

    private void BuildLookup()
    {
        lookup = new Dictionary<string, ItemData>();

        foreach (ItemData item in items)
        {
            if (item == null || string.IsNullOrEmpty(item.id))
                continue;

            if (lookup.ContainsKey(item.id))
            {
                Debug.LogError($"[ItemDatabase] Two items use the id '{item.id}'. Every id must be unique.", this);
                continue;
            }

            lookup.Add(item.id, item);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        lookup = null;
    }

    [ContextMenu("Find All Items In Project")]
    private void FindAllItemsInProject()
    {
        items.Clear();

        foreach (string guid in AssetDatabase.FindAssets("t:ItemData"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (item != null)
                items.Add(item);
        }

        items.Sort((a, b) => string.CompareOrdinal(a.id, b.id));

        lookup = null;
        BuildLookup();

        EditorUtility.SetDirty(this);
        Debug.Log($"[ItemDatabase] Found {items.Count} items. Use File > Save Project to keep the list.", this);
    }
#endif
}
