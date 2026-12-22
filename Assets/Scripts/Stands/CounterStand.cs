
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sales counter for one type of cooked dessert.
/// Supports both player and comrade deliveries.
/// </summary>
public class CounterStand : MonoBehaviour, ISaveable
{
    [Header("Item")]
    [SerializeField] private ItemData dessertItem;

    [Header("Transfer")]
    [SerializeField, Min(0.02f)]
    private float transferInterval = 0.15f;

    [SerializeField, Min(0.05f)]
    private float flyDuration = 0.25f;

    [SerializeField, Min(0f)]
    private float flyArcHeight = 0.6f;

    [Header("References (zone auto-filled if empty)")]
    [SerializeField] private InteractionZone zone;

    [SerializeField]
    private SpriteRenderer itemVisualPrefab;

    [SerializeField] private Transform stackStart;

    [Header("Stack")]
    [Tooltip("How the desserts are piled at Stack Start.")]
    [SerializeField] private StackGrid stackGrid = new StackGrid();

    private int maxVisibleStack => stackGrid.MaxVisible;

    [SerializeField] private int stackSortingOrder = 5;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("Sign UI")]
    [SerializeField] private Image signIcon;
    [SerializeField] private TMP_Text countLabel;

    [Header("Sound")]
    [SerializeField] private AudioClip dropSFX;

    [Header("Save")]
    [SerializeField]
    private string saveId = "counter_puding";

    // ------------------------------------------------ Public properties

    public string SaveId => saveId;

    public ItemData DessertItem => dessertItem;

    public int StockCount { get; private set; }

    public bool HasStock => StockCount > 0;

    public bool IsAvailable =>
        isActiveAndEnabled &&
        dessertItem != null;

    public Vector3 AccessPosition =>
        zone != null
            ? zone.transform.position
            : transform.position;

    private float transferTimer;

    private int lastCountShown = -1;

    private readonly List<SpriteRenderer> stackVisuals =
        new List<SpriteRenderer>();

    // ------------------------------------------------ Initialization

    private void Awake()
    {
        if (zone == null)
            zone = GetComponentInChildren<InteractionZone>();

        if (dessertItem == null)
        {
            Debug.LogError(
                $"[Counter] {name}: Dessert Item is not set.",
                this);
        }

        if (zone == null)
        {
            Debug.LogError(
                $"[Counter] {name}: Missing InteractionZone.",
                this);
        }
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

    // ------------------------------------------------ External transfer API

    public bool AcceptsCookedItem(ItemData item)
    {
        return IsAvailable &&
               item != null &&
               item == dessertItem;
    }

    /// <summary>
    /// Adds cooked desserts to the sales counter.
    /// Returns the amount actually accepted.
    /// </summary>
    public int DepositCooked(
        ItemData item,
        int amount,
        Vector3 from)
    {
        if (!AcceptsCookedItem(item) ||
            amount <= 0)
        {
            return 0;
        }

        int accepted = Mathf.Min(
            amount,
            int.MaxValue - StockCount);

        if (accepted <= 0)
            return 0;

        Vector3 landing = GetStackPosition(
            Mathf.Min(
                StockCount,
                maxVisibleStack - 1));

        StockCount += accepted;

        SaveManager.MarkDirty();

        GameStats.Record(
            StatKeys.PlacedOnCounter,
            accepted,
            dessertItem);

        if (itemVisualPrefab != null)
        {
            ItemFlyer.Spawn(
                itemVisualPrefab,
                dessertItem,
                from,
                null,
                landing,
                flyDuration,
                flyArcHeight,
                flyingSortingOrder,
                1f,
                RefreshVisuals);
        }
        else
        {
            RefreshVisuals();
        }

        SoundPlayer.PlayAt(
            dropSFX,
            transform.position,
            1f,
            0.1f);

        RefreshLabel();

        return accepted;
    }

    // ------------------------------------------------ Player transfer

    private void UpdateTransfer(float dt)
    {
        if (transferTimer > 0f)
            transferTimer -= dt;

        if (zone == null ||
            !zone.IsPlayerInside ||
            transferTimer > 0f ||
            !IsAvailable)
        {
            return;
        }

        PlayerInventory player = zone.Player;

        if (player == null ||
            StockCount == int.MaxValue ||
            !player.TryRemove(dessertItem, 1))
        {
            return;
        }

        int accepted = DepositCooked(
            dessertItem,
            1,
            player.transform.position +
                Vector3.up * 0.5f);

        // Restore the item if the deposit fails.
        if (accepted <= 0)
        {
            player.TryAdd(dessertItem, 1);
            return;
        }

        transferTimer = transferInterval;
    }

    // ------------------------------------------------ Customers

    public bool TryTakeOne(out Vector3 from)
    {
        from = GetStackPosition(
            Mathf.Min(
                StockCount,
                maxVisibleStack) - 1);

        if (StockCount <= 0)
            return false;

        StockCount--;

        SaveManager.MarkDirty();

        RefreshVisuals();

        return true;
    }

    // ------------------------------------------------ Visuals

    private Vector3 GetStackPosition(int index)
    {
        Vector3 start =
            stackStart != null
                ? stackStart.position
                : transform.position;

        return start + stackGrid.GetOffset(index);
    }

    private void RefreshVisuals()
    {
        if (this == null)
            return;

        RefreshStack();
        RefreshLabel();
    }

    private void RefreshStack()
    {
        if (itemVisualPrefab == null)
            return;

        int visible = Mathf.Min(
            StockCount,
            maxVisibleStack);

        while (stackVisuals.Count < visible)
        {
            SpriteRenderer visual = Instantiate(
                itemVisualPrefab,
                transform);

            ItemFlyer.ApplyItemLook(
                visual,
                dessertItem);

            visual.sortingOrder =
                stackSortingOrder + stackGrid.GetSortingOffset(stackVisuals.Count);

            visual.transform.position =
                GetStackPosition(stackVisuals.Count);

            stackVisuals.Add(visual);
        }

        for (int i = 0; i < stackVisuals.Count; i++)
        {
            bool show = i < visible;

            if (stackVisuals[i].gameObject.activeSelf != show)
            {
                stackVisuals[i].gameObject.SetActive(show);
            }
        }

        stackGrid.UpdateOverflowLabel(StockCount);
    }

    private void RefreshLabel()
    {
        if (countLabel == null ||
            lastCountShown == StockCount)
        {
            return;
        }

        lastCountShown = StockCount;

        countLabel.text =
            StockCount.ToString();
    }

    private void SetupSignIcon()
    {
        if (signIcon == null ||
            dessertItem == null)
        {
            return;
        }

        if (dessertItem.icon != null)
        {
            signIcon.sprite = dessertItem.icon;
            signIcon.color = Color.white;
        }
        else
        {
            signIcon.color =
                dessertItem.placeholderColor;
        }
    }

    // ------------------------------------------------ Save / Load

    public void OnNewGame()
    {
        StockCount = 0;

        transferTimer = 0f;
        lastCountShown = -1;

        RefreshVisuals();
    }

    public void WriteTo(SaveData data)
    {
        data.counters.Add(
            new SaveData.CounterState
            {
                id = saveId,
                stock = StockCount
            });
    }

    public void LoadFrom(SaveData data)
    {
        StockCount = 0;

        transferTimer = 0f;

        if (data.counters != null)
        {
            foreach (SaveData.CounterState state
                     in data.counters)
            {
                if (state == null ||
                    state.id != saveId)
                {
                    continue;
                }

                StockCount = Mathf.Max(
                    0,
                    state.stock);

                break;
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
        {
            Gizmos.DrawWireSphere(
                GetStackPosition(i),
                0.08f);
        }
    }

#endif
}
