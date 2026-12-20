using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Level up moment: the screen darkens (50%), confetti falls and "Level X!" appears
/// in the middle. After 2 seconds the screen goes back to normal.
/// It builds its own UI on the given canvas, so nothing else has to be set up.
///
/// Put this on any scene object (e.g. QuestManager) and drag the main Canvas into "Canvas".
/// </summary>
public class LevelUpPopupUI : MonoBehaviour
{
    [Tooltip("The main screen canvas (Screen Space - Overlay).")]
    [SerializeField] private Canvas canvas;

    [Header("Timing")]
    [SerializeField, Min(0.5f)] private float duration = 2f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.3f;

    [Header("Look")]
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.5f;
    [Tooltip("{0} is the new level.")]
    [SerializeField] private string messageFormat = "Level {0}!";
    [SerializeField] private float fontSize = 130f;
    [SerializeField] private Color textColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Header("Confetti")]
    [SerializeField, Min(0)] private int confettiCount = 80;
    [SerializeField] private Vector2 confettiSize = new Vector2(18f, 30f);
    [SerializeField] private Color[] confettiColors =
    {
        new Color(1f, 0.35f, 0.35f), new Color(1f, 0.8f, 0.2f), new Color(0.35f, 0.85f, 0.45f),
        new Color(0.35f, 0.6f, 1f), new Color(0.85f, 0.45f, 1f), Color.white
    };

    [Header("Effects (Optional)")]
    [SerializeField] private AudioClip levelUpSFX;

    private RectTransform root;
    private CanvasGroup group;
    private TextMeshProUGUI message;
    private RectTransform confettiRoot;
    private QuestManager quests;

    private struct Piece
    {
        public RectTransform rect;
        public Vector2 velocity;
        public float spin;
    }

    private readonly List<Piece> pieces = new List<Piece>();

    private void Awake()
    {
        if (canvas == null)
        {
            Debug.LogError($"[LevelUpPopupUI] {name}: Canvas is not set.", this);
            enabled = false;
            return;
        }

        Build();
        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (quests != null)
            quests.GroupCompleted -= OnGroupCompleted;
    }

    private void OnGameLoaded()
    {
        quests = QuestManager.Instance;

        if (quests != null)
            quests.GroupCompleted += OnGroupCompleted;
    }

    private void OnGroupCompleted(QuestGroup group, int newLevel)
    {
        StopAllCoroutines();
        StartCoroutine(ShowRoutine(newLevel));
    }

    // ---------------------------------------------------------------- Show

    private IEnumerator ShowRoutine(int level)
    {
        ClearPieces();

        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        group.alpha = 1f;
        message.text = string.Format(messageFormat, level);
        SoundPlayer.Play(levelUpSFX);

        SpawnConfetti();

        float height = root.rect.height;

        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;

            // Text pops in during the first 0.3 s.
            float pop = Mathf.Clamp01(t / 0.3f);
            float scale = pop < 1f ? Mathf.Lerp(0.3f, 1.15f, pop) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.3f) / 0.2f));
            message.rectTransform.localScale = Vector3.one * scale;

            for (int i = 0; i < pieces.Count; i++)
            {
                Piece piece = pieces[i];
                piece.velocity.y -= 900f * dt;
                piece.velocity.x *= 1f - 0.8f * dt;
                piece.rect.anchoredPosition += piece.velocity * dt;
                piece.rect.Rotate(0f, 0f, piece.spin * dt);
                pieces[i] = piece;
            }

            // Fade out at the end.
            float left = duration - t;
            if (left < fadeOutTime)
                group.alpha = Mathf.Clamp01(left / fadeOutTime);

            if (height <= 0f)
                height = root.rect.height;

            yield return null;
        }

        ClearPieces();
        root.gameObject.SetActive(false);
    }

    private void SpawnConfetti()
    {
        Rect area = root.rect;

        for (int i = 0; i < confettiCount; i++)
        {
            GameObject go = new GameObject("Confetti", typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(confettiRoot, false);
            rect.sizeDelta = confettiSize * Random.Range(0.7f, 1.2f);
            rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

            // Bursts from the lower middle of the screen, then falls down.
            rect.anchoredPosition = new Vector2(Random.Range(-0.15f, 0.15f) * area.width, -0.1f * area.height);

            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            image.color = confettiColors != null && confettiColors.Length > 0
                ? confettiColors[Random.Range(0, confettiColors.Length)]
                : Color.white;

            float angle = Random.Range(60f, 120f) * Mathf.Deg2Rad;
            float speed = Random.Range(0.9f, 1.5f) * area.height;

            pieces.Add(new Piece
            {
                rect = rect,
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                spin = Random.Range(-720f, 720f)
            });
        }
    }

    private void ClearPieces()
    {
        foreach (Piece piece in pieces)
        {
            if (piece.rect != null)
                Destroy(piece.rect.gameObject);
        }

        pieces.Clear();
    }

    // ---------------------------------------------------------------- Build

    private void Build()
    {
        GameObject rootObject = new GameObject("LevelUpPopup", typeof(RectTransform), typeof(CanvasGroup));
        rootObject.layer = canvas.gameObject.layer;
        root = (RectTransform)rootObject.transform;
        root.SetParent(canvas.transform, false);
        Stretch(root);

        group = rootObject.GetComponent<CanvasGroup>();
        group.blocksRaycasts = true;   // Taps during the moment do nothing.
        group.interactable = false;

        RectTransform dim = NewChild("Dim");
        Image dimImage = dim.gameObject.AddComponent<Image>();
        dimImage.color = new Color(0f, 0f, 0f, dimAlpha);

        confettiRoot = NewChild("Confetti");

        RectTransform textRect = NewChild("Message");
        message = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        message.alignment = TextAlignmentOptions.Center;
        message.fontSize = fontSize;
        message.fontStyle = FontStyles.Bold;
        message.color = textColor;
        message.raycastTarget = false;
        message.outlineWidth = 0.2f;
        message.outlineColor = new Color32(60, 30, 0, 255);

        rootObject.SetActive(false);
    }

    private RectTransform NewChild(string childName)
    {
        GameObject go = new GameObject(childName, typeof(RectTransform));
        go.layer = root.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(root, false);
        Stretch(rect);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
