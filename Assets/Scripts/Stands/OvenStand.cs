
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oven stand: bakes one kind of dessert.
///
/// While the player stands in the interaction zone:
/// 1. Raw desserts fly from the player into the oven.
/// 2. When the player has none left, cooked desserts
///    fly from the counter to the player.
///
/// The oven bakes one dessert at a time.
/// Cooked desserts pile up on the counter with no limit.
///
/// Put this on the root object of the oven stand.
/// </summary>
public class OvenStand : MonoBehaviour, ISaveable
{
    [Header("Items")]
    [Tooltip("What this oven accepts, e.g. Puding_Raw.")]
    [SerializeField] private ItemData rawItem;

    [Tooltip("What this oven makes, e.g. Puding_Cooked.")]
    [SerializeField] private ItemData cookedItem;

    [Header("Baking")]
    [Tooltip("Seconds to bake ONE dessert.")]
    [Min(0.1f)]
    public float bakeTimePerItem = 2f;

    [Header("Transfer")]
    [Tooltip("One dessert moves every this many seconds (in or out).")]
    [SerializeField, Min(0.02f)]
    private float transferInterval = 0.15f;

    [SerializeField, Min(0.05f)]
    private float flyDuration = 0.25f;

    [SerializeField, Min(0f)]
    private float flyArcHeight = 0.6f;

    [Header("References (zone auto-filled if empty)")]
    [SerializeField] private InteractionZone zone;

    [Tooltip("Small sprite prefab used for flying and stacked desserts.")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;

    [Tooltip("Where raw desserts fly into.")]
    [SerializeField] private Transform ovenPoint;

    [Tooltip("Where the first cooked dessert sits.")]
    [SerializeField] private Transform counterStart;

    [Header("Cooked Stack")]
    [SerializeField]
    private Vector2 stackOffset = new Vector2(0.25f, 0f);

    [Tooltip("Only this many cooked desserts are drawn.")]
    [SerializeField, Min(1)]
    private int maxVisibleStack = 10;

    [SerializeField] private int stackSortingOrder = 5;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("Bake UI")]
    [Tooltip("Shown only while something is baking.")]
    [SerializeField] private GameObject bakeUIRoot;

    [Tooltip("Image with Image Type = Filled.")]
    [SerializeField] private Image bakeFill;

    [Tooltip("Shows how many desserts are in the oven.")]
    [SerializeField] private TMP_Text queueLabel;

    [Header("Sound")]
    [SerializeField] private AudioClip dropSFX;
    [SerializeField] private AudioClip pickupSFX;
    [SerializeField] private AudioClip bakedSFX;

    [Header("Save")]
    [Tooltip("Unique name for the save file.")]
    [SerializeField] private string saveId = "oven_puding";

    public string SaveId => saveId;

    public int QueuedCount { get; private set; }

    public int CookedCount { get; private set; }

    public float BakeProgress01 =>
        bakeTimePerItem > 0f
            ? Mathf.Clamp01(bakeTimer / bakeTimePerItem)
            : 0f;

    /// <summary>
    /// Original baking duration, captured before upgrades.
    /// Safe to access before Awake on inactive stands.
    /// </summary>
    public float BaseBakeTime
    {
        get
        {
            CacheBaseBakeTime();
            return baseBakeTime;
        }
    }

    private float baseBakeTime;
    private bool baseBakeTimeCached;

    private float bakeTimer;
    private float transferTimer;
    private int lastQueueShown = -1;

    private readonly List<SpriteRenderer> stackVisuals =
        new List<SpriteRenderer>();

    private void Awake()
    {
        CacheBaseBakeTime();

        if (zone == null)
            zone = GetComponentInChildren<InteractionZone>();

        if (rawItem == null || cookedItem == null)
        {
            Debug.LogError(
                $"[Oven] {name}: Raw Item and Cooked Item must both be set.",
                this);
        }

        if (zone == null)
        {
            Debug.LogError(
                $"[Oven] {name}: no InteractionZone found in children.",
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

    // ------------------------------------------------ Upgrades

    /// <summary>
    /// Captures the original baking duration only once.
    /// </summary>
    private void CacheBaseBakeTime()
    {
        if (baseBakeTimeCached)
            return;

        baseBakeTime = Mathf.Max(0.1f, bakeTimePerItem);
        baseBakeTimeCached = true;
    }

    /// <summary>
    /// Changes the baking duration while preserving
    /// the current dessert's normalized progress.
    /// </summary>
    public void SetBakeTime(float newBakeTime)
    {
        CacheBaseBakeTime();

        float previousProgress = BakeProgress01;

        bakeTimePerItem = Mathf.Max(0.1f, newBakeTime);

        bakeTimer = QueuedCount > 0
            ? previousProgress * bakeTimePerItem
            : 0f;

        RefreshUI();

        SaveManager.MarkDirty();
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

        RefreshStackVisuals();

        SoundPlayer.Play(bakedSFX, 1f, 0.05f);

        SaveManager.MarkDirty();
    }

    // ------------------------------------------------ Player transfer

    private void UpdateTransfer(float dt)
    {
        if (transferTimer > 0f)
            transferTimer -= dt;

        if (zone == null ||
            !zone.IsPlayerInside ||
            transferTimer > 0f)
            return;

        PlayerInventory player = zone.Player;

        if (player == null)
            return;

        // 1. Drop raw desserts first.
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

            SoundPlayer.Play(dropSFX, 1f, 0.1f);

            SaveManager.MarkDirty();

            return;
        }

        // 2. Pick up cooked desserts while there is space.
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

            SoundPlayer.Play(pickupSFX, 1f, 0.1f);

            SaveManager.MarkDirty();
        }
    }

    // ------------------------------------------------ Visuals

    private Vector3 GetStackPosition(int index)
    {
        Vector3 start = counterStart != null
            ? counterStart.position
            : transform.position;

        return start +
               (Vector3)(stackOffset * Mathf.Max(0, index));
    }

    private void RefreshStackVisuals()
    {
        if (itemVisualPrefab == null)
            return;

        int visible = Mathf.Min(
            CookedCount, maxVisibleStack);

        while (stackVisuals.Count < visible)
        {
            SpriteRenderer visual = Instantiate(
                itemVisualPrefab, transform);

            ItemFlyer.ApplyItemLook(visual, cookedItem);

            visual.sortingOrder = stackSortingOrder;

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
            queueLabel.text = QueuedCount.ToString();
        }
    }

    // ------------------------------------------------ Save / Load

    public void OnNewGame()
    {
        CacheBaseBakeTime();

        QueuedCount = 0;
        CookedCount = 0;

        bakeTimer = 0f;
        transferTimer = 0f;
        lastQueueShown = -1;

        // Do not reset bakeTimePerItem here.
        // StandUpgrade owns the applied upgrade duration.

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

            // Retained for compatibility.
            progress = bakeTimer,

            // New duration-independent progress.
            hasNormalizedProgress = true,
            normalizedProgress = QueuedCount > 0
                ? BakeProgress01
                : 0f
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

            QueuedCount = Mathf.Max(0, state.queued);
            CookedCount = Mathf.Max(0, state.cooked);

            float progress01;

            if (state.hasNormalizedProgress)
            {
                // Version 2 save.
                progress01 = Mathf.Clamp01(
                    state.normalizedProgress);
            }
            else
            {
                // Legacy save: progress was stored in seconds.
                progress01 = Mathf.Clamp01(
                    state.progress / BaseBakeTime);
            }

            bakeTimer = QueuedCount > 0
                ? progress01 * bakeTimePerItem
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
            Gizmos.DrawWireSphere(
                ovenPoint.position, 0.15f);

        for (int i = 0; i < maxVisibleStack; i++)
        {
            Gizmos.DrawWireSphere(
                GetStackPosition(i), 0.08f);
        }
    }
#endif
}
