using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One task block in the quest list: icon, description, reward, progress and the hint button.
/// The quest list creates these from the QuestEntry prefab.
/// </summary>
public class QuestEntryUI : MonoBehaviour
{
    public enum EntryState
    {
        Done,    // Claimed
        Active,  // The task the player works on now
        Locked   // Opens later
    }

    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text progressText;

    [Tooltip("Moves the camera to where the task happens. Shown only for the active, unfinished task.")]
    [SerializeField] private Button hintButton;

    [Tooltip("Shown when the task is finished.")]
    [SerializeField] private GameObject doneMark;

    [SerializeField] private CanvasGroup canvasGroup;

    [Tooltip("Transparency of tasks that open later.")]
    [SerializeField, Range(0f, 1f)] private float lockedAlpha = 0.45f;

    private Action hintAction;

    private void Awake()
    {
        if (hintButton != null)
            hintButton.onClick.AddListener(() => hintAction?.Invoke());
    }

    public void Show(QuestTask task, EntryState state, bool isComplete, long progress, int target, Action onHint)
    {
        hintAction = onHint;

        if (descriptionText != null)
            descriptionText.text = task.description;

        if (rewardText != null)
            rewardText.text = task.rewardMoney > 0 ? $"Reward: 1 star + {task.rewardMoney} money" : "Reward: 1 star";

        if (icon != null)
        {
            icon.sprite = task.icon;
            icon.enabled = task.icon != null;
        }

        bool finished = state == EntryState.Done || isComplete;

        if (progressText != null)
        {
            progressText.text =
                state == EntryState.Done ? "Done" :
                state == EntryState.Locked ? "Locked" :
                isComplete ? "Ready!" :
                $"{progress}/{target}";
        }

        if (hintButton != null)
            hintButton.gameObject.SetActive(state == EntryState.Active && !isComplete && onHint != null);

        if (doneMark != null)
            doneMark.SetActive(finished);

        if (canvasGroup != null)
            canvasGroup.alpha = state == EntryState.Locked ? lockedAlpha : 1f;
    }
}
