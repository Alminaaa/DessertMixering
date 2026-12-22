using UnityEngine;

[RequireComponent(typeof(InteractionZone))]
public class TipBoxUpgradeZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private TipBox tipBox;

    private bool openedThisVisit;

    [Header("Runtime Diagnostics")]
    [SerializeField] private string runtimeStatus = "Waiting for Play Mode";
    private string lastWarning;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (tipBox == null)
            tipBox = GetComponentInParent<TipBox>();

        if (zone != null)
            zone.EnablePlayerBodyOverlap();
    }

    private void Update()
    {
        BusinessUpgradeUI ui = BusinessUpgradeUI.Instance;

        if (zone == null || !zone.isActiveAndEnabled || !zone.IsPlayerInside)
        {
            openedThisVisit = false;
            lastWarning = null;
            runtimeStatus = zone == null ? "InteractionZone missing" :
                !zone.isActiveAndEnabled ? "InteractionZone disabled" :
                "Player outside";

            if (ui != null && zone != null)
                ui.CloseFor(zone);
            return;
        }

        if (openedThisVisit)
        {
            runtimeStatus = ui != null && ui.IsOpen
                ? "Panel open" : "Leave zone to reopen";
            return;
        }

        string reason = GetBlockReason(ui);
        if (reason == null)
        {
            openedThisVisit = ui.TryOpen(zone, tipBox);
            if (openedThisVisit)
            {
                runtimeStatus = "Panel open";
                lastWarning = null;
                return;
            }
            reason = "BusinessUpgradeUI.TryOpen returned false";
        }

        runtimeStatus = reason;
#if UNITY_EDITOR
        if (lastWarning != reason)
        {
            lastWarning = reason;
            Debug.LogWarning("[UpgradeZone] " + name + ": " + reason, this);
        }
#endif
    }

    private string GetBlockReason(BusinessUpgradeUI ui)
    {
        if (zone == null || !zone.isActiveAndEnabled)
            return "InteractionZone missing or disabled";
        if (zone.Player == null)
            return "PlayerInventory not detected";
        if (tipBox == null || !tipBox.isActiveAndEnabled)
            return "tipBox missing or disabled";
        if (!tipBox.IsAvailable)
            return "TipBox unavailable";
        if (ui == null)
            return "BusinessUpgradeUI Instance missing";
        if (!ui.isActiveAndEnabled)
            return "BusinessUpgradeUI disabled";
        if (ui.IsOpen)
            return "Another upgrade panel is open";
        if (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)
            return "SaveManager not loaded";
        if (Time.timeScale <= 0f)
            return "Gameplay paused";
        return null;
    }

    [ContextMenu("Log Upgrade Zone Status")]
    private void LogUpgradeZoneStatus()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("Enter Play Mode first.", this);
            return;
        }

        PlayerInventory player = PlayerInventory.Instance;
        Debug.Log("[UpgradeZone] " + name +
            " | status=" + runtimeStatus +
            " | inside=" + (zone != null && zone.IsPlayerInside) +
            " | player=" + (player != null ? player.transform.position.ToString() : "MISSING") +
            " | zone=" + transform.position, this);
    }

    private void OnDisable()
    {
        openedThisVisit = false;

        if (BusinessUpgradeUI.Instance != null)
            BusinessUpgradeUI.Instance.CloseFor(zone);
    }
}
