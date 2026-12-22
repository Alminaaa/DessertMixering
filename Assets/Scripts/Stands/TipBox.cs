using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tip box at the cash desk: every sale adds a tip on top of the dessert price.
/// The tip grows with upgrades. Levels follow the design table: it starts at level 1 (row 1).
/// </summary>
public class TipBox : MonoBehaviour, ISaveable
{
    [Header("Tip Box Data")]
    [SerializeField] private TipBoxData data;
    [SerializeField] private ItemData moneyItem;

    [Header("Progression")]
    [Tooltip("Highest level the tip box can ever reach in this kitchen.")]
    [SerializeField, Min(1)] private int kitchenLevelLimit = 15;

    [Tooltip("Highest level the player may reach right now. Quests raise it.")]
    [SerializeField, Min(1)] private int unlockedTipLevelLimit = 5;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;

    [Header("Collected Tips")]
    [Tooltip("Most money the box can hold. 0 = no limit.")]
    [SerializeField, Min(0)] private int maxStoredTips = 0;

    [Tooltip("Where flying tip coins land. Empty = this object.")]
    [SerializeField] private Transform coinTarget;

    [Tooltip("Optional text above the box that shows the waiting tips.")]
    [SerializeField] private TMPro.TMP_Text storedLabel;

    [Header("Save")]
    [SerializeField] private string saveId = "tip_box_01";

    /// <summary>The level the tip box starts at (row 1 of the table).</summary>
    public const int StartLevel = 1;

    public TipBoxData Data => data;
    public ItemData MoneyItem => moneyItem;
    public int TipLevel { get; private set; } = StartLevel;

    /// <summary>Tips waiting in the box.</summary>
    public int StoredTips { get; private set; }

    /// <summary>World position where flying tip coins land.</summary>
    public Vector3 CoinTarget => coinTarget != null ? coinTarget.position : transform.position;

    public bool IsFull => maxStoredTips > 0 && StoredTips >= maxStoredTips;

    /// <summary>Stored tips changed (new amount).</summary>
    public event Action<int> StoredTipsChanged;
    public int TipPaid { get; private set; }
    public bool IsAvailable => isActiveAndEnabled && data != null;

    public int MaxTipLevel =>
        data != null ? Mathf.Clamp(kitchenLevelLimit, StartLevel, Mathf.Max(StartLevel, data.MaxLevel)) : StartLevel;

    public int UnlockedTipLevelLimit => Mathf.Clamp(unlockedTipLevelLimit, StartLevel, MaxTipLevel);
    public bool IsMaxed => TipLevel >= MaxTipLevel;
    public bool IsLocked => !IsMaxed && TipLevel >= UnlockedTipLevelLimit;

    public int CurrentTipAmount => data != null ? data.GetTipAmount(TipLevel) : 0;
    public int NextTipAmount => !IsMaxed && data != null ? data.GetTipAmount(TipLevel + 1) : CurrentTipAmount;

    /// <summary>Cost to go from the current level to the next one.</summary>
    public int NextUpgradeCost => !IsMaxed && data != null ? data.GetUpgradeCost(TipLevel) : 0;

    public int RemainingCost => Mathf.Max(0, NextUpgradeCost - TipPaid);

    public float PaymentProgress01 =>
        IsMaxed ? 1f : NextUpgradeCost > 0 ? Mathf.Clamp01((float)TipPaid / NextUpgradeCost) : 0f;

    public bool HasValidUpgrade =>
        IsAvailable && !IsLocked && !IsMaxed && moneyItem != null && NextTipAmount > CurrentTipAmount;

    public event Action<int> UpgradePurchased;
    public event Action<int> LevelLimitChanged;

    /// <summary>The tip added to one sale (0 while the tip box is not open).</summary>
    public int GetTipForSale() => IsAvailable ? CurrentTipAmount : 0;

    /// <summary>A sale puts its tip into the box.</summary>
    public void AddTip(int amount)
    {
        if (amount <= 0)
            return;

        int newAmount = StoredTips + amount;

        if (maxStoredTips > 0)
            newAmount = Mathf.Min(newAmount, maxStoredTips);

        if (newAmount == StoredTips)
            return;

        StoredTips = newAmount;
        OnStoredTipsChanged();
        SaveManager.MarkDirty();
    }

    /// <summary>
    /// Gives all stored tips to the player, times the multiplier (2 after watching an ad).
    /// Returns the money given.
    /// </summary>
    public int CollectTips(int multiplier = 1)
    {
        PlayerInventory player = PlayerInventory.Instance;

        if (StoredTips <= 0 || player == null || moneyItem == null)
            return 0;

        int amount = StoredTips * Mathf.Max(1, multiplier);

        if (!player.TryAdd(moneyItem, amount))
            return 0;

        StoredTips = 0;
        OnStoredTipsChanged();
        SaveManager.MarkDirty();
        return amount;
    }

    private void OnStoredTipsChanged()
    {
        RefreshStoredLabel();
        StoredTipsChanged?.Invoke(StoredTips);
    }

    private void RefreshStoredLabel()
    {
        if (storedLabel == null)
            return;

        storedLabel.gameObject.SetActive(StoredTips > 0);
        storedLabel.text = StoredTips.ToString();
    }

    private void OnEnable()
    {
        RefreshStoredLabel();
    }

    public void SetUnlockedTipLevelLimit(int limit)
    {
        int previous = UnlockedTipLevelLimit;
        unlockedTipLevelLimit = Mathf.Clamp(limit, StartLevel, MaxTipLevel);

        if (previous != UnlockedTipLevelLimit)
            LevelLimitChanged?.Invoke(UnlockedTipLevelLimit);
    }

    public int PayUpgrade(int requestedAmount)
    {
        if (!HasValidUpgrade || PlayerInventory.Instance == null ||
            (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded))
            return 0;

        if (RemainingCost == 0)
        {
            CompleteUpgrade();
            return 0;
        }

        PlayerInventory player = PlayerInventory.Instance;
        int amount = Mathf.Min(Mathf.Max(0, requestedAmount), RemainingCost, player.GetCount(moneyItem));

        if (amount <= 0 || !player.TryRemove(moneyItem, amount))
            return 0;

        TipPaid += amount;
        SaveManager.MarkDirty();

        if (RemainingCost == 0)
            CompleteUpgrade();

        return amount;
    }

    private void CompleteUpgrade()
    {
        if (!HasValidUpgrade || RemainingCost != 0)
            return;

        TipLevel++;
        TipPaid = 0;
        SaveManager.MarkDirty();

        SoundPlayer.Play(upgradeSFX);
        VfxSpawner.Spawn(upgradeVFX, transform.position, upgradeVFXColor);
        UpgradePurchased?.Invoke(TipLevel);
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        TipLevel = StartLevel;
        TipPaid = 0;
        StoredTips = 0;
        RefreshStoredLabel();
    }

    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(saveId))
            return;

        if (saveData.tipBoxes == null)
            saveData.tipBoxes = new List<SaveData.TipBoxState>();

        saveData.tipBoxes.Add(new SaveData.TipBoxState { id = saveId, level = TipLevel, paid = TipPaid, stored = StoredTips });
    }

    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();

        if (saveData.tipBoxes == null)
            return;

        foreach (SaveData.TipBoxState state in saveData.tipBoxes)
        {
            if (state == null || state.id != saveId)
                continue;

            // Saves older than version 7 started counting at 0.
            int savedLevel = saveData.version < SaveData.FirstVersionWithLevelsFromOne
                ? state.level + 1
                : state.level;

            TipLevel = Mathf.Clamp(savedLevel, StartLevel, MaxTipLevel);
            TipPaid = Mathf.Clamp(state.paid, 0, NextUpgradeCost);
            StoredTips = Mathf.Max(0, state.stored);
            RefreshStoredLabel();
            break;
        }
    }
}
