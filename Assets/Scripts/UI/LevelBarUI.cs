using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Level bar at the top of the screen: a star with the player level and a bar with "done / needed".
///
/// - Left number = tasks claimed in this level, right number = tasks of the current quest group.
/// - Claiming a task fills the bar a little.
/// - On level up the bar fills to the end, the star pops, then the bar starts again from 0
///   with the new level number.
/// - After the last group the bar stays full and shows "MAX".
///
/// The fill works without a sprite: "Fill" is a child of the bar whose right edge is moved.
/// Set the Fill's anchors to stretch (Alt + stretch preset) with all offsets 0.
///
/// Put this on the LevelBar object under Canvas > SafeAreaPanel.
/// </summary>
public class LevelBarUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Text in the middle of the star (player level).")]
    [SerializeField] private TMP_Text levelText;

    [Tooltip("Text on the bar, e.g. '3/6'.")]
    [SerializeField] private TMP_Text progressText;

    [Tooltip("The fill of the bar (child of the bar background, anchors stretched).")]
    [SerializeField] private RectTransform fill;

    [Tooltip("The star. It pops on level up. Later the quest stars fly to it.")]
    [SerializeField] private RectTransform star;

    [Header("Animation")]
    [Tooltip("How fast the fill moves (bar widths per second).")]
    [SerializeField, Min(0.1f)] private float fillSpeed = 2f;

    [Tooltip("How much the star grows when the level goes up.")]
    [SerializeField, Min(1f)] private float starPopScale = 1.4f;

    [SerializeField, Min(0.05f)] private float starPopDuration = 0.35f;

    [Tooltip("Seconds the full bar is shown before it starts again from 0.")]
    [SerializeField, Min(0f)] private float fullBarHold = 0.3f;

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip levelUpSFX;

    /// <summary>The star, so the quest button can send flying stars to it (next step).</summary>
    public RectTransform Star => star;

    private QuestManager quests;
    private float shownFill;
    private float targetFill;
    private bool playingLevelUp;
    private Vector3 starBaseScale = Vector3.one;

    private void Awake()
    {
        if (star != null)
            starBaseScale = star.localScale;

        if (levelText == null || progressText == null || fill == null)
            Debug.LogError($"[LevelBarUI] {name}: Level Text, Progress Text or Fill is not set.", this);

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (quests != null)
        {
            quests.Changed -= OnQuestsChanged;
            quests.GroupCompleted -= OnGroupCompleted;
        }
    }

    private void OnGameLoaded()
    {
        quests = QuestManager.Instance;

        if (quests == null)
        {
            Debug.LogWarning("[LevelBarUI] No QuestManager in the scene. The level bar is hidden.", this);
            gameObject.SetActive(false);
            return;
        }

        quests.Changed += OnQuestsChanged;
        quests.GroupCompleted += OnGroupCompleted;

        ShowCurrent(true);
    }

    private void Update()
    {
        if (fill == null || Mathf.Approximately(shownFill, targetFill))
            return;

        shownFill = Mathf.MoveTowards(shownFill, targetFill, fillSpeed * Time.unscaledDeltaTime);
        SetFill(shownFill);
    }

    // ---------------------------------------------------------------- Quest events

    private void OnQuestsChanged()
    {
        if (!playingLevelUp)
            ShowCurrent(false);
    }

    private void OnGroupCompleted(QuestGroup group, int newLevel)
    {
        int finishedTasks = group != null ? group.TaskCount : 0;

        StopAllCoroutines();
        StartCoroutine(LevelUpRoutine(newLevel - 1, finishedTasks));
    }

    private IEnumerator LevelUpRoutine(int oldLevel, int finishedTasks)
    {
        playingLevelUp = true;

        // 1. The old level with a full bar.
        SetTexts(oldLevel.ToString(), $"{finishedTasks}/{finishedTasks}");
        targetFill = 1f;

        while (shownFill < 1f)
            yield return null;

        yield return new WaitForSecondsRealtime(fullBarHold);

        // 2. New level number with a pop of the star.
        SoundPlayer.Play(levelUpSFX);

        if (levelText != null && quests != null)
            levelText.text = quests.Level.ToString();

        yield return StarPop();

        // 3. Empty bar for the new level.
        playingLevelUp = false;
        ShowCurrent(true);
    }

    private IEnumerator StarPop()
    {
        if (star == null)
            yield break;

        float half = starPopDuration * 0.5f;

        for (float t = 0f; t < starPopDuration; t += Time.unscaledDeltaTime)
        {
            float k = t < half ? t / half : 1f - (t - half) / half;
            star.localScale = starBaseScale * Mathf.Lerp(1f, starPopScale, k);
            yield return null;
        }

        star.localScale = starBaseScale;
    }

    // ---------------------------------------------------------------- Display

    private void ShowCurrent(bool instant)
    {
        if (quests == null)
            return;

        if (quests.AllGroupsDone)
        {
            SetTexts(quests.Level.ToString(), "MAX");
            targetFill = 1f;
        }
        else
        {
            int done = quests.StarsInLevel;
            int needed = Mathf.Max(1, quests.StarsRequired);

            SetTexts(quests.Level.ToString(), $"{done}/{quests.StarsRequired}");
            targetFill = Mathf.Clamp01((float)done / needed);
        }

        if (instant)
        {
            shownFill = targetFill;
            SetFill(shownFill);
        }
    }

    private void SetTexts(string level, string progress)
    {
        if (levelText != null)
            levelText.text = level;

        if (progressText != null)
            progressText.text = progress;
    }

    private void SetFill(float amount)
    {
        if (fill == null)
            return;

        fill.anchorMin = new Vector2(0f, fill.anchorMin.y);
        fill.anchorMax = new Vector2(Mathf.Clamp01(amount), fill.anchorMax.y);
    }
}
