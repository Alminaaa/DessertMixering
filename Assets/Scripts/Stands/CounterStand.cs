using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Counter (sales) stand for one kind of cooked dessert.
///
/// While the player stands in the interaction zone, cooked desserts of this kind
/// fly from the player onto the counter, one by one. Customers take them later.
/// The sign above the counter shows the dessert icon and how many are left.
///
/// Put this on the root object of the counter stand.
/// </summary>
public class CounterStand : MonoBehaviour, ISaveable
{
    [Header("Item")]
    [Tooltip("What this counter sells, e.g. Puding_Cooked.")]
    [SerializeField] private ItemData dessertItem;

    [Header("Transfer")]
    [Tooltip("One dessert is dropped every this many seconds.")]
    [SerializeField, Min(0.02f)] private float transferInterval = 0.15f;

    [SerializeField, Min(0.05f)] private float flyDuration = 0.25f;
    [SerializeField, Min(0f)] private float flyArcHeight = 0.6f;

    [Header("References (zone auto-filled if empty)")]
    [SerializeField] private InteractionZone zone;

    [Tooltip("Small sprite prefab used for flying and stacked desserts (ItemVisual).")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;

    [Tooltip("Where the first dessert sits on the counter. The next ones go to the right.")]
    [SerializeField] private Transform stackStart;

    [Header("Stack")]
    [SerializeField] private Vector2 stackOffset = new Vector2(0.25f, 0f);

    [Tooltip("Only this many desserts are drawn. More are still counted.")]
    [SerializeField, Min(1)] private int maxVisibleStack = 10;

    [SerializeField] private int stackSortingOrder = 5;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("Sign UI")]
    [Tooltip("Shows the dessert icon (or its placeholder color).")]
    [SerializeField] private Image signIcon;

    [Tooltip("Shows how many desserts are on the counter.")]
    [SerializeField] private TMP_Text countLabel;

    [Header("Sound")]
    [SerializeField] private AudioClip dropSFX;

    [Header("Save")]
    [Tooltip("Unique name for the save file. Every counter needs a different one.")]
    [SerializeField] private string saveId = "counter_puding";

    public ItemData DessertItem => dessertItem;

    /// <summary>Desserts on the counter, ready for customers.</summary>
    public int StockCount { get; private set; }

    public bool HasStock => StockCount > 0;

    private float transferTimer;
    private int lastCountShown = -1;

    private readonly List<SpriteRenderer> stackVisuals = new List<SpriteRenderer>();

    private void Awake()
    {
        if (zone == null)
            zone = GetComponentInChildren<InteractionZone>();

        if (dessertItem == null)
            Debug.LogError($"[Counter] {name}: Dessert Item is not set.", this);

        if (zone == null)
            Debug.LogError($"[Counter] {name}: no InteractionZone found in children.", this);
    }

    private void Start()
    {
        SetupSignIcon();
        RefreshVisuals();
    }

    private void Update()
    {
        UpdateTransfer(Time.deltaTime);
    }

    // ---------------------------------------------------------------- Player drops desserts

    private void UpdateTransfer(float dt)
    {
        if (transferTimer > 0f)
            transferTimer -= dt;

        if (zone == null || !zone.IsPlayerInside || transferTimer > 0f)
            return;

        PlayerInventory player = zone.Player;
        if (player == null || !player.TryRemove(dessertItem, 1))
            return;

        transferTimer = transferInterval;

        // The dessert lands on the next free spot of the pile.
        Vector3 landing = GetStackPosition(Mathf.Min(StockCount, maxVisibleStack - 1));

        StockCount++;
        SaveManager.MarkDirty();
        GameStats.Record(StatKeys.PlacedOnCounter, 1, dessertItem);

        ItemFlyer.Spawn(itemVisualPrefab, dessertItem, player.transform.position + Vector3.up * 0.5f,
            null, landing, flyDuration, flyArcHeight, flyingSortingOrder, 1f, RefreshVisuals);

        SoundPlayer.Play(dropSFX, 1f, 0.1f);
        RefreshLabel();
    }

    // ---------------------------------------------------------------- Customers

    /// <summary>
    /// A customer takes one dessert. Returns false if the counter is empty.
    /// "from" is where the dessert was sitting (for the flying visual).
    /// </summary>
    public bool TryTakeOne(out Vector3 from)
    {
        from = GetStackPosition(Mathf.Min(StockCount, maxVisibleStack) - 1);

        if (StockCount <= 0)
            return false;

        StockCount--;
        SaveManager.MarkDirty();
        RefreshVisuals();
        return true;
    }

    // ---------------------------------------------------------------- Visuals

    private Vector3 GetStackPosition(int index)
    {
        Vector3 start = stackStart != null ? stackStart.position : transform.position;
        return start + (Vector3)(stackOffset * Mathf.Max(0, index));
    }

    private void RefreshVisuals()
    {
        RefreshStack();
        RefreshLabel();
    }

    private void RefreshStack()
    {
        if (itemVisualPrefab == null)
            return;

        int visible = Mathf.Min(StockCount, maxVisibleStack);

        // Create missing visuals once, then only switch them on and off.
        while (stackVisuals.Count < visible)
        {
            SpriteRenderer visual = Instantiate(itemVisualPrefab, transform);
            ItemFlyer.ApplyItemLook(visual, dessertItem);
            visual.sortingOrder = stackSortingOrder;
            visual.transform.position = GetStackPosition(stackVisuals.Count);
            stackVisuals.Add(visual);
        }

        for (int i = 0; i < stackVisuals.Count; i++)
        {
            bool show = i < visible;
            if (stackVisuals[i].gameObject.activeSelf != show)
                stackVisuals[i].gameObject.SetActive(show);
        }
    }

    private void RefreshLabel()
    {
        if (countLabel == null || lastCountShown == StockCount)
            return;

        lastCountShown = StockCount;
        countLabel.text = StockCount.ToString();
    }

    private void SetupSignIcon()
    {
        if (signIcon == null || dessertItem == null)
            return;

        if (dessertItem.icon != null)
        {
            signIcon.sprite = dessertItem.icon;
            signIcon.color = Color.white;
        }
        else
        {
            signIcon.color = dessertItem.placeholderColor;
        }
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        StockCount = 0;
    }

    public void WriteTo(SaveData data)
    {
        data.counters.Add(new SaveData.CounterState
        {
            id = saveId,
            stock = StockCount
        });
    }

    public void LoadFrom(SaveData data)
    {
        StockCount = 0;

        if (data.counters != null)
        {
            foreach (SaveData.CounterState state in data.counters)
            {
                if (state.id == saveId)
                {
                    StockCount = Mathf.Max(0, state.stock);
                    break;
                }
            }
        }

        lastCountShown = -1;
        RefreshVisuals();
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        for (int i = 0; i < maxVisibleStack; i++)
            Gizmos.DrawWireSphere(GetStackPosition(i), 0.08f);
    }
#endif
}
