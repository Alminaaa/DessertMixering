using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tip box window: shows the waiting tips and two buttons.
///   Collect     - takes the tips.
///   Collect x2  - shows an ad first, then gives double.
/// The game pauses while it is open.
/// Put it on an always-active object under the Canvas; "panel" is the part that is shown.
/// Made by Tools/Tip Box/Create Tip Collect UI.
/// </summary>
public class TipCollectUI : MonoBehaviour
{
    public static TipCollectUI Instance { get; private set; }

    [Header("References")]
    [SerializeField] private GameObject panel;
    [SerializeField] private GameObject joystickArea;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private Button collectButton;
    [SerializeField] private TMP_Text collectButtonText;
    [SerializeField] private Button doubleButton;
    [SerializeField] private TMP_Text doubleButtonText;
    [SerializeField] private Button closeButton;

    [Header("Sound")]
    [SerializeField] private AudioClip collectSFX;

    [Header("Ad")]
    [Tooltip("Double button multiplier after the ad.")]
    [SerializeField, Min(2)] private int adMultiplier = 2;

    public bool IsOpen { get; private set; }

    private TipBox tipBox;
    private float previousTimeScale = 1f;
    private bool previousJoystickState;
    private bool waitingForAd;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[TipCollectUI] A second TipCollectUI was found and turned off.", this);
            enabled = false;
            return;
        }

        Instance = this;

        if (panel != null)
            panel.SetActive(false);

        if (collectButton != null)
            collectButton.onClick.AddListener(OnCollect);

        if (doubleButton != null)
            doubleButton.onClick.AddListener(OnDouble);

        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool TryOpen(TipBox box)
    {
        if (!isActiveAndEnabled || IsOpen || box == null || panel == null)
            return false;

        tipBox = box;
        IsOpen = true;

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        previousJoystickState = joystickArea != null && joystickArea.activeSelf;
        if (joystickArea != null)
            joystickArea.SetActive(false);

        panel.SetActive(true);
        Refresh();
        return true;
    }

    public void Close()
    {
        if (!IsOpen || waitingForAd)
            return;

        IsOpen = false;
        panel.SetActive(false);

        if (joystickArea != null)
            joystickArea.SetActive(previousJoystickState);

        Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
        tipBox = null;
    }

    private void Refresh()
    {
        int stored = tipBox != null ? tipBox.StoredTips : 0;
        bool hasTips = stored > 0;

        if (amountText != null)
            amountText.text = stored.ToString();

        if (collectButton != null)
            collectButton.interactable = hasTips;

        if (doubleButton != null)
            doubleButton.interactable = hasTips;

        if (collectButtonText != null)
            collectButtonText.text = $"Collect\n{stored}";

        if (doubleButtonText != null)
            doubleButtonText.text = $"x{adMultiplier}\n{stored * adMultiplier}";
    }

    private void OnCollect()
    {
        if (!IsOpen || waitingForAd || tipBox == null)
            return;

        if (tipBox.CollectTips(1) > 0)
            SoundPlayer.Play(collectSFX);

        Close();
    }

    private void OnDouble()
    {
        if (!IsOpen || waitingForAd || tipBox == null || tipBox.StoredTips <= 0)
            return;

        waitingForAd = true;

        AdService.ShowRewarded(watched =>
        {
            waitingForAd = false;

            if (watched && tipBox != null && tipBox.CollectTips(adMultiplier) > 0)
                SoundPlayer.Play(collectSFX);

            Close();
        });
    }
}
