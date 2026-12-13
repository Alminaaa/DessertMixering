using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Counts everything quests need: desserts sold, money earned and spent,
/// desserts collected, baked and placed, upgrades bought.
/// The totals are saved. Quests remember the value when they start and
/// measure the difference, so "earn 200 money" means "from now on".
///
/// How things are counted:
/// - Money earned / spent: automatically, from every change of the money item.
/// - Upgrades: automatically, from the upgrade events of the stands, tip box and cashier.
/// - Sold, collected, baked, placed: the stands and the loot report them.
///
/// Put this on the SaveManager object (only one in the scene).
/// </summary>
public class GameStats : MonoBehaviour, ISaveable
{
    [Tooltip("The money item (Money). Its changes count as earned / spent.")]
    [SerializeField] private ItemData moneyItem;

    [Tooltip("Write every change to the Console (editor only).")]
    [SerializeField] private bool logChanges = true;

    public static GameStats Instance { get; private set; }

    /// <summary>A stat changed: key and its new total.</summary>
    public event Action<string, long> StatChanged;

    private readonly Dictionary<string, long> values = new Dictionary<string, long>();
    private PlayerInventory subscribedInventory;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Stats] There is more than one GameStats in the scene. This one is disabled.", this);
            enabled = false;
            return;
        }

        Instance = this;

        if (moneyItem == null)
            Debug.LogWarning("[Stats] Money Item is not set: money earned / spent will not be counted.", this);
    }

    private void Start()
    {
        SubscribeToInventory();
        SubscribeToUpgrades();
    }

    private void OnDestroy()
    {
        if (subscribedInventory != null)
            subscribedInventory.ItemChanged -= OnItemChanged;

        if (Instance == this)
            Instance = null;
    }

    // ---------------------------------------------------------------- Reading

    /// <summary>Current total of a stat (0 if it never happened).</summary>
    public long Get(string key)
    {
        return key != null && values.TryGetValue(key, out long value) ? value : 0;
    }

    /// <summary>Total for one item, e.g. Get(StatKeys.Sold, pudingCooked).</summary>
    public long Get(string stat, ItemData item)
    {
        return Get(StatKeys.ForItem(stat, item != null ? item.id : null));
    }

    // ---------------------------------------------------------------- Recording

    /// <summary>
    /// Adds to a stat (and to its per-item version when an item is given).
    /// Safe to call when there is no GameStats in the scene.
    /// </summary>
    public static void Record(string stat, int amount = 1, ItemData item = null)
    {
        if (Instance == null || amount <= 0 || string.IsNullOrEmpty(stat))
            return;

        Instance.Add(stat, amount);

        if (item != null && !string.IsNullOrEmpty(item.id))
            Instance.Add(StatKeys.ForItem(stat, item.id), amount);
    }

    private void Add(string key, long amount)
    {
        long newValue = Get(key) + amount;
        values[key] = newValue;

        SaveManager.MarkDirty();
        StatChanged?.Invoke(key, newValue);

#if UNITY_EDITOR
        // Per-item keys contain ':'; only totals are logged to keep the Console readable.
        if (logChanges && !key.Contains(":"))
            Debug.Log($"[Stats] {key} +{amount} = {newValue}", this);
#endif
    }

    // ---------------------------------------------------------------- Automatic sources

    private void SubscribeToInventory()
    {
        subscribedInventory = PlayerInventory.Instance;

        if (subscribedInventory != null)
            subscribedInventory.ItemChanged += OnItemChanged;
        else
            Debug.LogWarning("[Stats] No PlayerInventory found: money earned / spent will not be counted.", this);
    }

    private void OnItemChanged(ItemData item, int newCount, int delta)
    {
        // delta is 0 while loading a save: nothing was really earned or spent.
        if (item == null || item != moneyItem || delta == 0)
            return;

        if (delta > 0)
            Record(StatKeys.MoneyEarned, delta);
        else
            Record(StatKeys.MoneySpent, -delta);
    }

    private void SubscribeToUpgrades()
    {
        // Include inactive objects: a locked tip box or cashier can be opened later.
        foreach (StandUpgrade stand in FindObjectsByType<StandUpgrade>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            ItemData product = stand.ProductItem;
            stand.UpgradePurchased += (type, level) => Record(StatKeys.PriceUpgrades, 1, product);
        }

        foreach (TipBox tipBox in FindObjectsByType<TipBox>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            tipBox.UpgradePurchased += level => Record(StatKeys.TipUpgrades);

        foreach (CashierNPC cashier in FindObjectsByType<CashierNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            cashier.UpgradePurchased += level => Record(StatKeys.CashierUpgrades);
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        values.Clear();
    }

    public void WriteTo(SaveData data)
    {
        if (data.stats == null)
            data.stats = new List<SaveData.StatValue>();

        foreach (KeyValuePair<string, long> pair in values)
            data.stats.Add(new SaveData.StatValue { key = pair.Key, value = pair.Value });
    }

    public void LoadFrom(SaveData data)
    {
        values.Clear();

        if (data.stats == null)
            return;

        foreach (SaveData.StatValue saved in data.stats)
        {
            if (saved != null && !string.IsNullOrEmpty(saved.key))
                values[saved.key] = Math.Max(0, saved.value);
        }
    }

#if UNITY_EDITOR
    [ContextMenu("Print All Stats")]
    private void PrintAllStats()
    {
        if (values.Count == 0)
        {
            Debug.Log("[Stats] Nothing counted yet.", this);
            return;
        }

        List<string> keys = new List<string>(values.Keys);
        keys.Sort(string.CompareOrdinal);

        foreach (string key in keys)
            Debug.Log($"[Stats] {key} = {values[key]}", this);
    }
#endif
}
