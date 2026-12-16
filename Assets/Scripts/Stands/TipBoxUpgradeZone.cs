using UnityEngine;

[RequireComponent(typeof(InteractionZone))]
public class TipBoxUpgradeZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private TipBox tipBox;

    private bool openedThisVisit;
    private bool reportedInside;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (tipBox == null)
            tipBox = GetComponentInParent<TipBox>();
    }

    private void OnEnable()
    {
        Debug.Log(
            "[TIPBOX DEBUG] Upgrade zone active. " +
            "Position: " + transform.position,
            this
        );
    }

    private void Update()
    {
        BusinessUpgradeUI ui = BusinessUpgradeUI.Instance;

        if (zone == null || !zone.IsPlayerInside)
        {
            openedThisVisit = false;
            reportedInside = false;

            if (ui != null)
                ui.CloseFor(zone);

            return;
        }

        if (!reportedInside)
        {
            reportedInside = true;

            Debug.Log(
                "[TIPBOX DEBUG] Player entered zone.",
                this
            );

            Debug.Log(
                "[TIPBOX DEBUG] UI found: " + (ui != null) +
                " | TipBox found: " + (tipBox != null) +
                " | TipBox available: " +
                (tipBox != null && tipBox.IsAvailable) +
                " | Save loaded: " +
                (SaveManager.Instance == null ||
                 SaveManager.Instance.IsLoaded) +
                " | TimeScale: " + Time.timeScale,
                this
            );
        }

        if (!openedThisVisit && ui != null && tipBox != null)
        {
            openedThisVisit = ui.TryOpen(zone, tipBox);

            if (openedThisVisit)
            {
                Debug.Log(
                    "[TIPBOX DEBUG] Panel opened successfully.",
                    this
                );
            }
        }
    }

    private void OnDisable()
    {
        openedThisVisit = false;
        reportedInside = false;

        if (BusinessUpgradeUI.Instance != null)
            BusinessUpgradeUI.Instance.CloseFor(zone);

        Debug.Log(
            "[TIPBOX DEBUG] Upgrade zone disabled.",
            this
        );
    }
}