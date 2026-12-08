
using System;
using UnityEngine;

/// <summary>
/// Opens a stand upgrade interaction after the player
/// stays inside the zone for a short time.
///
/// Uses the existing PlayerProgressBar to display
/// interaction progress.
///
/// The player must leave the zone before it can
/// trigger another upgrade interaction.
///
/// Put this on the UpgradeZone child of an oven.
/// </summary>
[RequireComponent(typeof(InteractionZone))]
public class StandUpgradeZone : MonoBehaviour
{
    [Header("References (auto-filled if empty)")]

    [SerializeField] private InteractionZone zone;

    [SerializeField] private StandUpgrade standUpgrade;

    [Header("Interaction")]

    [Tooltip("Seconds the player must stay inside to open the menu.")]
    [SerializeField, Min(0.05f)]
    private float holdDuration = 1f;

    [Header("Feedback")]

    [Tooltip("Shows the existing progress bar above the player.")]
    [SerializeField] private bool showProgressBar = true;

    public StandUpgrade Stand => standUpgrade;

    public float HoldDuration =>
        Mathf.Max(0.05f, holdDuration);

    public bool IsPlayerInside =>
        zone != null && zone.IsPlayerInside;

    public bool HasTriggered { get; private set; }

    public bool IsHolding =>
        IsPlayerInside &&
        !HasTriggered &&
        standUpgrade != null &&
        standUpgrade.isActiveAndEnabled;

    /// <summary>
    /// Current interaction progress, from 0 to 1.
    /// </summary>
    public float HoldProgress01 =>
        IsPlayerInside
            ? Mathf.Clamp01(
                zone.TimeInside / HoldDuration)
            : 0f;

    /// <summary>
    /// Fired once when the player completes the interaction.
    /// The upgrade menu subscribes to this event.
    /// </summary>
    public event Action<StandUpgrade> UpgradeRequested;

    private bool showingBar;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (standUpgrade == null)
        {
            standUpgrade =
                GetComponentInParent<StandUpgrade>();
        }

        if (standUpgrade == null)
        {
            Debug.LogError(
                $"[StandUpgradeZone] {name}: " +
                "No StandUpgrade found in parent.",
                this);
        }
    }

    private void Update()
    {
        if (zone == null)
        {
            HideBar();
            return;
        }

        // Leaving the zone allows another interaction.
        if (!zone.IsPlayerInside)
        {
            HasTriggered = false;

            HideBar();

            return;
        }

        // Do not show the progress bar after triggering,
        // or when the stand is unavailable.
        if (!IsHolding)
        {
            HideBar();
            return;
        }

        float progress = HoldProgress01;

        ShowBar(progress);

        // Wait until the player completes the hold.
        if (zone.TimeInside < HoldDuration)
            return;

        // Trigger only once per visit.
        HasTriggered = true;

        HideBar();

        RequestUpgrade();
    }

    // ------------------------------------------------ Interaction

    /// <summary>
    /// Requests the upgrade menu for this specific stand.
    /// Does not purchase an upgrade automatically.
    /// </summary>
    private void RequestUpgrade()
    {
        if (standUpgrade == null)
            return;

#if UNITY_EDITOR
        string standName = standUpgrade.Data != null
            ? standUpgrade.Data.standName
            : standUpgrade.name;

        Debug.Log(
            $"[StandUpgradeZone] Open Upgrade Menu: " +
            $"{standName}",
            this);
#endif

        UpgradeRequested?.Invoke(standUpgrade);
    }

    // ------------------------------------------------ Progress bar

    private void ShowBar(float progress)
    {
        if (!showProgressBar ||
            PlayerProgressBar.Instance == null)
        {
            HideBar();
            return;
        }

        PlayerProgressBar.Instance.Show(
            this,
            progress);

        showingBar = true;
    }

    private void HideBar()
    {
        if (!showingBar)
            return;

        showingBar = false;

        if (PlayerProgressBar.Instance != null)
        {
            PlayerProgressBar.Instance.Hide(this);
        }
    }

    private void OnDisable()
    {
        HasTriggered = false;

        HideBar();
    }
}
