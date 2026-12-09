using System;
using System.Collections.Generic;
using UnityEngine;

public class TipBox : MonoBehaviour, ISaveable
{
    [Header("Tip Box Data")]
    [SerializeField] private TipBoxData data;
    [SerializeField] private ItemData moneyItem;
    [Header("Progression")]
    [SerializeField, Min(0)] private int unlockedTipLevelLimit = 5;
    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;
    [Header("Save")]
    [SerializeField] private string saveId = "tip_box_01";

    public TipBoxData Data => data;
    public ItemData MoneyItem => moneyItem;
    public int TipLevel { get; private set; }
    public int TipPaid { get; private set; }
    public bool IsAvailable => isActiveAndEnabled && data != null;
    public int MaxTipLevel => data != null ? Mathf.Min(15, data.MaxLevel) : 0;
    public int UnlockedTipLevelLimit => Mathf.Clamp(unlockedTipLevelLimit, 0, MaxTipLevel);
    public bool IsMaxed => TipLevel >= MaxTipLevel;
    public bool IsLocked => !IsMaxed && TipLevel >= UnlockedTipLevelLimit;
    public int CurrentTipAmount => data != null ? data.GetTipAmount(TipLevel) : 0;
    private TipBoxData.TipUpgradeLevel Next => !IsMaxed && data != null ? data.GetNextUpgrade(TipLevel) : null;
    public int NextTipAmount => Next != null ? Next.tipAmount : CurrentTipAmount;
    public int NextUpgradeCost => Mathf.Max(0, Next?.cost ?? 0);
    public int RemainingCost => Mathf.Max(0, NextUpgradeCost - TipPaid);
    public float PaymentProgress01 => IsMaxed ? 1f : NextUpgradeCost > 0 ? Mathf.Clamp01((float)TipPaid / NextUpgradeCost) : 0f;
    public bool HasValidUpgrade => IsAvailable && !IsLocked && !IsMaxed && moneyItem != null && Next != null && Next.cost >= 0 && Next.tipAmount > CurrentTipAmount;
    public event Action<int> UpgradePurchased;
    public event Action<int> LevelLimitChanged;
    public int GetTipForSale() => IsAvailable ? CurrentTipAmount : 0;

    public void SetUnlockedTipLevelLimit(int limit)
    {
        int previous = UnlockedTipLevelLimit;
        unlockedTipLevelLimit = Mathf.Clamp(limit, 0, MaxTipLevel);
        if (previous != UnlockedTipLevelLimit) LevelLimitChanged?.Invoke(UnlockedTipLevelLimit);
    }

    public int PayUpgrade(int requestedAmount)
    {
        if (!HasValidUpgrade || PlayerInventory.Instance == null ||
            (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)) return 0;
        if (RemainingCost == 0) { CompleteUpgrade(); return 0; }
        var player = PlayerInventory.Instance;
        int amount = Mathf.Min(Mathf.Max(0, requestedAmount), RemainingCost, player.GetCount(moneyItem));
        if (amount <= 0 || !player.TryRemove(moneyItem, amount)) return 0;
        TipPaid += amount;
        SaveManager.MarkDirty();
        if (RemainingCost == 0) CompleteUpgrade();
        return amount;
    }

    private void CompleteUpgrade()
    {
        if (!HasValidUpgrade || RemainingCost != 0) return;
        TipLevel++;
        TipPaid = 0;
        SaveManager.MarkDirty();
        SoundPlayer.Play(upgradeSFX);
        VfxSpawner.Spawn(upgradeVFX, transform.position, upgradeVFXColor);
        UpgradePurchased?.Invoke(TipLevel);
    }

    public void OnNewGame() { TipLevel = 0; TipPaid = 0; }
    public void WriteTo(SaveData saveData)
    {
        if (string.IsNullOrWhiteSpace(saveId)) return;
        if (saveData.tipBoxes == null) saveData.tipBoxes = new List<SaveData.TipBoxState>();
        saveData.tipBoxes.Add(new SaveData.TipBoxState { id = saveId, level = TipLevel, paid = TipPaid });
    }
    public void LoadFrom(SaveData saveData)
    {
        OnNewGame();
        if (saveData.tipBoxes == null) return;
        foreach (var state in saveData.tipBoxes)
        {
            if (state == null || state.id != saveId) continue;
            TipLevel = Mathf.Clamp(state.level, 0, MaxTipLevel);
            TipPaid = Mathf.Clamp(state.paid, 0, NextUpgradeCost);
            break;
        }
    }
}
