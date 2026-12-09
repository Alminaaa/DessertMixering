using System;
using System.Collections.Generic;
using UnityEngine;

public class CashierNPC : MonoBehaviour, ISaveable
{
    [Header("Cashier Upgrade Data")]
    [SerializeField] private CashierUpgradeData data;
    [SerializeField] private ItemData moneyItem;
    [Header("Progression")]
    [SerializeField, Min(0)] private int unlockedSpeedLevelLimit = 15;
    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;
    [Header("Save")]
    [SerializeField] private string saveId = "cashier_01";

    public CashierUpgradeData Data => data;
    public ItemData MoneyItem => moneyItem;
    public int SpeedLevel { get; private set; }
    public int SpeedPaid { get; private set; }
    public bool IsAvailable => isActiveAndEnabled;
    public int MaxSpeedLevel => data != null ? Mathf.Min(15, data.MaxLevel) : 0;
    public int UnlockedSpeedLevelLimit => Mathf.Clamp(unlockedSpeedLevelLimit, 0, MaxSpeedLevel);
    public bool IsMaxed => SpeedLevel >= MaxSpeedLevel;
    public bool IsLocked => !IsMaxed && SpeedLevel >= UnlockedSpeedLevelLimit;
    [SerializeField, Min(0.05f)] private float paymentDuration = 5.2f;
    public float PaymentDuration => data != null ? data.GetPaymentDuration(SpeedLevel) : Mathf.Max(0.05f, paymentDuration);
    public void SetPaymentDuration(float seconds) => paymentDuration = Mathf.Max(0.05f, seconds);
    private CashierUpgradeData.SpeedUpgradeLevel Next => !IsMaxed && data != null ? data.GetNextUpgrade(SpeedLevel) : null;
    public float NextPaymentDuration => Next != null ? Next.paymentDuration : PaymentDuration;
    public int NextUpgradeCost => Mathf.Max(0, Next?.cost ?? 0);
    public int RemainingCost => Mathf.Max(0, NextUpgradeCost - SpeedPaid);
    public float PaymentProgress01 => IsMaxed ? 1f : NextUpgradeCost > 0 ? Mathf.Clamp01((float)SpeedPaid / NextUpgradeCost) : 0f;
    public bool HasValidUpgrade => IsAvailable && !IsLocked && !IsMaxed && moneyItem != null && Next != null && Next.cost >= 0 && Next.paymentDuration >= 0.05f && Next.paymentDuration < PaymentDuration;
    public event Action<int> UpgradePurchased;
    public event Action<int> LevelLimitChanged;

    public void SetUnlockedSpeedLevelLimit(int limit)
    {
        int previous = UnlockedSpeedLevelLimit;
        unlockedSpeedLevelLimit = Mathf.Clamp(limit, 0, MaxSpeedLevel);
        if (previous != UnlockedSpeedLevelLimit) LevelLimitChanged?.Invoke(UnlockedSpeedLevelLimit);
    }

    public int PayUpgrade(int requestedAmount)
    {
        if (!HasValidUpgrade || PlayerInventory.Instance == null ||
            (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)) return 0;
        if (RemainingCost == 0) { CompleteUpgrade(); return 0; }
        var player = PlayerInventory.Instance;
        int amount = Mathf.Min(Mathf.Max(0, requestedAmount), RemainingCost, player.GetCount(moneyItem));
        if (amount <= 0 || !player.TryRemove(moneyItem, amount)) return 0;
        SpeedPaid += amount;
        SaveManager.MarkDirty();
        if (RemainingCost == 0) CompleteUpgrade();
        return amount;
    }

    private void CompleteUpgrade()
    {
        if (!HasValidUpgrade || RemainingCost != 0) return;
        SpeedLevel++;
        SpeedPaid = 0;
        SaveManager.MarkDirty();
        SoundPlayer.Play(upgradeSFX);
        VfxSpawner.Spawn(upgradeVFX, transform.position, upgradeVFXColor);
        UpgradePurchased?.Invoke(SpeedLevel);
    }

    public void OnNewGame() { SpeedLevel = 0; SpeedPaid = 0; }
    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(saveId)) return;
        if (saveData.cashiers == null) saveData.cashiers = new List<SaveData.CashierState>();
        saveData.cashiers.Add(new SaveData.CashierState { id = saveId, level = SpeedLevel, paid = SpeedPaid });
    }
    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();
        if (saveData.cashiers == null) return;
        foreach (var state in saveData.cashiers)
        {
            if (state == null || state.id != saveId) continue;
            SpeedLevel = Mathf.Clamp(state.level, 0, MaxSpeedLevel);
            SpeedPaid = Mathf.Clamp(state.paid, 0, NextUpgradeCost);
            break;
        }
    }
}
