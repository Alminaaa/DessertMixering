using System;
using System.Collections.Generic;
using UnityEngine;
using UpgradeType = ComradeUpgradeData.UpgradeType;

/// <summary>One shared upgrade state for all comrades under this root.</summary>
public class ComradeUpgrade : MonoBehaviour
{
    [Serializable]
    public class Progress
    {
        public UpgradeType type;
        [Min(1)] public int unlockedLevelLimit = 5;
        [NonSerialized] public int level = 1;
        [NonSerialized] public int paid;
    }

    [SerializeField] private ComradeUpgradeData data;
    [SerializeField] private ItemData moneyItem;
    [SerializeField] private AudioClip upgradeSFX;
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Color upgradeVFXColor = Color.white;
    [SerializeField] private List<Progress> progress = new List<Progress>
    {
        new Progress { type = UpgradeType.MixerAttackDamage },
        new Progress { type = UpgradeType.MixerAttackSpeed },
        new Progress { type = UpgradeType.MixerInventoryCapacity },
        new Progress { type = UpgradeType.CarrierMovementSpeed },
        new Progress { type = UpgradeType.CarrierInventoryCapacity }
    };

    public ItemData MoneyItem => moneyItem;
    public event Action<UpgradeType, int> UpgradePurchased;
    public event Action<UpgradeType> PaymentChanged;
    private bool paying;

    private void Awake()
    {
        foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            GetProgress(type);
        if (data == null || moneyItem == null)
            Debug.LogError("[ComradeUpgrade] Missing data or money item.", this);
    }

    private Progress GetProgress(UpgradeType type)
    {
        foreach (var entry in progress)
            if (entry != null && entry.type == type) return entry;
        var created = new Progress { type = type };
        progress.Add(created);
        return created;
    }

    public int GetMaxLevel(UpgradeType type) => data != null ? data.GetMaxLevel(type) : 1;
    public int GetLevel(UpgradeType type) => Mathf.Clamp(GetProgress(type).level, 1, GetMaxLevel(type));
    public int GetUnlockedLevelLimit(UpgradeType type) => Mathf.Clamp(GetProgress(type).unlockedLevelLimit, 1, GetMaxLevel(type));
    public int GetPaid(UpgradeType type) => GetProgress(type).paid;
    public bool IsMaxed(UpgradeType type) => GetLevel(type) >= GetMaxLevel(type);
    public bool IsLocked(UpgradeType type) => !IsMaxed(type) && GetLevel(type) >= GetUnlockedLevelLimit(type);
    public int GetCost(UpgradeType type) => data != null ? Mathf.Max(0, data.GetNext(type, GetLevel(type))?.cost ?? 0) : 0;
    public int GetRemainingCost(UpgradeType type) => Mathf.Max(0, GetCost(type) - GetPaid(type));
    public float GetBonus(UpgradeType type) => data != null ? data.GetBonus(type, GetLevel(type)) : 0f;
    public float GetNextBonus(UpgradeType type) => data != null ? data.GetBonus(type, GetLevel(type) + 1) : 0f;
    public float GetPaymentProgress01(UpgradeType type) => IsMaxed(type) ? 1f : GetCost(type) > 0 ? Mathf.Clamp01((float)GetPaid(type) / GetCost(type)) : 0f;

    public bool HasValidUpgrade(UpgradeType type)
    {
        return isActiveAndEnabled && data != null && moneyItem != null &&
               !IsMaxed(type) && !IsLocked(type) && GetCost(type) > 0 &&
               GetNextBonus(type) > GetBonus(type);
    }

    public void SetUnlockedLevelLimit(UpgradeType type, int limit)
    {
        GetProgress(type).unlockedLevelLimit = Mathf.Clamp(limit, 1, GetMaxLevel(type));
        PaymentChanged?.Invoke(type);
    }

    public int PayUpgrade(UpgradeType type, int requestedAmount, Vector3 effectPosition)
    {
        if (paying || !HasValidUpgrade(type) || requestedAmount <= 0 ||
            (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)) return 0;
        var player = PlayerInventory.Instance;
        if (player == null) return 0;
        int amount = Mathf.Min(requestedAmount, GetRemainingCost(type), player.GetCount(moneyItem));
        if (amount <= 0) return 0;
        paying = true;
        try
        {
            if (!player.TryRemove(moneyItem, amount)) return 0;
            var entry = GetProgress(type);
            entry.paid += amount;
            if (GetRemainingCost(type) == 0)
            {
                entry.level = GetLevel(type) + 1;
                entry.paid = 0;
                SoundPlayer.Play(upgradeSFX);
                VfxSpawner.Spawn(upgradeVFX, effectPosition, upgradeVFXColor);
                UpgradePurchased?.Invoke(type, entry.level);
            }
            SaveManager.MarkDirty();
            PaymentChanged?.Invoke(type);
            return amount;
        }
        finally { paying = false; }
    }
    // One role-level purchase advances each non-maxed stat once.
    // All prices/limits come from the existing five upgrade tracks.
    private static readonly UpgradeType[] MixerTracks = {
        UpgradeType.MixerAttackDamage, UpgradeType.MixerAttackSpeed, UpgradeType.MixerInventoryCapacity
    };
    private static readonly UpgradeType[] CarrierTracks = {
        UpgradeType.CarrierMovementSpeed, UpgradeType.CarrierInventoryCapacity
    };
    private static UpgradeType[] Tracks(bool mixer) => mixer ? MixerTracks : CarrierTracks;

    public int GetRoleLevel(bool mixer)
    {
        int level = int.MaxValue;
        foreach (var type in Tracks(mixer)) level = Mathf.Min(level, GetLevel(type));
        return level;
    }

    public bool IsRoleMaxed(bool mixer)
    {
        if (data == null) return false;
        foreach (var type in Tracks(mixer))
            if (data.GetTrack(type) == null || !IsMaxed(type)) return false;
        return true;
    }

    public bool TryGetRoleCost(bool mixer, out int cost)
    {
        cost = 0;
        if (data == null || moneyItem == null || paying || !isActiveAndEnabled) return false;
        long total = 0;
        bool any = false;
        foreach (var type in Tracks(mixer))
        {
            if (data.GetTrack(type) == null) return false;
            if (IsMaxed(type)) continue;
            if (!HasValidUpgrade(type) || GetRemainingCost(type) <= 0) return false;
            total += GetRemainingCost(type);
            any = true;
        }
        if (!any || total > int.MaxValue) return false;
        cost = (int)total;
        return true;
    }

    public bool TryUpgradeRole(bool mixer, Vector3 effectPosition)
    {
        if ((SaveManager.Instance != null && !SaveManager.Instance.IsLoaded) ||
            !TryGetRoleCost(mixer, out int cost)) return false;
        var player = PlayerInventory.Instance;
        if (player == null || player.GetCount(moneyItem) < cost) return false;
        var changed = new List<UpgradeType>();
        foreach (var type in Tracks(mixer))
            if (!IsMaxed(type)) changed.Add(type);
        paying = true;
        try
        {
            if (!player.TryRemove(moneyItem, cost)) return false;
            foreach (var type in changed)
            {
                var entry = GetProgress(type);
                entry.level = GetLevel(type) + 1;
                entry.paid = 0;
            }
            SaveManager.MarkDirty();
            SoundPlayer.Play(upgradeSFX);
            VfxSpawner.Spawn(upgradeVFX, effectPosition, upgradeVFXColor);
            foreach (var type in changed)
            {
                UpgradePurchased?.Invoke(type, GetLevel(type));
                PaymentChanged?.Invoke(type);
            }
            return true;
        }
        finally { paying = false; }
    }

    // Save only purchased levels and payments. Level limits remain scene/progression policy.
    public void WriteProgressTo(SaveData save)
    {
        if (save.comradeUpgrades == null)
            save.comradeUpgrades = new List<SaveData.ComradeUpgradeState>();
        foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
        {
            save.comradeUpgrades.Add(new SaveData.ComradeUpgradeState
            {
                type = type.ToString(), level = GetLevel(type), paid = GetPaid(type)
            });
        }
    }

    public void RestoreProgressFrom(SaveData save)
    {
        foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
        {
            var entry = GetProgress(type);
            entry.level = 1;
            entry.paid = 0;
        }
        if (save.comradeUpgrades == null) return;
        foreach (var saved in save.comradeUpgrades)
        {
            if (saved == null || !Enum.TryParse(saved.type, out UpgradeType type) ||
                !Enum.IsDefined(typeof(UpgradeType), type)) continue;
            var entry = GetProgress(type);
            entry.level = Mathf.Clamp(saved.level, 1, GetMaxLevel(type));
            entry.paid = Mathf.Clamp(saved.paid, 0, Mathf.Max(0, GetCost(type) - 1));
        }
    }
}
