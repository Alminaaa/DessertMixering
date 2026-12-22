using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Stand-in for a real ad: a dark screen with "AD" text. The close button in the
/// top right appears after Ad Duration seconds, like a real rewarded ad.
/// Works while the game is paused (uses unscaled time).
/// Put it on an always-active object under the Canvas; "panel" is the part that is shown.
/// </summary>
public class FakeAdPanel : MonoBehaviour
{
    public static FakeAdPanel Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text countdownText;

    [Tooltip("Seconds before the close button appears.")]
    [SerializeField, Min(0f)] private float adDuration = 1.5f;

    private Action<bool> onFinished;
    private float timer;
    private bool showing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;

        if (panel != null)
            panel.SetActive(false);

        if (closeButton != null)
            closeButton.onClick.AddListener(OnClose);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void Show(Action<bool> finished)
    {
        onFinished = finished;
        timer = adDuration;
        showing = true;

        // Draw above every other window.
        transform.SetAsLastSibling();

        if (panel != null)
            panel.SetActive(true);

        UpdateCountdown();
    }

    private void Update()
    {
        if (!showing || timer <= 0f)
            return;

        timer -= Time.unscaledDeltaTime;
        UpdateCountdown();
    }

    private void UpdateCountdown()
    {
        bool canClose = timer <= 0f;

        if (closeButton != null)
            closeButton.gameObject.SetActive(canClose);

        if (countdownText != null)
            countdownText.text = canClose ? "Reward ready!" : Mathf.CeilToInt(timer).ToString();
    }

    private void OnClose()
    {
        if (!showing || timer > 0f)
            return;

        showing = false;

        if (panel != null)
            panel.SetActive(false);

        Action<bool> callback = onFinished;
        onFinished = null;
        callback?.Invoke(true);
    }
}
