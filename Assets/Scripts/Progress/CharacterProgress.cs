using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Level shards and permanent character upgrades.
/// - Every player level gives "Shards Per Level" shards.
/// - Shards are spent on four upgrades: max capacity, attack power, attack speed, move speed.
/// - Shards left = level x shards per level - shards spent, so they can never get out of step.
/// Saved: the level of each upgrade.
///
/// Put this on the Player (next to PlayerInventory, PlayerAttack and PlayerMovement).
/// </summary>
public class CharacterProgress : MonoBehaviour, ISaveable
{
    public enum StatType
    {
        Capacity,
        AttackPower,
        AttackSpeed,
        MoveSpeed
    }

    [Serializable]
    public class StatTrack
    {
        public StatType type;

        [Tooltip("Name shown in the character screen.")]
        public string displayName;

        [Min(1)] public int maxLevel = 10;

        [Tooltip("Shards needed for one upgrade.")]
        [Min(1)] public int shardCost = 1;

        [Tooltip("Capacity: extra slots per level. Others: extra percent per level (20 = +20%).")]
        public float valuePerLevel;
    }

    [Tooltip("Shards earned on every level up.")]
    [SerializeField, Min(0)] private int shardsPerLevel = 1;

    [SerializeField] private List<StatTrack> stats = new List<StatTrack>
    {
        new StatTrack { type = StatType.Capacity, displayName = "Max Capacity", maxLevel = 10, shardCost = 1, valuePerLevel = 5f },
        new StatTrack { type = StatType.AttackPower, displayName = "Attack Power", maxLevel = 10, shardCost = 1, valuePerLevel = 20f },
        new StatTrack { type = StatType.AttackSpeed, displayName = "Attack Speed", maxLevel = 10, shardCost = 1, valuePerLevel = 10f },
        new StatTrack { type = StatType.MoveSpeed, displayName = "Move Speed", maxLevel = 10, shardCost = 1, valuePerLevel = 5f }
    };

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip upgradeSFX;

    public static CharacterProgress Instance { get; private set; }

    public IReadOnlyList<StatTrack> Stats => stats;

    /// <summary>Upgrades, shards or the player level changed.</summary>
    public event Action Changed;

    private readonly Dictionary<StatType, int> levels = new Dictionary<StatType, int>();

    private PlayerInventory inventory;
    private PlayerAttack attack;
    private PlayerMovement movement;
    private int baseCapacity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;

        inventory = GetComponent<PlayerInventory>();
        attack = GetComponent<PlayerAttack>();
        movement = GetComponent<PlayerMovement>();

        // The capacity set in the Inspector is the base; upgrades add on top.
        baseCapacity = inventory != null ? inventory.Capacity : 0;

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (QuestManager.Instance != null)
            QuestManager.Instance.GroupCompleted -= OnLevelUp;

        if (Instance == this)
            Instance = null;
    }

    private void OnGameLoaded()
    {
        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.GroupCompleted -= OnLevelUp;
            QuestManager.Instance.GroupCompleted += OnLevelUp;
        }

        Apply();
        Changed?.Invoke();
    }

    private void OnLevelUp(QuestGroup group, int newLevel)
    {
        Changed?.Invoke();
    }

    // ---------------------------------------------------------------- Reading

    public int ShardsEarned => QuestManager.Instance != null ? QuestManager.Instance.Level * shardsPerLevel : 0;

    public int ShardsSpent
    {
        get
        {
            int spent = 0;
            foreach (StatTrack track in stats)
                spent += GetLevel(track.type) * track.shardCost;
            return spent;
        }
    }

    public int Shards => Mathf.Max(0, ShardsEarned - ShardsSpent);

    public int GetLevel(StatType type) => levels.TryGetValue(type, out int level) ? level : 0;

    public StatTrack GetTrack(StatType type)
    {
        foreach (StatTrack track in stats)
            if (track.type == type) return track;
        return null;
    }

    public bool IsMaxed(StatType type)
    {
        StatTrack track = GetTrack(type);
        return track == null || GetLevel(type) >= track.maxLevel;
    }

    public bool CanUpgrade(StatType type)
    {
        StatTrack track = GetTrack(type);
        return track != null && !IsMaxed(type) && Shards >= track.shardCost;
    }

    /// <summary>The value at a level, as text for the screen (e.g. "25" or "+40%").</summary>
    public string GetValueText(StatType type, int level)
    {
        StatTrack track = GetTrack(type);

        if (track == null)
            return string.Empty;

        if (type == StatType.Capacity)
            return (baseCapacity + Mathf.RoundToInt(track.valuePerLevel * level)).ToString();

        return $"+{track.valuePerLevel * level:0.#}%";
    }

    // ---------------------------------------------------------------- Upgrading

    /// <summary>Spends shards for one level of this upgrade. Returns false if not possible.</summary>
    public bool Upgrade(StatType type)
    {
        if (!CanUpgrade(type))
            return false;

        levels[type] = GetLevel(type) + 1;

        SoundPlayer.Play(upgradeSFX);
        Apply();
        SaveManager.MarkDirty();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Gives the bonuses to the player.</summary>
    private void Apply()
    {
        if (inventory != null)
            inventory.SetCapacity(baseCapacity + Mathf.RoundToInt(Bonus(StatType.Capacity)));

        if (attack != null)
        {
            attack.DamageMultiplier = 1f + Bonus(StatType.AttackPower) / 100f;
            attack.AttackRateMultiplier = 1f + Bonus(StatType.AttackSpeed) / 100f;
        }

        if (movement != null)
            movement.BonusSpeedMultiplier = 1f + Bonus(StatType.MoveSpeed) / 100f;
    }

    private float Bonus(StatType type)
    {
        StatTrack track = GetTrack(type);
        return track != null ? track.valuePerLevel * GetLevel(type) : 0f;
    }

    // ---------------------------------------------------------------- Save / Load

    public void OnNewGame()
    {
        levels.Clear();
        Apply();
    }

    public void WriteTo(SaveData data)
    {
        foreach (KeyValuePair<StatType, int> pair in levels)
        {
            if (pair.Value > 0)
                data.characterStats.Add(new SaveData.StatValue { key = pair.Key.ToString(), value = pair.Value });
        }
    }

    public void LoadFrom(SaveData data)
    {
        levels.Clear();

        if (data.characterStats != null)
        {
            foreach (SaveData.StatValue entry in data.characterStats)
            {
                if (entry != null && Enum.TryParse(entry.key, out StatType type))
                {
                    StatTrack track = GetTrack(type);
                    int max = track != null ? track.maxLevel : 0;
                    levels[type] = (int)Math.Max(0, Math.Min(entry.value, max));
                }
            }
        }

        Apply();
    }

#if UNITY_EDITOR
    [ContextMenu("Test / Print Shards")]
    private void TestPrint()
    {
        Debug.Log($"[Character] Shards {Shards} (earned {ShardsEarned}, spent {ShardsSpent})", this);
    }
#endif
}
