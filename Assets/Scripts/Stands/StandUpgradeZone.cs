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

    [Header("Runtime Diagnostics")]
    [SerializeField] private string runtimeStatus = "Waiting for Play Mode";
    private string lastWarning;

    private void Awake()
    {
        if (zone == null)
            zone = GetComponent<InteractionZone>();

        if (standUpgrade == null)
            standUpgrade = GetComponentInParent<StandUpgrade>();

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
            openedThisVisit = ui.TryOpen(zone, standUpgrade);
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
        if (standUpgrade == null || !standUpgrade.isActiveAndEnabled)
            return "standUpgrade missing or disabled";
        if (standUpgrade.Data == null)
            return "StandUpgrade Data missing";
        OvenStand oven = standUpgrade.GetComponent<OvenStand>();
        if (oven == null || !oven.IsAvailable)
            return "Oven unavailable";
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
        lastWarning = null;
        runtimeStatus = "Zone disabled";
        if (BusinessUpgradeUI.Instance != null && zone != null)
            BusinessUpgradeUI.Instance.CloseFor(zone);
    }
}
