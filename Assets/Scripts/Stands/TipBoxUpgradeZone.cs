using UnityEngine;

[RequireComponent(typeof(InteractionZone))]
public class TipBoxUpgradeZone : MonoBehaviour
{
    [Header("References")]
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
        BusinessUpgradeUI ui = BusinessUpgradeUI.Instance;

        if (zone == null || !zone.IsPlayerInside)
        {
            openedThisVisit = false;

            if (ui != null)
                ui.CloseFor(zone);

            return;
        }

        if (!openedThisVisit && ui != null && tipBox != null)
            openedThisVisit = ui.TryOpen(zone, tipBox);
    }

    private void OnDisable()
    {
        openedThisVisit = false;

        if (BusinessUpgradeUI.Instance != null)
            BusinessUpgradeUI.Instance.CloseFor(zone);
    }
}
