using UnityEngine;

[RequireComponent(typeof(InteractionZone))]
public class StandUpgradeZone : MonoBehaviour
{
    [SerializeField] private InteractionZone zone;
    [SerializeField] private StandUpgrade standUpgrade;

    // Preserve the existing API used by other gameplay scripts.
    public StandUpgrade Stand => standUpgrade;
    public bool IsPlayerInside => zone != null && zone.IsPlayerInside;

    private bool openedThisVisit;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (standUpgrade == null)
            standUpgrade = GetComponentInParent<StandUpgrade>();
    }

    private void Update()
    {
        BusinessUpgradeUI ui = BusinessUpgradeUI.Instance;

        if (!IsPlayerInside)
        {
            openedThisVisit = false;
            if (ui != null)
                ui.CloseFor(zone);
            return;
        }

        if (!openedThisVisit && ui != null && standUpgrade != null)
            openedThisVisit = ui.TryOpen(zone, standUpgrade);
    }

    private void OnDisable()
    {
        openedThisVisit = false;
        if (BusinessUpgradeUI.Instance != null)
            BusinessUpgradeUI.Instance.CloseFor(zone);
    }
}
