using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The quest list window: region name, tasks done in the region and every task of the current level.
/// - Tasks closest to done are at the top, claimed tasks are crossed out at the bottom.
/// - Finished tasks are claimed with their green button (a star flies to the level bar).
/// - The hint button closes the list and moves the camera to where the task happens.
/// - Tapping anywhere outside the window closes it.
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
    private QuestButtonUI questButton;
    private readonly List<QuestEntryUI> entries = new List<QuestEntryUI>();
    private readonly List<int> order = new List<int>();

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

    /// <summary>The quest button registers itself, so claims from the list fly a star too.</summary>
    public void SetQuestButton(QuestButtonUI button)
    {
        questButton = button;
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

        BuildOrder();

        while (entries.Count < order.Count)
            entries.Add(Instantiate(entryPrefab, content));

        for (int i = 0; i < entries.Count; i++)
        {
            bool used = i < order.Count;
            entries[i].gameObject.SetActive(used);

            if (!used)
                continue;

            int taskIndex = order[i];
            QuestTask task = quests.GetTask(taskIndex);
            QuestEntryUI entry = entries[i];
            bool isClaimed = quests.IsClaimed(taskIndex);
            bool isComplete = quests.IsComplete(taskIndex);

            entry.transform.SetSiblingIndex(i);
            entry.Show(
                task,
                isClaimed,
                isComplete,
                quests.GetProgress(taskIndex),
                quests.GetTarget(taskIndex),
                () => Claim(taskIndex, entry),
                isClaimed || isComplete ? (System.Action)null : () => ShowHint(task));
        }
    }

    /// <summary>Unclaimed tasks by progress (finished first), claimed tasks at the bottom.</summary>
    private void BuildOrder()
    {
        order.Clear();

        for (int i = 0; i < quests.TaskCount; i++)
        {
            if (!quests.IsLocked(i))
                order.Add(i);
        }

        order.Sort((a, b) =>
        {
            int claimedA = quests.IsClaimed(a) ? 1 : 0;
            int claimedB = quests.IsClaimed(b) ? 1 : 0;

            if (claimedA != claimedB)
                return claimedA - claimedB;

            float valueA = quests.IsComplete(a) ? 2f : quests.GetProgress01(a);
            float valueB = quests.IsComplete(b) ? 2f : quests.GetProgress01(b);

            int byValue = valueB.CompareTo(valueA);
            return byValue != 0 ? byValue : a.CompareTo(b);
        });
    }

    private void Claim(int taskIndex, QuestEntryUI entry)
    {
        if (questButton != null)
            questButton.ClaimWithStar(taskIndex, entry.ClaimButtonRect);
        else
            quests.ClaimTask(taskIndex);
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
                done += quests.StarsInLevel;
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
