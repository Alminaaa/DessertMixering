using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Loading screen of the LoadingScene (first scene in the build).
/// Loads the gameplay scene in the background, fills the bar smoothly
/// (at least minDuration seconds), then switches scenes and fades out on top
/// of the new scene. Taps are blocked while it is visible.
/// Put it on the root object of the loading canvas.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string sceneToLoad = "GameplayScene";

    [Header("Timing")]
    [Tooltip("The bar takes at least this long to fill, even if loading is faster.")]
    [SerializeField, Min(0f)] private float minDuration = 2f;
    [Tooltip("Max bar change per second, keeps the bar smooth when loading jumps.")]
    [SerializeField, Min(0.1f)] private float fillSpeed = 1.5f;
    [Tooltip("How long the full bar stays before the game opens.")]
    [SerializeField, Min(0f)] private float holdAtFull = 0.2f;
    [SerializeField, Min(0f)] private float fadeDuration = 0.4f;

    [Header("References")]
    [SerializeField] private LoadingBar bar;
    [SerializeField] private TMP_Text loadingText;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Text")]
    [SerializeField] private string baseText = "Loading";
    [SerializeField, Min(0.05f)] private float dotInterval = 0.4f;

    private float dotTimer;
    private int dotCount = 1;

    private IEnumerator Start()
    {
        // Stays alive through the scene switch so it can fade out over the game.
        DontDestroyOnLoad(gameObject);

        UpdateDots();

        if (bar != null)
            bar.SetProgress(0f);

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneToLoad);

        if (op == null)
        {
            Debug.LogError($"[LoadingScreen] Scene '{sceneToLoad}' could not be loaded. Is it in the Build Profiles scene list?");
            yield break;
        }

        op.allowSceneActivation = false;

        float elapsed = 0f;
        float shown = 0f;

        while (shown < 1f)
        {
            elapsed += Time.unscaledDeltaTime;

            // Unity reports 0.9 when loading is done and waiting for activation.
            float real = Mathf.Clamp01(op.progress / 0.9f);
            float timeCap = minDuration > 0f ? Mathf.Clamp01(elapsed / minDuration) : 1f;
            float target = Mathf.Min(real, timeCap);

            shown = Mathf.MoveTowards(shown, target, fillSpeed * Time.unscaledDeltaTime);

            if (bar != null)
                bar.SetProgress(shown);

            yield return null;
        }

        if (holdAtFull > 0f)
            yield return new WaitForSecondsRealtime(holdAtFull);

        op.allowSceneActivation = true;

        while (!op.isDone)
            yield return null;

        if (canvasGroup != null && fadeDuration > 0f)
        {
            float t = 0f;

            while (t < fadeDuration)
            {
                t += Time.unscaledDeltaTime;
                canvasGroup.alpha = 1f - Mathf.Clamp01(t / fadeDuration);
                yield return null;
            }
        }

        Destroy(gameObject);
    }

    private void Update()
    {
        dotTimer += Time.unscaledDeltaTime;

        if (dotTimer < dotInterval)
            return;

        dotTimer -= dotInterval;
        dotCount = dotCount % 3 + 1;
        UpdateDots();
    }

    private void UpdateDots()
    {
        if (loadingText == null)
            return;

        // Hidden dots keep the text width the same, so the word does not jump.
        string shownDots = new string('.', dotCount);
        string hiddenDots = new string('.', 3 - dotCount);
        loadingText.text = hiddenDots.Length > 0
            ? $"{baseText}{shownDots}<alpha=#00>{hiddenDots}"
            : $"{baseText}{shownDots}";
    }
}
