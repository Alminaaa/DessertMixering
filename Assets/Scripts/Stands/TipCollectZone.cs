using UnityEngine;

/// <summary>
/// Walk into this circle next to the tip box to open the tip collect window.
/// Opens once per visit: leave the circle and come back to open it again.
/// Put it on a child of the TipBox with an InteractionZone and a CircleCollider2D.
/// </summary>
[RequireComponent(typeof(InteractionZone))]
public class TipCollectZone : MonoBehaviour
{
    [SerializeField] private InteractionZone zone;
    [SerializeField] private TipBox tipBox;

    private bool openedThisVisit;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (tipBox == null)
            tipBox = GetComponentInParent<TipBox>();
    }

    private void Update()
    {
        if (zone == null || !zone.IsPlayerInside)
        {
            openedThisVisit = false;
            return;
        }

        if (openedThisVisit || tipBox == null || !tipBox.IsAvailable)
            return;

        TipCollectUI ui = TipCollectUI.Instance;

        if (ui == null || ui.IsOpen || Time.timeScale <= 0f)
            return;

        if (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)
            return;

        if (BusinessUpgradeUI.Instance != null && BusinessUpgradeUI.Instance.IsOpen)
            return;

        openedThisVisit = ui.TryOpen(tipBox);
    }

    private void OnDisable()
    {
        openedThisVisit = false;
    }
}
