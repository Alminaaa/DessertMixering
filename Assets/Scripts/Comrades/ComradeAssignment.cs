
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages mixer comrade assignments between enemy areas.
/// Does not handle combat, movement or inventory directly.
/// </summary>
public class ComradeAssignment : MonoBehaviour
{
    [System.Serializable]
    public class AreaSlot
    {
        public EnemyArea area;

        public Transform entryPoint;

        [Min(1)]
        public int maxComrades = 5;
    }

    [Header("References")]
    [SerializeField]
    private ComradeStorage storage;

    [Header("Available Mixers")]
    [SerializeField]
    private List<MixerComrade> mixers =
        new List<MixerComrade>();

    [Header("Work Areas")]
    [SerializeField]
    private List<AreaSlot> areas =
        new List<AreaSlot>();

    public IReadOnlyList<MixerComrade> Mixers =>
        mixers;

    public IReadOnlyList<AreaSlot> Areas =>
        areas;

    public int TotalMixers
    {
        get
        {
            int count = 0;

            foreach (MixerComrade mixer in mixers)
            {
                if (IsAvailable(mixer))
                    count++;
            }

            return count;
        }
    }

    public int UnassignedCount
    {
        get
        {
            int count = 0;

            foreach (MixerComrade mixer in mixers)
            {
                if (IsAvailable(mixer) &&
                    mixer.AssignedArea == null)
                {
                    count++;
                }
            }

            return count;
        }
    }

    // ------------------------------------------------ Initialization

    private void Awake()
    {
        // Remove invalid and duplicate references.
        HashSet<MixerComrade> unique =
            new HashSet<MixerComrade>();

        mixers.RemoveAll(
            mixer => mixer == null ||
                     !unique.Add(mixer));
    }

    // ------------------------------------------------ Registration

    public void RegisterMixer(MixerComrade mixer)
    {
        if (mixer == null ||
            mixers.Contains(mixer))
        {
            return;
        }

        mixers.Add(mixer);

        if (storage != null)
            mixer.AssignStorage(storage);

        SaveManager.MarkDirty();
    }

    public void UnregisterMixer(MixerComrade mixer)
    {
        if (mixer == null)
            return;

        if (mixers.Remove(mixer))
        {
            mixer.AssignArea(null);

            SaveManager.MarkDirty();
        }
    }

    private bool IsAvailable(MixerComrade mixer)
    {
        return mixer != null &&
               mixer.isActiveAndEnabled;
    }

    // ------------------------------------------------ Area queries

    private AreaSlot FindAreaSlot(EnemyArea area)
    {
        if (area == null)
            return null;

        foreach (AreaSlot slot in areas)
        {
            if (slot != null &&
                slot.area == area)
            {
                return slot;
            }
        }

        return null;
    }

    public int GetAssignedCount(EnemyArea area)
    {
        if (area == null)
            return 0;

        int count = 0;

        foreach (MixerComrade mixer in mixers)
        {
            if (IsAvailable(mixer) &&
                mixer.AssignedArea == area)
            {
                count++;
            }
        }

        return count;
    }

    public int GetMaxAssignedCount(EnemyArea area)
    {
        AreaSlot slot = FindAreaSlot(area);

        return slot != null
            ? Mathf.Max(0, slot.maxComrades)
            : 0;
    }

    public int GetFreeSlots(EnemyArea area)
    {
        return Mathf.Max(
            0,
            GetMaxAssignedCount(area) -
            GetAssignedCount(area));
    }

    // ------------------------------------------------ Individual assignment

    public bool TryAssignMixer(
        MixerComrade mixer,
        EnemyArea area)
    {
        if (!IsAvailable(mixer) ||
            !mixers.Contains(mixer))
        {
            return false;
        }

        // Null means unassigned.
        if (area == null)
        {
            mixer.AssignArea(null);

            return true;
        }

        AreaSlot slot = FindAreaSlot(area);

        if (slot == null ||
            !area.isActiveAndEnabled)
        {
            return false;
        }

        if (mixer.AssignedArea == area)
            return true;

        if (GetFreeSlots(area) <= 0)
            return false;

        if (storage != null)
            mixer.AssignStorage(storage);

        mixer.AssignArea(
            area,
            slot.entryPoint);

        return true;
    }

    // ------------------------------------------------ Group assignment

    /// <summary>
    /// Sets the desired number of mixers in an area.
    /// Only unassigned mixers are used when increasing.
    /// Existing assignments in other areas are preserved.
    /// </summary>
    public bool SetAssignedCount(
        EnemyArea area,
        int desiredCount)
    {
        AreaSlot slot = FindAreaSlot(area);

        if (slot == null)
            return false;

        if (desiredCount < 0 ||
            desiredCount > GetMaxAssignedCount(area))
        {
            return false;
        }

        int currentCount =
            GetAssignedCount(area);

        if (desiredCount == currentCount)
            return true;

        if (desiredCount > currentCount)
        {
            if (!area.isActiveAndEnabled)
                return false;

            int needed =
                desiredCount - currentCount;

            if (UnassignedCount < needed)
                return false;

            foreach (MixerComrade mixer in mixers)
            {
                if (!IsAvailable(mixer) ||
                    mixer.AssignedArea != null)
                {
                    continue;
                }

                if (TryAssignMixer(mixer, area))
                    needed--;

                if (needed <= 0)
                    break;
            }

            return needed == 0;
        }

        int toRemove =
            currentCount - desiredCount;

        for (int i = mixers.Count - 1; i >= 0; i--)
        {
            MixerComrade mixer = mixers[i];

            if (!IsAvailable(mixer) ||
                mixer.AssignedArea != area)
            {
                continue;
            }

            mixer.AssignArea(null);

            toRemove--;

            if (toRemove <= 0)
                break;
        }

        return toRemove == 0;
    }

    public bool AddMixerToArea(EnemyArea area)
    {
        return SetAssignedCount(
            area,
            GetAssignedCount(area) + 1);
    }

    public bool RemoveMixerFromArea(EnemyArea area)
    {
        int count = GetAssignedCount(area);

        if (count <= 0)
            return false;

        return SetAssignedCount(
            area,
            count - 1);
    }

    // ------------------------------------------------ Editor debugging

#if UNITY_EDITOR

    [Header("Assignment Testing")]
    [SerializeField]
    private EnemyArea selectedArea;

    [ContextMenu("Assignment / Add Mixer")]
    private void TestAddMixer()
    {
        if (!Application.isPlaying)
            return;

        bool success =
            AddMixerToArea(selectedArea);

        Debug.Log(
            $"[ComradeAssignment] Add mixer: {success}",
            this);
    }

    [ContextMenu("Assignment / Remove Mixer")]
    private void TestRemoveMixer()
    {
        if (!Application.isPlaying)
            return;

        bool success =
            RemoveMixerFromArea(selectedArea);

        Debug.Log(
            $"[ComradeAssignment] Remove mixer: {success}",
            this);
    }

    [ContextMenu("Assignment / Show Assignments")]
    private void ShowAssignments()
    {
        Debug.Log(
            $"Total Mixers: {TotalMixers}\n" +
            $"Unassigned Mixers: {UnassignedCount}",
            this);

        foreach (AreaSlot slot in areas)
        {
            if (slot == null || slot.area == null)
                continue;

            Debug.Log(
                $"{slot.area.name}: " +
                $"{GetAssignedCount(slot.area)}/" +
                $"{slot.maxComrades}",
                this);
        }
    }

#endif
}
