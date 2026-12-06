using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A small bar above the player's head, used by anything that takes a moment:
/// taking a payment, opening an upgrade menu, ...
/// Only the system that showed the bar can hide it, so two systems never fight over it.
///
/// Put this on a small World Space canvas that is a child of the Player.
/// The object must stay active: the bar is hidden by turning the Canvas off.
/// </summary>
[RequireComponent(typeof(Canvas))]
public class PlayerProgressBar : MonoBehaviour
{
    [Tooltip("Image with Image Type = Filled.")]
    [SerializeField] private Image fill;

    public static PlayerProgressBar Instance { get; private set; }

    private Canvas canvas;
    private object owner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
        canvas = GetComponent<Canvas>();
        canvas.enabled = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Shows the bar at 0..1. "requester" is the system using it (usually "this").</summary>
    public void Show(object requester, float progress01)
    {
        owner = requester;
        canvas.enabled = true;

        if (fill != null)
            fill.fillAmount = Mathf.Clamp01(progress01);
    }

    /// <summary>Hides the bar, but only if "requester" is the one that showed it.</summary>
    public void Hide(object requester)
    {
        if (owner != requester)
            return;

        owner = null;
        canvas.enabled = false;
    }
}
