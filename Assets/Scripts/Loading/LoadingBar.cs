using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loading bar where the milk slides in from the left inside the bar shape.
///
/// Setup (made by Tools/Loading/Create Loading Scene):
///   Bar  (Image = empty bar art, Mask, this script)
///     Fill (Image = milk art, same canvas size as the bar art)
///     Tail (Image, filled by code)
///
/// The milk art is drawn only part of the way, so it slides right as progress
/// grows; the splash stays at the front. The bar's Mask hides what is outside.
/// When the milk has moved right, Tail fills the gap on the left with a
/// stretched thin slice of the milk art.
///
/// The layout values are fractions (0-1) of the art width. Both pictures must be
/// drawn on the same canvas size, lined up with each other.
/// Use Preview Progress in edit mode to check the look (Tail shows only in Play).
/// </summary>
[ExecuteAlways]
public class LoadingBar : MonoBehaviour
{
    [SerializeField] private Image fill;
    [SerializeField] private Image tail;

    [Header("Art layout (0-1 across the art width)")]
    [Tooltip("Left inner edge of the bar. The splash starts here at 0%.")]
    [SerializeField, Range(0f, 1f)] private float barStart = 0.047f;
    [Tooltip("Where the splash ends at 100%.")]
    [SerializeField, Range(0f, 1f)] private float barEnd = 0.96f;
    [Tooltip("Right end of the splash in the milk art.")]
    [SerializeField, Range(0f, 1f)] private float fillTip = 0.782f;
    [Tooltip("Where the milk starts in the milk art (left of it is only the dark edge).")]
    [SerializeField, Range(0f, 1f)] private float milkStart = 0.17f;
    [Tooltip("Thin slice of the milk art that is stretched to fill the gap on the left.")]
    [SerializeField, Range(0f, 1f)] private float tailSample = 0.25f;

    [Header("Edit mode only")]
    [SerializeField, Range(0f, 1f)] private float previewProgress = 0.5f;

    private float progress;
    private Sprite tailSource;
    private float tailSourceSample = -1f;
    private Sprite tailSprite;

    public void SetProgress(float value)
    {
        progress = Mathf.Clamp01(value);
        Apply();
    }

    private void OnEnable()
    {
        Apply();
    }

    private void Update()
    {
        if (!Application.isPlaying)
            Apply();
    }

    private void OnDestroy()
    {
        DestroyTailSprite();
    }

    private void Apply()
    {
        if (fill == null)
            return;

        float p = Application.isPlaying ? progress : previewProgress;
        float width = ((RectTransform)transform).rect.width;

        float tip = Mathf.Lerp(barStart, barEnd, p);
        float shift = tip - fillTip;
        Vector2 offset = new Vector2(shift * width, 0f);

        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = offset;
        fillRect.offsetMax = offset;

        if (tail == null)
            return;

        // The tail sprite is made by code; only in Play so the scene is not changed.
        if (!Application.isPlaying)
        {
            tail.enabled = false;
            return;
        }

        UpdateTailSprite();

        float right = milkStart + shift + 0.01f;
        bool show = tail.sprite != null && right > barStart + 0.001f;
        tail.enabled = show;

        if (!show)
            return;

        RectTransform tailRect = tail.rectTransform;
        tailRect.anchorMin = new Vector2(barStart, 0f);
        tailRect.anchorMax = new Vector2(right, 1f);
        tailRect.offsetMin = Vector2.zero;
        tailRect.offsetMax = Vector2.zero;
    }

    private void UpdateTailSprite()
    {
        Sprite source = fill.sprite;

        if (source == tailSource && Mathf.Approximately(tailSourceSample, tailSample) && tailSprite != null)
        {
            if (tail.sprite != tailSprite)
                tail.sprite = tailSprite;
            return;
        }

        DestroyTailSprite();
        tailSource = source;
        tailSourceSample = tailSample;

        if (source == null)
        {
            tail.sprite = null;
            return;
        }

        Rect r = source.rect;
        float x = r.x + Mathf.Clamp(tailSample * r.width, 0f, r.width - 2f);

        tailSprite = Sprite.Create(source.texture, new Rect(x, r.y, 2f, r.height),
            new Vector2(0.5f, 0.5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        tailSprite.name = "LoadingBarTail";
        tailSprite.hideFlags = HideFlags.DontSave;
        tail.sprite = tailSprite;
    }

    private void DestroyTailSprite()
    {
        if (tailSprite == null)
            return;

        if (Application.isPlaying)
            Destroy(tailSprite);
        else
            DestroyImmediate(tailSprite);

        tailSprite = null;
    }
}
