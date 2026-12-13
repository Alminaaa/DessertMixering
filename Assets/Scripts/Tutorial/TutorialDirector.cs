using System.Collections;
using UnityEngine;

/// <summary>
/// Runs the camera moments of the tutorial (storyboard 1-2-3).
/// The tutorial tasks themselves come from the tutorial quest group.
///
/// 1. Game start: the camera shows the player, then the mixer on the ground, then comes back.
/// 2. Mixer picked up: the oven unlock zone appears and the camera shows it.
/// 3. Oven unlocked: the stand unlock zone appears and the camera shows it.
/// 4. Stand unlocked: the camera shows the dessert area.
/// After that the tasks lead on (bake, place, sell) and the tutorial ends with a level up.
///
/// The oven and stand unlock zones need "Visible At Start" OFF: this script reveals them.
/// Put this on its own scene object (only one in the scene).
/// </summary>
public class TutorialDirector : MonoBehaviour
{
    [Header("Tutorial Objects")]
    [SerializeField] private MixerPickup mixer;
    [SerializeField] private UnlockZone ovenZone;
    [SerializeField] private UnlockZone counterZone;

    [Tooltip("The area where the first desserts walk (an EnemyArea object, or any point).")]
    [SerializeField] private Transform dessertArea;

    [Header("Camera")]
    [Tooltip("Seconds the camera stays on the player before showing the mixer.")]
    [SerializeField, Min(0f)] private float startDelay = 1f;

    [SerializeField, Min(0.05f)] private float moveDuration = 1f;
    [SerializeField, Min(0f)] private float holdDuration = 2f;

    [Tooltip("0.15 = the camera comes 15% closer.")]
    [SerializeField, Range(0f, 0.5f)] private float zoomIn = 0.15f;

    [Header("Texts")]
    [Tooltip("Shown in the tutorial task bar until the mixer is picked up.")]
    [SerializeField] private string pickMixerText = "Pick up the mixer";

    public static TutorialDirector Instance { get; private set; }

    /// <summary>Text the tutorial task bar shows instead of the quest task (null = use the quest task).</summary>
    public string OverrideTaskText => mixer != null && !mixer.IsPicked ? pickMixerText : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;

        if (mixer != null)
            mixer.Picked += OnMixerPicked;

        if (ovenZone != null)
            ovenZone.Unlocked += OnOvenUnlocked;

        if (counterZone != null)
            counterZone.Unlocked += OnCounterUnlocked;

        SaveManager.Loaded += OnGameLoaded;
    }

    private void OnDestroy()
    {
        SaveManager.Loaded -= OnGameLoaded;

        if (mixer != null)
            mixer.Picked -= OnMixerPicked;

        if (ovenZone != null)
            ovenZone.Unlocked -= OnOvenUnlocked;

        if (counterZone != null)
            counterZone.Unlocked -= OnCounterUnlocked;

        if (Instance == this)
            Instance = null;
    }

    private void OnGameLoaded()
    {
        // Bring the zones in line with the saved progress, without camera moves.
        if (mixer == null || mixer.IsPicked)
            RevealQuietly(ovenZone);

        if (ovenZone == null || ovenZone.CurrentState == UnlockZone.State.Unlocked)
            RevealQuietly(counterZone);

        WarnIfVisibleTooEarly();

        if (mixer != null && !mixer.IsPicked)
            StartCoroutine(IntroRoutine());
    }

    private IEnumerator IntroRoutine()
    {
        yield return new WaitForSeconds(startDelay);

        if (mixer != null && !mixer.IsPicked)
            Show(mixer.transform.position);
    }

    // ---------------------------------------------------------------- Steps

    private void OnMixerPicked()
    {
        if (ovenZone != null && ovenZone.CurrentState == UnlockZone.State.Hidden)
        {
            ovenZone.Reveal(false);
            Show(ovenZone.transform.position);
        }
    }

    private void OnOvenUnlocked(UnlockZone zone)
    {
        if (counterZone != null && counterZone.CurrentState == UnlockZone.State.Hidden)
        {
            counterZone.Reveal(false);
            Show(counterZone.transform.position);
        }
    }

    private void OnCounterUnlocked(UnlockZone zone)
    {
        if (dessertArea == null)
            return;

        EnemyArea area = dessertArea.GetComponent<EnemyArea>();
        Show(area != null ? area.Bounds.center : dessertArea.position);
    }

    // ---------------------------------------------------------------- Helpers

    private void Show(Vector3 position)
    {
        if (CameraDirector.Instance != null)
            CameraDirector.Instance.Focus(position, moveDuration, holdDuration, zoomIn);
    }

    private static void RevealQuietly(UnlockZone zone)
    {
        if (zone != null && zone.CurrentState == UnlockZone.State.Hidden)
            zone.Reveal(false);
    }

    private void WarnIfVisibleTooEarly()
    {
        if (mixer != null && !mixer.IsPicked && ovenZone != null && ovenZone.CurrentState == UnlockZone.State.Visible)
            Debug.LogWarning($"[Tutorial] '{ovenZone.name}' is visible before the mixer is picked up. Turn its 'Visible At Start' OFF.", ovenZone);
    }
}
