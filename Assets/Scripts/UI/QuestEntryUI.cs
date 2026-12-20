using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One task in the quest list: icon, description, progress bar and the claim button.
/// - Not finished: grey claim button (cannot be tapped) and a hint button.
/// - Finished: green claim button. Tapping it sends a star to the level bar.
/// - Claimed: the description is crossed out and the task moves to the bottom of the list.
/// The quest list creates these from the QuestEntry prefab.
/// </summary>
public class QuestEntryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rewardText;
    [SerializeField] private TMP_Text progressText;

    [Tooltip("Fill of the progress bar (anchors stretched, the right edge is moved).")]
    [SerializeField] private RectTransform progressFill;

    [SerializeField] private Button claimButton;
    [SerializeField] private Image claimButtonImage;
    [SerializeField] private TMP_Text claimButtonText;

    [Tooltip("Moves the camera to where the task happens. Shown only for unfinished tasks.")]
    [SerializeField] private Button hintButton;

    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Look")]
    [Tooltip("Used when there are no button sprites below.")]
    [SerializeField] private Color claimLockedColor = new Color(0.6f, 0.6f, 0.6f, 1f);
    [SerializeField] private Color claimReadyColor = new Color(0.22f, 0.68f, 0.3f, 1f);

    [Tooltip("Optional art: the claim button before and after the task is finished. When set, colors are not used.")]
    [SerializeField] private Sprite claimLockedSprite;
    [SerializeField] private Sprite claimReadySprite;
    [SerializeField, Range(0f, 1f)] private float claimedAlpha = 0.5f;

    /// <summary>Where the star starts when this task is claimed.</summary>
    public RectTransform ClaimButtonRect => claimButton != null ? (RectTransform)claimButton.transform : (RectTransform)transform;

    private Action claimAction;
    private Action hintAction;

    private void Awake()
    {
        if (claimButton != null)
            claimButton.onClick.AddListener(() => claimAction?.Invoke());

        if (hintButton != null)
            hintButton.onClick.AddListener(() => hintAction?.Invoke());
    }

    public void Show(QuestTask task, bool isClaimed, bool isComplete, long progress, int target, Action onClaim, Action onHint)
    {
        claimAction = onClaim;
        hintAction = onHint;

        if (descriptionText != null)
        {
            descriptionText.text = task.description;
            descriptionText.fontStyle = isClaimed
                ? (descriptionText.fontStyle | FontStyles.Strikethrough)
                : (descriptionText.fontStyle & ~FontStyles.Strikethrough);
        }

        if (rewardText != null)
            rewardText.text = task.rewardMoney > 0 ? $"+1 star, +{task.rewardMoney} money" : "+1 star";

        if (icon != null)
        {
            icon.sprite = task.icon;
            icon.enabled = task.icon != null;
        }

        float amount = target > 0 ? Mathf.Clamp01((float)progress / target) : 0f;

        if (isClaimed || isComplete)
            amount = 1f;

        if (progressFill != null)
        {
            Image fillImage = progressFill.GetComponent<Image>();

            if (fillImage != null && fillImage.type == Image.Type.Filled)
            {
                // Art bars are cut, not squeezed.
                fillImage.fillAmount = amount;
            }
            else
            {
                progressFill.anchorMin = new Vector2(0f, progressFill.anchorMin.y);
                progressFill.anchorMax = new Vector2(amount, progressFill.anchorMax.y);
            }
        }

        if (progressText != null)
            progressText.text = isClaimed ? "Done" : $"{Mathf.Min(progress, target)}/{target}";

        bool canClaim = isComplete && !isClaimed;

        if (claimButton != null)
        {
            claimButton.gameObject.SetActive(!isClaimed);
            claimButton.interactable = canClaim;
        }

        if (claimButtonImage != null)
        {
            if (claimReadySprite != null && claimLockedSprite != null)
            {
                claimButtonImage.sprite = canClaim ? claimReadySprite : claimLockedSprite;
                claimButtonImage.color = Color.white;
            }
            else
            {
                claimButtonImage.color = canClaim ? claimReadyColor : claimLockedColor;
            }
        }

        if (claimButtonText != null)
            claimButtonText.text = "Claim";

        if (hintButton != null)
            hintButton.gameObject.SetActive(!isClaimed && !isComplete && onHint != null);

        if (canvasGroup != null)
            canvasGroup.alpha = isClaimed ? claimedAlpha : 1f;
    }
}
