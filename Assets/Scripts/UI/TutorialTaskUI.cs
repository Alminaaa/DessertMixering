using TMPro;
using UnityEngine;

/// <summary>
/// Small bar under the level bar that shows the current tutorial task,
/// e.g. "Pick up the mixer" or "Collect 10 desserts  3/10".
/// Visible only during the tutorial (quest groups with Auto Claim). It cannot be tapped.
///
/// Put this on the TutorialTask object under Canvas > SafeAreaPanel. The Panel child is shown and hidden.
/// </summary>
public class TutorialTaskUI : MonoBehaviour
{
    [Tooltip("Background and text. Hidden outside the tutorial.")]
    [SerializeField] private GameObject panel;

    [SerializeField] private TMP_Text taskText;

    private string shownText;

    private void Awake()
    {
        if (panel == null || taskText == null)
            Debug.LogError($"[TutorialTaskUI] {name}: Panel or Task Text is not set.", this);

        Show(null);
    }

    private void Update()
    {
        if (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)
            return;

        Show(GetText());
    }

    private static string GetText()
    {
        QuestManager quests = QuestManager.Instance;

        if (quests == null || quests.CurrentGroup == null || !quests.CurrentGroup.autoClaim)
            return null;

        string overrideText = TutorialDirector.Instance != null ? TutorialDirector.Instance.OverrideTaskText : null;

        if (overrideText != null)
            return overrideText;

        QuestTask task = quests.CurrentTask;

        if (task == null)
            return null;

        return task.target > 1
            ? $"{task.description}  {quests.CurrentProgress}/{quests.CurrentTarget}"
            : task.description;
    }

    private void Show(string text)
    {
        if (text == shownText && panel != null && panel.activeSelf == (text != null))
            return;

        shownText = text;

        if (panel != null)
            panel.SetActive(text != null);

        if (taskText != null && text != null)
            taskText.text = text;
    }
}
