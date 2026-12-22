using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Shared raw dessert storage: comrades deposit, the player collects.</summary>
public class ComradeStorage : MonoBehaviour, ISaveable
{
    [Header("Storage")]
    [SerializeField, Min(1)] private int capacity = 100;
    [SerializeField] private List<ItemData> acceptedItems = new List<ItemData>();
    [SerializeField] private Transform accessPoint;
    [Header("Player Pickup")]
    [Tooltip("Existing interaction zone. Standing here now collects stored items instead of depositing player items.")]
    [SerializeField] private InteractionZone depositZone;
    [SerializeField, Min(0.02f)] private float transferInterval = 0.15f;
    [Header("Optional UI")]
    [SerializeField] private TMP_Text countLabel;
    [Header("Save")]
    [SerializeField] private string saveId = "storage_01";

    private ComradeInventory inventory;
    private float transferTimer;
    private ComradeInventory Inventory
    {
        get
        {
            if (inventory == null) inventory = new ComradeInventory(capacity);
            return inventory;
        }
    }
    public int Capacity => Inventory.Capacity;
    public int UsedSpace => Inventory.UsedSpace;
    public int FreeSpace => Inventory.FreeSpace;
    public Vector3 AccessPosition => accessPoint != null ? accessPoint.position : transform.position;
    public bool IsAvailable => isActiveAndEnabled && (SaveManager.Instance == null || SaveManager.Instance.IsLoaded);
    public int GetCount(ItemData item) => Inventory.GetCount(item);
    public bool Accepts(ItemData item) => item != null && item.takesInventorySpace && acceptedItems.Contains(item);

    private void Start() { RefreshUI(); }

    public int Deposit(ItemData item, int requested)
    {
        if (!IsAvailable || !Accepts(item)) return 0;
        int amount = Inventory.Add(item, requested);
        if (amount > 0) Changed();
        return amount;
    }

    public int Withdraw(ItemData item, int requested)
    {
        if (!IsAvailable) return 0;
        int amount = Inventory.Remove(item, requested);
        if (amount > 0) Changed();
        return amount;
    }

    private void Update()
    {
        if (!IsAvailable || depositZone == null ||
            !depositZone.isActiveAndEnabled || !depositZone.IsPlayerInside)
        {
            transferTimer = 0f;
            return;
        }

        if (Time.timeScale <= 0f) return;

        transferTimer -= Time.deltaTime;
        if (transferTimer > 0f) return;

        PlayerInventory player = depositZone.Player;
        if (player == null || player.FreeSpace <= 0 || UsedSpace <= 0)
            return;

        // Choose an item before changing the dictionary.
        ItemData itemToCollect = null;
        foreach (var pair in Inventory.Items)
        {
            if (pair.Key == null || pair.Value <= 0 ||
                !player.CanAdd(pair.Key, 1))
                continue;

            itemToCollect = pair.Key;
            break;
        }

        if (itemToCollect == null) return;

        // Remove first, then add to the player. Restore on failure,
        // including stock restored from a save above the storage capacity.
        int amount = Inventory.Remove(itemToCollect, 1);
        if (amount <= 0) return;

        if (!player.TryAdd(itemToCollect, amount))
        {
            Inventory.Restore(itemToCollect, amount);
            transferTimer = transferInterval;
            return;
        }

        Changed();
        transferTimer = transferInterval;
    }

    private void Changed()
    {
        SaveManager.MarkDirty();
        RefreshUI();
    }
    private void RefreshUI()
    {
        if (countLabel != null) countLabel.text = $"{UsedSpace}/{Capacity}";
    }
    public void OnNewGame()
    {
        Inventory.Clear();
        transferTimer = 0f;
        RefreshUI();
    }
    public void WriteTo(SaveData data)
    {
        if (string.IsNullOrWhiteSpace(saveId)) return;
        if (data.storages == null) data.storages = new List<SaveData.StorageState>();
        var state = new SaveData.StorageState { id = saveId };
        foreach (var pair in Inventory.Items)
            if (pair.Key != null && pair.Value > 0)
                state.items.Add(new SaveData.ItemCount { id = pair.Key.id, count = pair.Value });
        data.storages.Add(state);
    }
    public void LoadFrom(SaveData data)
    {
        OnNewGame();
        var database = SaveManager.Instance != null ? SaveManager.Instance.Items : null;
        if (database == null || data.storages == null) return;
        foreach (var state in data.storages)
        {
            if (state == null || state.id != saveId || state.items == null) continue;
            foreach (var entry in state.items)
            {
                if (entry == null || entry.count <= 0) continue;
                ItemData item = database.Find(entry.id);
                if (item != null) Inventory.Restore(item, entry.count);
                else Debug.LogWarning($"[Storage] Unknown saved item: {entry.id}", this);
            }
            break;
        }
        RefreshUI();
    }
}
