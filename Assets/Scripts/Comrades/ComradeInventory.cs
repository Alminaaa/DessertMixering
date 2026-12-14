using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared inventory logic. Each owner has its own instance.</summary>
public sealed class ComradeInventory
{
    private readonly Dictionary<ItemData, int> items = new Dictionary<ItemData, int>();
    public IReadOnlyDictionary<ItemData, int> Items => items;
    public int Capacity { get; private set; }
    public int UsedSpace { get; private set; }
    public int FreeSpace => Mathf.Max(0, Capacity - UsedSpace);
    public bool IsFull => FreeSpace == 0;

    public ComradeInventory(int capacity) { SetCapacity(capacity); }
    public void SetCapacity(int capacity) { Capacity = Mathf.Max(1, capacity); }
    public int GetCount(ItemData item) => item != null && items.TryGetValue(item, out int count) ? count : 0;

    public int Add(ItemData item, int requested)
    {
        if (item == null || !item.takesInventorySpace || requested <= 0) return 0;
        int amount = Mathf.Min(requested, FreeSpace);
        if (amount <= 0) return 0;
        items[item] = GetCount(item) + amount;
        UsedSpace += amount;
        return amount;
    }

    public int Remove(ItemData item, int requested)
    {
        if (item == null || requested <= 0) return 0;
        int amount = Mathf.Min(requested, GetCount(item));
        if (amount <= 0) return 0;
        int remaining = GetCount(item) - amount;
        if (remaining == 0) items.Remove(item);
        else items[item] = remaining;
        UsedSpace -= amount;
        return amount;
    }

    public void Clear() { items.Clear(); UsedSpace = 0; }

    // Restore existing stock even if capacity was reduced after saving.
    public void Restore(ItemData item, int amount)
    {
        if (item == null || !item.takesInventorySpace || amount <= 0) return;
        items[item] = GetCount(item) + amount;
        UsedSpace += amount;
    }
}
