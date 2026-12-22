
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bakes one type of dessert.
/// Supports both player and comrade transfers.
/// </summary>
public class OvenStand : MonoBehaviour, ISaveable
{
    [Header("Items")]
    [SerializeField] private ItemData rawItem;
    [SerializeField] private ItemData cookedItem;

    [Header("Baking")]
    [Min(0.1f)]
    public float bakeTimePerItem = 2f;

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

    [SerializeField] private Transform ovenPoint;
    [SerializeField] private Transform counterStart;

    [Header("Cooked Stack")]
    [Tooltip("How the cooked desserts are piled at Counter Start.")]
    [SerializeField] private StackGrid stackGrid = new StackGrid();

    private int maxVisibleStack => stackGrid.MaxVisible;

    [SerializeField] private int stackSortingOrder = 5;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("Bake UI")]
    [SerializeField] private GameObject bakeUIRoot;
    [SerializeField] private Image bakeFill;
    [SerializeField] private TMP_Text queueLabel;

    [Header("Sound")]
    [SerializeField] private AudioClip dropSFX;
    [SerializeField] private AudioClip pickupSFX;
    [SerializeField] private AudioClip bakedSFX;

    [Header("Save")]
    [SerializeField] private string saveId = "oven_puding";

    public string SaveId => saveId;

    // ------------------------------------------------ Public properties

    public ItemData RawItem => rawItem;

    public ItemData CookedItem => cookedItem;

    public bool IsAvailable =>
        isActiveAndEnabled &&
        rawItem != null &&
        cookedItem != null;

    public int QueuedCount { get; private set; }

    public int CookedCount { get; private set; }

    public float BakeProgress01 =>
        bakeTimePerItem > 0f
            ? Mathf.Clamp01(bakeTimer / bakeTimePerItem)
            : 0f;

    public Vector3 AccessPosition =>
        zone != null
            ? zone.transform.position
            : transform.position;

    private float bakeTimer;
    private float transferTimer;

    private int lastQueueShown = -1;

    private readonly List<SpriteRenderer> stackVisuals =
        new List<SpriteRenderer>();

    // ------------------------------------------------ Initialization

    private void Awake()
    {
        if (zone == null)
            zone = GetComponentInChildren<InteractionZone>();

        if (rawItem == null || cookedItem == null)
        {
            Debug.LogError(
                $"[Oven] {name}: Missing item references.",
                this);
        }

        if (zone == null)
        {
            Debug.LogError(
                $"[Oven] {name}: No InteractionZone found.",
                this);
        }
    }

    private void Start()
    {
        RefreshStackVisuals();
        RefreshUI();
    }

    private void Update()
    {
        UpdateBaking(Time.deltaTime);
        UpdateTransfer(Time.deltaTime);
        RefreshUI();
    }

    // ------------------------------------------------ Baking

    private void UpdateBaking(float dt)
    {
        if (QueuedCount <= 0)
        {
            bakeTimer = 0f;
            return;
        }

        bakeTimer += dt;

        if (bakeTimer < bakeTimePerItem)
            return;

        bakeTimer = 0f;

        QueuedCount--;
        CookedCount++;

        GameStats.Record(
            StatKeys.Baked,
            1,
            cookedItem);

        RefreshStackVisuals();

        SoundPlayer.PlayAt(
            bakedSFX,
            transform.position,
            1f,
            0.05f);

        SaveManager.MarkDirty();
    }

    // ------------------------------------------------ External transfer API

    /// <summary>
    /// Checks whether the oven accepts the given raw item.
    /// </summary>
    public bool AcceptsRawItem(ItemData item)
    {
        return IsAvailable &&
               item != null &&
               item == rawItem;
    }

    /// <summary>
    /// Adds raw desserts to the existing baking queue.
    /// The caller must remove the accepted amount
    /// from its own inventory.
    /// </summary>
    public int DepositRaw(
        ItemData item,
        int amount,
        Vector3 from)
    {
        if (!AcceptsRawItem(item) || amount <= 0)
            return 0;

        int accepted = Mathf.Min(
            amount,
            int.MaxValue - QueuedCount);

        if (accepted <= 0)
            return 0;

        QueuedCount += accepted;

        Vector3 destination =
            ovenPoint != null
                ? ovenPoint.position
                : transform.position;

        ItemFlyer.Spawn(
            itemVisualPrefab,
            rawItem,
            from,
            null,
            destination,
            flyDuration,
            flyArcHeight,
            flyingSortingOrder,
            0.6f);

        SoundPlayer.PlayAt(
            dropSFX,
            transform.position,
            1f,
            0.1f);

        RefreshUI();

        SaveManager.MarkDirty();

        return accepted;
    }

    /// <summary>
    /// Removes cooked desserts from the oven.
    /// Prepared for cooked-product carriers.
    /// </summary>
    public int WithdrawCooked(
        ItemData item,
        int amount,
        out Vector3 from)
    {
        from = GetStackPosition(
            Mathf.Max(
                0,
                Mathf.Min(CookedCount, maxVisibleStack) - 1));

        if (!IsAvailable ||
            item == null ||
            item != cookedItem ||
            amount <= 0)
        {
            return 0;
        }

        int withdrawn = Mathf.Min(
            amount,
            CookedCount);

        if (withdrawn <= 0)
            return 0;

        CookedCount -= withdrawn;

        RefreshStackVisuals();

        SaveManager.MarkDirty();

        return withdrawn;
    }

    // ------------------------------------------------ Player transfer

    private void UpdateTransfer(float dt)
    {
        if (transferTimer > 0f)
            transferTimer -= dt;

        if (zone == null ||
            !zone.IsPlayerInside ||
            transferTimer > 0f)
        {
            return;
        }

        PlayerInventory player = zone.Player;

        if (player == null)
            return;

        // First deposit raw desserts.
        if (player.Has(rawItem) &&
            player.TryRemove(rawItem, 1))
        {
            QueuedCount++;

            transferTimer = transferInterval;

            ItemFlyer.Spawn(
                itemVisualPrefab,
                rawItem,
                player.transform.position + Vector3.up * 0.5f,
                ovenPoint,
                Vector3.zero,
                flyDuration,
                flyArcHeight,
                flyingSortingOrder,
                0.6f);

            SoundPlayer.PlayAt(
                dropSFX,
                transform.position,
                1f,
                0.1f);

            SaveManager.MarkDirty();

            return;
        }

        // Then collect cooked desserts.
        if (CookedCount > 0 &&
            player.TryAdd(cookedItem, 1))
        {
            Vector3 from = GetStackPosition(
                Mathf.Min(CookedCount, maxVisibleStack) - 1);

            CookedCount--;

            transferTimer = transferInterval;

            RefreshStackVisuals();

            ItemFlyer.Spawn(
                itemVisualPrefab,
                cookedItem,
                from,
                player.transform,
                Vector3.up * 0.5f,
                flyDuration,
                flyArcHeight,
                flyingSortingOrder,
                0.6f);

            SoundPlayer.PlayAt(
                pickupSFX,
                transform.position,
                1f,
                0.1f);

            SaveManager.MarkDirty();
        }
    }

    // ------------------------------------------------ Visuals

    private Vector3 GetStackPosition(int index)
    {
        Vector3 start =
            counterStart != null
                ? counterStart.position
                : transform.position;

        return start + stackGrid.GetOffset(index);
    }

    private void RefreshStackVisuals()
    {
        if (itemVisualPrefab == null)
            return;

        int visible = Mathf.Min(
            CookedCount,
            maxVisibleStack);

        while (stackVisuals.Count < visible)
        {
            SpriteRenderer visual = Instantiate(
                itemVisualPrefab,
                transform);

            ItemFlyer.ApplyItemLook(
                visual,
                cookedItem);

            visual.sortingOrder = stackSortingOrder + stackGrid.GetSortingOffset(stackVisuals.Count);

            visual.transform.position =
                GetStackPosition(stackVisuals.Count);

            stackVisuals.Add(visual);
        }

        for (int i = 0; i < stackVisuals.Count; i++)
        {
            bool show = i < visible;

            if (stackVisuals[i].gameObject.activeSelf != show)
                stackVisuals[i].gameObject.SetActive(show);
        }

        stackGrid.UpdateOverflowLabel(CookedCount);
    }

    private void RefreshUI()
    {
        bool baking = QueuedCount > 0;

        if (bakeUIRoot != null &&
            bakeUIRoot.activeSelf != baking)
        {
            bakeUIRoot.SetActive(baking);
        }

        if (!baking)
            return;

        if (bakeFill != null)
            bakeFill.fillAmount = BakeProgress01;

        if (queueLabel != null &&
            lastQueueShown != QueuedCount)
        {
            lastQueueShown = QueuedCount;

            queueLabel.text =
                QueuedCount.ToString();
        }
    }

    // ------------------------------------------------ Save / Load

    public void OnNewGame()
    {
        QueuedCount = 0;
        CookedCount = 0;

        bakeTimer = 0f;
        transferTimer = 0f;

        lastQueueShown = -1;

        RefreshStackVisuals();
        RefreshUI();
    }

    public void WriteTo(SaveData data)
    {
        data.ovens.Add(new SaveData.OvenState
        {
            id = saveId,
            queued = QueuedCount,
            cooked = CookedCount,
            progress = bakeTimer,
            hasNormalizedProgress = true,
            normalizedProgress =
                QueuedCount > 0 ? BakeProgress01 : 0f
        });
    }

    public void LoadFrom(SaveData data)
    {
        OnNewGame();

        if (data.ovens == null)
            return;

        foreach (SaveData.OvenState state in data.ovens)
        {
            if (state == null || state.id != saveId)
                continue;

            QueuedCount = Mathf.Max(
                0,
                state.queued);

            CookedCount = Mathf.Max(
                0,
                state.cooked);

            bakeTimer = QueuedCount > 0
                ? (state.hasNormalizedProgress
                    ? Mathf.Clamp01(state.normalizedProgress) *
                        Mathf.Max(0.1f, bakeTimePerItem)
                    : Mathf.Clamp(
                        state.progress,
                        0f,
                        Mathf.Max(0.1f, bakeTimePerItem)))
                : 0f;

            break;
        }

        RefreshStackVisuals();
        RefreshUI();
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        if (ovenPoint != null)
        {
            Gizmos.DrawWireSphere(
                ovenPoint.position,
                0.15f);
        }

        for (int i = 0; i < maxVisibleStack; i++)
        {
            Gizmos.DrawWireSphere(
                GetStackPosition(i),
                0.08f);
        }
    }

#endif
}
