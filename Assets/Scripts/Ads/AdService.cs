using System;
using UnityEngine;

/// <summary>
/// One place for rewarded ads. For now it shows FakeAdPanel.
/// When a real ad SDK (AdMob, Unity Ads, ...) is added, only this file changes.
///
/// Usage: AdService.ShowRewarded(watched => { if (watched) GiveReward(); });
/// </summary>
public static class AdService
{
    public static bool IsShowing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => IsShowing = false;

    /// <summary>Shows a rewarded ad. onFinished(true) when the player may get the reward.</summary>
    public static void ShowRewarded(Action<bool> onFinished)
    {
        if (IsShowing)
            return;

        FakeAdPanel panel = FakeAdPanel.Instance;

        if (panel == null)
        {
            Debug.LogWarning("[AdService] No FakeAdPanel in the scene. Reward given without an ad.");
            onFinished?.Invoke(true);
            return;
        }

        IsShowing = true;
        panel.Show(watched =>
        {
            IsShowing = false;
            onFinished?.Invoke(watched);
        });
    }
}
