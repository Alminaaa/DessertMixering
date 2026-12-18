using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Save adapter for the existing scene roster. Does not unlock, spawn or activate workers.
/// SaveManager discovers this component through ISaveable.
/// </summary>
[RequireComponent(typeof(ComradeAssignment))]
[RequireComponent(typeof(ComradeUpgrade))]
public class ComradeSave : MonoBehaviour, ISaveable
{
    [Serializable]
    public class AreaIdentity
    {
        public string id;
        public EnemyArea area;
    }

    [Header("References")]
    [SerializeField] private ComradeAssignment assignment;
    [SerializeField] private ComradeUpgrade upgrades;
    [SerializeField] private ComradeStorage sharedStorage;

    [Header("Stable area IDs")]
    [SerializeField] private List<AreaIdentity> areaIdentities = new List<AreaIdentity>();

    private readonly Dictionary<Transform, Vector2> lastSavedPositions = new Dictionary<Transform, Vector2>();
    private float positionCheckTimer;
    // Preserve records from retired/missing scene slots, e.g. a legacy Raw carrier.
    private readonly List<SaveData.ComradeWorkerState> unmatchedWorkerStates =
        new List<SaveData.ComradeWorkerState>();

    private void Awake() { ResolveReferences(); }

    private void ResolveReferences()
    {
        if (assignment == null) assignment = GetComponent<ComradeAssignment>();
        if (upgrades == null) upgrades = GetComponent<ComradeUpgrade>();
    }

    // Scene defaults apply on a new game or when loading a save older than this feature.
    public void OnNewGame()
    {
        ResolveReferences();
        if (assignment != null) assignment.PrepareWorkerPool();
        if (upgrades != null) upgrades.RestoreProgressFrom(new SaveData());
        lastSavedPositions.Clear();
        unmatchedWorkerStates.Clear();
    }

    public void WriteTo(SaveData data)
    {
        ResolveReferences();
        if (upgrades != null) upgrades.WriteProgressTo(data);
        if (assignment == null) return;
        if (data.comradeWorkers == null) data.comradeWorkers = new List<SaveData.ComradeWorkerState>();
        var seen = new HashSet<string>();
        foreach (var mixer in assignment.Mixers)
        {
            if (mixer == null || !CheckWorkerId(mixer.SaveId, seen, mixer)) continue;
            string areaId = GetAreaId(mixer.AssignedArea);
            if (mixer.AssignedArea != null && string.IsNullOrEmpty(areaId))
                Debug.LogError($"[ComradeSave] Missing area ID for {mixer.name}.", mixer);
            data.comradeWorkers.Add(Capture(mixer.SaveId, "mixer", areaId,
                mixer.IsDelivering, mixer.transform, mixer.Inventory));
        }
        foreach (var carrier in assignment.Carriers)
        {
            if (carrier == null || !CheckWorkerId(carrier.SaveId, seen, carrier)) continue;
            string routeId = assignment.GetCarrierRouteId(carrier);
            if (carrier.IsAssigned && string.IsNullOrEmpty(routeId))
                Debug.LogError($"[ComradeSave] No registered route for {carrier.name}.", carrier);
            var state = Capture(carrier.SaveId, "carrier", routeId,
                carrier.IsDelivering, carrier.transform, carrier.Inventory);
            state.retiring = carrier.Retiring;
            data.comradeWorkers.Add(state);
        }
        foreach (var state in unmatchedWorkerStates)
            if (state != null && seen.Add(state.id)) data.comradeWorkers.Add(state);
    }

    public void LoadFrom(SaveData data)
    {
        ResolveReferences();
        lastSavedPositions.Clear();
        unmatchedWorkerStates.Clear();
        if (assignment != null) assignment.PrepareWorkerPool();
        if (upgrades != null) upgrades.RestoreProgressFrom(data);
        if (assignment == null || data.comradeWorkers == null) return;
        var byId = new Dictionary<string, SaveData.ComradeWorkerState>();
        foreach (var state in data.comradeWorkers)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.id)) continue;
            if (!byId.ContainsKey(state.id)) byId.Add(state.id, state);
            else Debug.LogWarning($"[ComradeSave] Duplicate saved worker ID: {state.id}", this);
        }
        var seen = new HashSet<string>();
        foreach (var mixer in assignment.Mixers)
        {
            if (mixer == null || !CheckWorkerId(mixer.SaveId, seen, mixer)) continue;
            if (!byId.TryGetValue(mixer.SaveId, out var state)) continue;
            if (state.kind != "mixer") { Debug.LogError("[ComradeSave] Worker type mismatch.", mixer); continue; }
            EnemyArea area = FindArea(state.assignmentId);
            if (area == null && !string.IsNullOrEmpty(state.assignmentId))
                Debug.LogWarning($"[ComradeSave] Missing saved area: {state.assignmentId}", mixer);
            mixer.RestoreSavedState(state, area, FindEntryPoint(area), sharedStorage);
            mixer.gameObject.SetActive(area != null || mixer.CarriedItems > 0);
            lastSavedPositions[mixer.transform] = mixer.transform.position;
        }
        foreach (var carrier in assignment.Carriers)
        {
            if (carrier == null || !CheckWorkerId(carrier.SaveId, seen, carrier)) continue;
            if (!byId.TryGetValue(carrier.SaveId, out var state)) continue;
            if (state.kind != "carrier") { Debug.LogError("[ComradeSave] Worker type mismatch.", carrier); continue; }
            var route = assignment.FindCarrierRoute(state.assignmentId);
            if (route == null && !string.IsNullOrEmpty(state.assignmentId))
                Debug.LogWarning($"[ComradeSave] Missing saved route: {state.assignmentId}", carrier);
            carrier.RestoreSavedState(state, route, sharedStorage);
            bool cooked = assignment.IsCookedPoolWorker(carrier) && route != null &&
                route.mode == CarrierComrade.TransportMode.CookedDelivery;
            if (cooked && state.retiring && carrier.CarriedItems == 0)
                carrier.RequestRetirement();
            else carrier.gameObject.SetActive(cooked);
            lastSavedPositions[carrier.transform] = carrier.transform.position;
        }
        foreach (var pair in byId)
            if (!seen.Contains(pair.Key)) unmatchedWorkerStates.Add(pair.Value);
    }

    private bool CheckWorkerId(string id, HashSet<string> seen, Component worker)
    {
        if (!string.IsNullOrWhiteSpace(id) && seen.Add(id)) return true;
        Debug.LogError($"[ComradeSave] Empty or duplicate worker ID on {worker.name}: '{id}'", worker);
        return false;
    }

    private string GetAreaId(EnemyArea area)
    {
        if (area == null) return string.Empty;
        foreach (var identity in areaIdentities)
            if (identity != null && identity.area == area) return identity.id;
        return string.Empty;
    }

    public EnemyArea FindArea(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        foreach (var identity in areaIdentities)
            if (identity != null && identity.id == id) return identity.area;
        return null;
    }

    private Transform FindEntryPoint(EnemyArea area)
    {
        if (area == null) return null;
        foreach (var slot in assignment.Areas)
            if (slot != null && slot.area == area) return slot.entryPoint;
        return null;
    }

    private SaveData.ComradeWorkerState Capture(string id, string kind, string assignmentId,
        bool delivering, Transform worker, ComradeInventory inventory)
    {
        Vector3 pos = worker.position;
        var state = new SaveData.ComradeWorkerState
        {
            id = id, kind = kind, assignmentId = assignmentId ?? string.Empty,
            delivering = delivering, hasPosition = true, x = pos.x, y = pos.y
        };
        if (inventory != null)
            foreach (var pair in inventory.Items)
                if (pair.Key != null && pair.Value > 0)
                    state.items.Add(new SaveData.ItemCount { id = pair.Key.id, count = pair.Value });
        lastSavedPositions[worker] = pos;
        return state;
    }

    internal static void RestoreInventory(ComradeInventory inventory,
        List<SaveData.ItemCount> items, Component owner)
    {
        inventory.Clear();
        if (items == null) return;
        var database = SaveManager.Instance != null ? SaveManager.Instance.Items : null;
        foreach (var entry in items)
        {
            if (entry == null || entry.count <= 0) continue;
            ItemData item = database != null ? database.Find(entry.id) : null;
            if (item != null && item.takesInventorySpace) inventory.Restore(item, entry.count);
            else Debug.LogWarning($"[ComradeSave] Unknown or invalid item: {entry.id}", owner);
        }
    }

    internal static void RestorePosition(Transform worker, SaveData.ComradeWorkerState state)
    {
        if (!state.hasPosition || float.IsNaN(state.x) || float.IsInfinity(state.x) ||
            float.IsNaN(state.y) || float.IsInfinity(state.y)) return;
        worker.position = new Vector3(state.x, state.y, worker.position.z);
        var body = worker.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.position = new Vector2(state.x, state.y);
            body.linearVelocity = Vector2.zero;
        }
    }

    // Movement alone can make the save dirty even between item transfers.
    private void Update()
    {
        if (SaveManager.Instance == null || !SaveManager.Instance.IsLoaded || assignment == null) return;
        positionCheckTimer -= Time.unscaledDeltaTime;
        if (positionCheckTimer > 0f) return;
        positionCheckTimer = 1f;
        foreach (var mixer in assignment.Mixers)
            if (mixer != null && mixer.isActiveAndEnabled) CheckMoved(mixer.transform);
        foreach (var carrier in assignment.Carriers)
            if (carrier != null && carrier.isActiveAndEnabled) CheckMoved(carrier.transform);
    }

    private void CheckMoved(Transform worker)
    {
        if (!lastSavedPositions.TryGetValue(worker, out Vector2 last) ||
            ((Vector2)worker.position - last).sqrMagnitude > 0.0625f)
            SaveManager.MarkDirty();
    }

#if UNITY_EDITOR
    [ContextMenu("Validate Save IDs")]
    private void ValidateSaveIds()
    {
        ResolveReferences();
        var workerIds = new HashSet<string>();
        var areaIds = new HashSet<string>();
        var areaRefs = new HashSet<EnemyArea>();
        var routeIds = new HashSet<string>();
        int errors = 0;
        void Fail(string message, UnityEngine.Object context = null)
        {
            errors++;
            Debug.LogError("[ComradeSave] " + message, context != null ? context : this);
        }

        if (sharedStorage == null) Fail("References: Shared Storage is missing.");
        if (assignment == null) Fail("References: ComradeAssignment is missing.");
        if (upgrades == null) Fail("References: ComradeUpgrade is missing.");

        for (int i = 0; i < areaIdentities.Count; i++)
        {
            var identity = areaIdentities[i];
            string label = $"Stable Area IDs [{i}]";
            if (identity == null) { Fail(label + ": Empty entry."); continue; }
            if (identity.area == null) Fail(label + ": EnemyArea is missing.");
            else if (!areaRefs.Add(identity.area)) Fail(label + ": Duplicate EnemyArea reference.", identity.area);
            if (string.IsNullOrWhiteSpace(identity.id)) Fail(label + ": ID is empty.");
            else if (!areaIds.Add(identity.id)) Fail(label + $": Duplicate ID '{identity.id}'.");
        }
        if (assignment != null)
        {
            for (int i = 0; i < assignment.Areas.Count; i++)
            {
                var slot = assignment.Areas[i];
                if (slot == null || slot.area == null) Fail($"Work Areas [{i}]: Missing EnemyArea.", assignment);
                else if (string.IsNullOrWhiteSpace(GetAreaId(slot.area)))
                    Fail($"Work Areas [{i}]: '{slot.area.name}' has no Stable Area ID.", slot.area);
            }
            for (int i = 0; i < assignment.Mixers.Count; i++)
            {
                var mixer = assignment.Mixers[i];
                if (mixer == null) { Fail($"Available Mixers [{i}]: Missing reference.", assignment); continue; }
                if (!CheckWorkerId(mixer.SaveId, workerIds, mixer)) errors++;
                if (mixer.AssignedArea != null && string.IsNullOrWhiteSpace(GetAreaId(mixer.AssignedArea)))
                    Fail($"Mixer '{mixer.name}': assigned area '{mixer.AssignedArea.name}' has no Stable Area ID.", mixer);
            }
            for (int i = 0; i < assignment.Carriers.Count; i++)
            {
                var carrier = assignment.Carriers[i];
                if (carrier == null) { Fail($"Available Carriers [{i}]: Missing reference.", assignment); continue; }
                if (!CheckWorkerId(carrier.SaveId, workerIds, carrier)) errors++;
                if (carrier.IsAssigned && string.IsNullOrWhiteSpace(assignment.GetCarrierRouteId(carrier)))
                    Fail($"Carrier '{carrier.name}': no matching registered route. Check Mode, Oven, Storage and Counter.", carrier);
            }
            for (int i = 0; i < assignment.CarrierRoutes.Count; i++)
            {
                var route = assignment.CarrierRoutes[i];
                string label = $"Carrier Routes [{i}]";
                if (route == null) { Fail(label + ": Empty entry.", assignment); continue; }
                label += $" ('{route.routeId}')";
                if (string.IsNullOrWhiteSpace(route.routeId)) Fail(label + ": Route ID is empty.", assignment);
                else if (!routeIds.Add(route.routeId)) Fail(label + ": Duplicate Route ID.", assignment);
                if (route.oven == null) Fail(label + ": Oven reference is missing.", assignment);
                if (route.mode == CarrierComrade.TransportMode.CookedDelivery)
                {
                    if (route.counter == null) Fail(label + ": Counter reference is missing.", assignment);
                    else if (route.oven != null && route.counter.DessertItem != route.oven.CookedItem)
                        Fail(label + ": Oven CookedItem and Counter DessertItem do not match.", route.counter);
                }
            }
        }
        if (errors == 0) Debug.Log("[ComradeSave] Save ID validation passed.", this);
        else Debug.LogError($"[ComradeSave] Validation failed: {errors} issue(s). See individual messages above.", this);
    }
#endif
}
