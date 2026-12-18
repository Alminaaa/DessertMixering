using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Automatic cashier at the cash desk. Takes payments when the player is not there.
/// Its speed grows with upgrades. Levels follow the design table: it starts at level 1 (row 1).
/// </summary>
public class CashierNPC : MonoBehaviour, ISaveable
{
    [Header("Cashier Upgrade Data")]
    [SerializeField] private CashierUpgradeData data;
    [SerializeField] private ItemData moneyItem;

    [Header("Progression")]
    [Tooltip("Highest level the cashier can ever reach in this kitchen.")]
    [SerializeField, Min(1)] private int kitchenLevelLimit = 15;

    [Tooltip("Highest level the player may reach right now. Quests raise it.")]
    [SerializeField, Min(1)] private int unlockedSpeedLevelLimit = 15;

    [Tooltip("Seconds per payment when no data table is assigned.")]
    [SerializeField, Min(0.05f)] private float paymentDuration = 5f;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;

    [Header("Save")]
    [SerializeField] private string saveId = "cashier_01";

    /// <summary>The level the cashier starts at (row 1 of the table).</summary>
    public const int StartLevel = 1;

    public CashierUpgradeData Data => data;
    public ItemData MoneyItem => moneyItem;
    public int SpeedLevel { get; private set; } = StartLevel;
    public int SpeedPaid { get; private set; }
    public bool IsAvailable => isActiveAndEnabled;

    public int MaxSpeedLevel =>
        data != null ? Mathf.Clamp(kitchenLevelLimit, StartLevel, Mathf.Max(StartLevel, data.MaxLevel)) : StartLevel;

    public int UnlockedSpeedLevelLimit => Mathf.Clamp(unlockedSpeedLevelLimit, StartLevel, MaxSpeedLevel);
    public bool IsMaxed => SpeedLevel >= MaxSpeedLevel;
    public bool IsLocked => !IsMaxed && SpeedLevel >= UnlockedSpeedLevelLimit;

    public float PaymentDuration =>
        data != null ? data.GetPaymentDuration(SpeedLevel, paymentDuration) : Mathf.Max(0.05f, paymentDuration);

    public float NextPaymentDuration =>
        !IsMaxed && data != null ? data.GetPaymentDuration(SpeedLevel + 1, PaymentDuration) : PaymentDuration;

    /// <summary>Cost to go from the current level to the next one.</summary>
    public int NextUpgradeCost => !IsMaxed && data != null ? data.GetUpgradeCost(SpeedLevel) : 0;

    public int RemainingCost => Mathf.Max(0, NextUpgradeCost - SpeedPaid);

    public float PaymentProgress01 =>
        IsMaxed ? 1f : NextUpgradeCost > 0 ? Mathf.Clamp01((float)SpeedPaid / NextUpgradeCost) : 0f;

    public bool HasValidUpgrade =>
        IsAvailable && !IsLocked && !IsMaxed && moneyItem != null && NextPaymentDuration < PaymentDuration;

    public event Action<int> UpgradePurchased;
    public event Action<int> LevelLimitChanged;

    public void SetPaymentDuration(float seconds) => paymentDuration = Mathf.Max(0.05f, seconds);

    public void SetUnlockedSpeedLevelLimit(int limit)
    {
        int previous = UnlockedSpeedLevelLimit;
        unlockedSpeedLevelLimit = Mathf.Clamp(limit, StartLevel, MaxSpeedLevel);

        if (previous != UnlockedSpeedLevelLimit)
            LevelLimitChanged?.Invoke(UnlockedSpeedLevelLimit);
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

        SpeedPaid += amount;
        SaveManager.MarkDirty();

        if (RemainingCost == 0)
            CompleteUpgrade();

        return amount;
    }


    private bool workDisabled = true;

    public bool IsWorking => IsAvailable && !workDisabled;

    public void SetWorking(bool working)
    {
        if (!IsAvailable) return;
        workDisabled = !working;
        RefreshWorkerVisual();
        SaveManager.MarkDirty();
    }

    private void RefreshWorkerVisual()
    {
        Transform visual = transform.Find("Visual");
        if (visual != null) visual.gameObject.SetActive(!workDisabled);
    }

    private void OnEnable()
    {
        RefreshWorkerVisual();
    }

    private void CompleteUpgrade()
    {
        if (!HasValidUpgrade || RemainingCost != 0)
            return;

        SpeedLevel++;
        SpeedPaid = 0;
        SaveManager.MarkDirty();

        SoundPlayer.Play(upgradeSFX);
        VfxSpawner.Spawn(upgradeVFX, transform.position, upgradeVFXColor);
        UpgradePurchased?.Invoke(SpeedLevel);
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        SpeedLevel = StartLevel;
        SpeedPaid = 0;
        workDisabled = true;
        RefreshWorkerVisual();
    }

    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(saveId))
            return;

        if (saveData.cashiers == null)
            saveData.cashiers = new List<SaveData.CashierState>();

        saveData.cashiers.Add(new SaveData.CashierState
        {
            id = saveId,
            level = SpeedLevel,
            paid = SpeedPaid,
            workDisabled = workDisabled
        });
    }

    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();

        if (saveData.cashiers == null)
            return;

        foreach (SaveData.CashierState state in saveData.cashiers)
        {
            if (state == null || state.id != saveId)
                continue;

            // Saves older than version 7 started counting at 0.
            int savedLevel = saveData.version < SaveData.FirstVersionWithLevelsFromOne
                ? state.level + 1
                : state.level;

            SpeedLevel = Mathf.Clamp(savedLevel, StartLevel, MaxSpeedLevel);
            SpeedPaid = Mathf.Clamp(state.paid, 0, NextUpgradeCost);
            workDisabled = state.workDisabled;
            RefreshWorkerVisual();
            break;
        }
    }
}
