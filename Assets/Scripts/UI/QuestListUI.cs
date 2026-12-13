using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The quest list window: region name, tasks done in the region and the tasks of the current group.
/// - Claimed tasks are marked done, the active task shows its progress and a hint button,
///   later tasks are faded and locked.
/// - Tapping anywhere outside the window closes it.
/// - The hint button closes the list and moves the camera to where the task happens.
///
/// Put this on the QuestList object (stays active). The Panel child is shown and hidden.
/// </summary>
public class QuestListUI : MonoBehaviour
{
    [Tooltip("Everything of the list (dark background + window). Hidden while closed.")]
    [SerializeField] private GameObject panel;

    [Tooltip("Full screen dark background. Tapping it closes the list.")]
    [SerializeField] private Button closeArea;

    [SerializeField] private TMP_Text regionText;

    [Tooltip("Tasks done in the region, e.g. '7/30'.")]
    [SerializeField] private TMP_Text totalText;

    [Tooltip("Content of the scroll view (has a Vertical Layout Group).")]
    [SerializeField] private RectTransform content;

    [SerializeField] private QuestEntryUI entryPrefab;

    [SerializeField] private ScrollRect scrollRect;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip openSFX;

    public bool IsOpen => panel != null && panel.activeSelf;

    private QuestManager quests;
    private readonly List<QuestEntryUI> entries = new List<QuestEntryUI>();

    private void Awake()
    {
        if (panel == null || content == null || entryPrefab == null)
            Debug.LogError($"[QuestListUI] {name}: Panel, Content or Entry Prefab is not set.", this);

        if (closeArea != null)
            closeArea.onClick.AddListener(Close);

        if (panel != null)
            panel.SetActive(false);

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (quests != null)
            quests.Changed -= OnQuestsChanged;
    }

    private void OnGameLoaded()
    {
        quests = QuestManager.Instance;

        if (quests != null)
            quests.Changed += OnQuestsChanged;
    }

    private void OnQuestsChanged()
    {
        if (IsOpen)
            Rebuild();
    }

    // ---------------------------------------------------------------- Open / close

    public void Open()
    {
        if (quests == null || panel == null)
            return;

        panel.SetActive(true);
        SoundPlayer.Play(openSFX);
        Rebuild();

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);
    }

    // ---------------------------------------------------------------- Content

    private void Rebuild()
    {
        QuestDatabase database = quests.Database;

        if (regionText != null)
            regionText.text = database != null ? database.regionName : string.Empty;

        if (totalText != null)
            totalText.text = GetRegionCount();

        QuestGroup group = quests.CurrentGroup;
        int count = group != null ? group.TaskCount : 0;

        while (entries.Count < count)
            entries.Add(Instantiate(entryPrefab, content));

        for (int i = 0; i < entries.Count; i++)
        {
            bool used = i < count;
            entries[i].gameObject.SetActive(used);

            if (!used)
                continue;

            QuestTask task = group.tasks[i];

            QuestEntryUI.EntryState state =
                i < quests.TaskIndex ? QuestEntryUI.EntryState.Done :
                i == quests.TaskIndex ? QuestEntryUI.EntryState.Active :
                QuestEntryUI.EntryState.Locked;

            bool isActive = state == QuestEntryUI.EntryState.Active;

            entries[i].Show(
                task,
                state,
                isActive && quests.IsTaskComplete,
                isActive ? quests.CurrentProgress : 0,
                Mathf.Max(1, task.target),
                isActive ? (System.Action)(() => ShowHint(task)) : null);
        }
    }

    /// <summary>"done/total" of every task in the region (the tutorial is not counted).</summary>
    private string GetRegionCount()
    {
        QuestDatabase database = quests.Database;

        if (database == null)
            return string.Empty;

        int total = 0;
        int done = 0;

        for (int i = 0; i < database.GroupCount; i++)
        {
            QuestGroup group = database.GetGroup(i);

            if (group == null || group.autoClaim)
                continue;

            total += group.TaskCount;

            if (i < quests.Level)
                done += group.TaskCount;
            else if (i == quests.Level)
                done += quests.TaskIndex;
        }

        return $"{done}/{total}";
    }

    private void ShowHint(QuestTask task)
    {
        if (!QuestHints.TryGetPosition(task, out Vector3 position))
        {
            Debug.LogWarning($"[QuestListUI] No place found for the hint of '{task.description}'.", this);
            return;
        }

        Close();

        if (CameraDirector.Instance != null)
            CameraDirector.Instance.Focus(position);
    }
}
