using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The quest button at the bottom of the screen. It shows the task closest to done
/// (a finished one first) and its progress.
/// - Grey: nothing to claim. Tapping opens the quest list.
/// - Green: the shown task is finished. Tapping sends a star to the level bar;
///   when it arrives the task is claimed (bar +1).
/// Hidden during the tutorial and after the last group.
///
/// Put this on the QuestButton object under Canvas > SafeAreaPanel.
/// Keep it below JoystickArea in the Hierarchy, so a tap on it does not move the player.
/// </summary>
public class QuestButtonUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private QuestListUI questList;
    [SerializeField] private LevelBarUI levelBar;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new Color(0.25f, 0.25f, 0.28f, 0.92f);
    [SerializeField] private Color completeColor = new Color(0.22f, 0.68f, 0.3f, 1f);

    [Header("Flying Star")]
    [SerializeField, Min(0.05f)] private float starFlyDuration = 0.6f;
    [SerializeField] private Vector2 starSize = new Vector2(80f, 80f);
    [Tooltip("How high the star curves on its way (canvas units).")]
    [SerializeField] private float starArcHeight = 150f;
    [SerializeField] private Color starColor = new Color(1f, 0.75f, 0f, 1f);

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip claimSFX;
    [SerializeField] private AudioClip starArriveSFX;

    private QuestManager quests;
    private readonly HashSet<QuestTask> pendingClaims = new HashSet<QuestTask>();

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
            button.onClick.AddListener(OnClick);
        else
            Debug.LogError($"[QuestButtonUI] {name}: Button is not set.", this);

        if (questList != null)
            questList.SetQuestButton(this);

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDisable()
    {
        // Running stars stop with the object: forget them so their tasks can be claimed again.
        pendingClaims.Clear();
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (quests != null)
            quests.Changed -= Refresh;
    }

    private void OnGameLoaded()
    {
        quests = QuestManager.Instance;

        if (quests == null)
        {
            gameObject.SetActive(false);
            return;
        }

        quests.Changed += Refresh;
        Refresh();
    }

    // ---------------------------------------------------------------- Display

    private void Refresh()
    {
        QuestTask task = quests != null ? quests.CurrentTask : null;
        QuestGroup group = quests != null ? quests.CurrentGroup : null;

        // The event keeps working while the object is hidden, so it can show itself again.
        bool visible = task != null && group != null && !group.autoClaim;

        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);

        if (!visible)
            return;

        if (descriptionText != null)
            descriptionText.text = task.description;

        if (progressText != null)
            progressText.text = $"{quests.CurrentProgress}/{quests.CurrentTarget}";

        if (background != null)
            background.color = quests.IsTaskComplete ? completeColor : normalColor;

        if (icon != null)
        {
            icon.sprite = task.icon;
            icon.enabled = task.icon != null;
        }
    }

    // ---------------------------------------------------------------- Tap

    private void OnClick()
    {
        if (quests == null)
            return;

        if (quests.IsTaskComplete)
            ClaimWithStar(quests.ShownTaskIndex, (RectTransform)transform);
        else if (questList != null)
            questList.Open();
    }

    /// <summary>Sends a star from "from" to the level bar, then claims the task. Used by the list too.</summary>
    public void ClaimWithStar(int taskIndex, RectTransform from)
    {
        if (quests == null || !quests.IsComplete(taskIndex) || quests.IsClaimed(taskIndex))
            return;

        QuestTask task = quests.GetTask(taskIndex);

        // A second tap while its star is still flying does nothing.
        if (!pendingClaims.Add(task))
            return;

        if (!isActiveAndEnabled)
        {
            pendingClaims.Remove(task);
            quests.ClaimTask(taskIndex);
            return;
        }

        StartCoroutine(ClaimRoutine(taskIndex, from != null ? from : (RectTransform)transform));
    }

    private IEnumerator ClaimRoutine(int taskIndex, RectTransform from)
    {
        // The level could change while a star flies: remember which task it was.
        QuestTask task = quests.GetTask(taskIndex);
        int level = quests.Level;

        SoundPlayer.Play(claimSFX);

        RectTransform target = levelBar != null ? levelBar.Star : null;

        if (target != null)
            yield return FlyStar(from.position, target);

        SoundPlayer.Play(starArriveSFX);
        pendingClaims.Remove(task);

        if (quests.Level == level && quests.GetTask(taskIndex) == task)
            quests.ClaimTask(taskIndex);

        Refresh();
    }

    private IEnumerator FlyStar(Vector3 from, RectTransform target)
    {
        Canvas canvas = GetComponentInParent<Canvas>();

        if (canvas == null)
            yield break;

        canvas = canvas.rootCanvas;

        // A simple star image that looks like the level bar star.
        GameObject star = new GameObject("FlyingStar", typeof(RectTransform), typeof(Image));
        RectTransform rect = (RectTransform)star.transform;
        rect.SetParent(canvas.transform, false);
        rect.SetAsLastSibling();
        rect.sizeDelta = starSize;

        Image image = star.GetComponent<Image>();
        image.raycastTarget = false;
        image.color = starColor;

        Image targetImage = target.GetComponent<Image>();
        if (targetImage != null && targetImage.sprite != null)
        {
            image.sprite = targetImage.sprite;
            image.preserveAspect = true;
            image.color = targetImage.color;
        }

        float scale = canvas.transform.lossyScale.y;

        for (float t = 0f; t < starFlyDuration; t += Time.unscaledDeltaTime)
        {
            float k = t / starFlyDuration;
            float eased = k * k * (3f - 2f * k);

            // The target is read every frame in case the layout moves.
            Vector3 position = Vector3.Lerp(from, target.position, eased);
            position.y += Mathf.Sin(k * Mathf.PI) * starArcHeight * scale;

            rect.position = position;
            rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, k);
            rect.Rotate(0f, 0f, -540f * Time.unscaledDeltaTime);
            yield return null;
        }

        Destroy(star);
    }
}
