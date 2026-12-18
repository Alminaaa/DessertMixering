
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages Mixer area assignments and
/// Carrier transportation routes.
/// </summary>
public class ComradeAssignment : MonoBehaviour
{
    [Serializable]
    public class AreaSlot
    {
        public EnemyArea area;
        public Transform entryPoint;

        [Min(1)]
        public int maxComrades = 5;
    }

    [Serializable]
    public class CarrierRoute
    {
        public string routeId;
        public string displayName;

        public CarrierComrade.TransportMode mode;

        public OvenStand oven;
        public CounterStand counter;

        public Transform ovenAccessPoint;
        public Transform counterAccessPoint;
        public Transform storagePickupPoint;

        [Min(1)]
        public int maxComrades = 5;
    }

    [Header("References")]
    [SerializeField] private ComradeStorage storage;

    [Header("Available Mixers")]
    [SerializeField]
    private List<MixerComrade> mixers =
        new List<MixerComrade>();

    [Header("Work Areas")]
    [SerializeField]
    private List<AreaSlot> areas =
        new List<AreaSlot>();

    [Header("Available Carriers")]
    [SerializeField]
    private List<CarrierComrade> carriers =
        new List<CarrierComrade>();

    [Header("Carrier Routes")]
    [SerializeField]
    private List<CarrierRoute> carrierRoutes =
        new List<CarrierRoute>();

    public IReadOnlyList<MixerComrade> Mixers => mixers;
    public IReadOnlyList<AreaSlot> Areas => areas;

    public IReadOnlyList<CarrierComrade> Carriers => carriers;

    public IReadOnlyList<CarrierRoute> CarrierRoutes =>
        carrierRoutes;

    public event Action AssignmentsChanged;

    // The existing scene workers are templates and reusable slots.
    // Pool IDs are deterministic so ComradeSave can restore every slot.
    private readonly HashSet<CarrierComrade> cookedPool = new HashSet<CarrierComrade>();
    private Vector3 mixerSpawnPosition, carrierSpawnPosition;
    private bool poolReady;

    public void PrepareWorkerPool()
    {
        if (poolReady) return;
        poolReady = true;
        var usedIds = new HashSet<string>();
        foreach (var mixer in mixers)
            if (mixer != null)
            {
                if (string.IsNullOrWhiteSpace(mixer.SaveId) || !usedIds.Add(mixer.SaveId))
                    mixer.SetPoolId(NextPoolId("mixer", usedIds));
            }

        // Raw workers are not part of the active roster anymore.
        foreach (var carrier in GetComponentsInChildren<CarrierComrade>(true))
            if (carrier.Mode == CarrierComrade.TransportMode.RawDelivery)
                carrier.gameObject.SetActive(false);

        foreach (var carrier in carriers)
        {
            if (carrier == null) continue;
            if (string.IsNullOrWhiteSpace(carrier.SaveId) || !usedIds.Add(carrier.SaveId))
                carrier.SetPoolId(NextPoolId("carrier", usedIds));
            if (carrier.Mode == CarrierComrade.TransportMode.CookedDelivery)
                cookedPool.Add(carrier);
        }

        MixerComrade mixerTemplate = mixers.Count > 0 ? mixers[0] : null;
        CarrierComrade carrierTemplate = null;
        foreach (var carrier in carriers)
            if (cookedPool.Contains(carrier)) { carrierTemplate = carrier; break; }

        if (mixerTemplate != null) mixerSpawnPosition = mixerTemplate.transform.position;
        if (carrierTemplate != null) carrierSpawnPosition = carrierTemplate.transform.position;

        foreach (var mixer in mixers) ResetMixer(mixer);
        foreach (var carrier in carriers) ResetCarrier(carrier);

        int mixerCapacity = 0, carrierCapacity = 0;
        foreach (var slot in areas)
            if (slot != null && slot.area != null) mixerCapacity += Mathf.Max(0, slot.maxComrades);
        foreach (var route in carrierRoutes)
            if (route != null && route.mode == CarrierComrade.TransportMode.CookedDelivery)
                carrierCapacity += Mathf.Max(0, route.maxComrades);

        while (mixerTemplate != null && mixers.Count < mixerCapacity)
        {
            var worker = Instantiate(mixerTemplate, transform);
            worker.SetPoolId(NextPoolId("mixer", usedIds));
            worker.name = worker.SaveId;
            mixers.Add(worker);
            ResetMixer(worker);
        }
        while (carrierTemplate != null && cookedPool.Count < carrierCapacity)
        {
            var worker = Instantiate(carrierTemplate, transform);
            worker.SetPoolId(NextPoolId("carrier", usedIds));
            worker.name = worker.SaveId;
            carriers.Add(worker);
            cookedPool.Add(worker);
            ResetCarrier(worker);
        }
        if (mixerTemplate == null || carrierTemplate == null)
            Debug.LogWarning("[ComradeAssignment] Assign an existing Mixer and Cooked Carrier in the roster.", this);
    }

    private static string NextPoolId(string kind, HashSet<string> used)
    {
        int i = 1;
        string id;
        do { id = $"pool_{kind}_{i++:D2}"; } while (!used.Add(id));
        return id;
    }

    private void ResetMixer(MixerComrade worker)
    {
        if (worker == null) return;
        worker.RestoreSavedState(new SaveData.ComradeWorkerState(), null, null, storage);
        worker.gameObject.SetActive(false);
    }

    private void ResetCarrier(CarrierComrade worker)
    {
        if (worker == null) return;
        worker.RestoreSavedState(new SaveData.ComradeWorkerState(), null, storage);
        worker.gameObject.SetActive(false);
    }

    public bool IsCookedPoolWorker(CarrierComrade carrier) => cookedPool.Contains(carrier);

    public bool CanAddMixerToArea(EnemyArea area)
    {
        if (area == null || !area.isActiveAndEnabled || GetFreeSlots(area) <= 0) return false;
        foreach (var worker in mixers)
            if (worker != null && worker.AssignedArea == null && worker.CarriedItems == 0) return true;
        return false;
    }

    public bool CanAddCookedCarrier(string routeId)
    {
        var route = FindCarrierRoute(routeId);
        if (route == null || route.mode != CarrierComrade.TransportMode.CookedDelivery ||
            !IsRouteAvailable(routeId) || GetFreeCarrierSlots(routeId) <= 0) return false;
        foreach (var worker in carriers)
            if (worker != null && cookedPool.Contains(worker) && !worker.IsAssigned &&
                worker.CanChangeAssignment && !worker.Retiring) return true;
        return false;
    }

    private void Update()
    {
        if (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded) return;
        foreach (var worker in mixers)
            if (worker != null && worker.gameObject.activeSelf && worker.AssignedArea == null && worker.CarriedItems == 0)
            {
                worker.gameObject.SetActive(false);
                NotifyChanged();
            }
    }


    // ------------------------------------------------ Initialization

    private void Awake()
    {
        HashSet<MixerComrade> uniqueMixers =
            new HashSet<MixerComrade>();

        mixers.RemoveAll(
            mixer => mixer == null ||
                     !uniqueMixers.Add(mixer));

        HashSet<CarrierComrade> uniqueCarriers =
            new HashSet<CarrierComrade>();

        carriers.RemoveAll(
            carrier => carrier == null ||
                       !uniqueCarriers.Add(carrier));

        ValidateRoutes();
        PrepareWorkerPool();
    }

    private void ValidateRoutes()
    {
        HashSet<string> ids = new HashSet<string>();

        foreach (CarrierRoute route in carrierRoutes)
        {
            if (route == null)
                continue;

            if (string.IsNullOrWhiteSpace(route.routeId) ||
                !ids.Add(route.routeId))
            {
                Debug.LogWarning(
                    $"[ComradeAssignment] Invalid or duplicate " +
                    $"route ID: {route.routeId}",
                    this);
            }

            if (route.mode ==
                    CarrierComrade.TransportMode.CookedDelivery &&
                route.oven != null &&
                route.counter != null &&
                route.oven.CookedItem != route.counter.DessertItem)
            {
                Debug.LogWarning(
                    $"[ComradeAssignment] Product mismatch: " +
                    $"{route.routeId}",
                    this);
            }
        }
    }

    private void NotifyChanged()
    {
        SaveManager.MarkDirty();

        AssignmentsChanged?.Invoke();
    }

    // ================================================= Mixer assignment

    private bool IsAvailable(MixerComrade mixer)
    {
        return mixer != null &&
               mixer.isActiveAndEnabled;
    }

    public int TotalMixers
    {
        get
        {
            int count = 0;

            foreach (MixerComrade mixer in mixers)
            {
                if (IsAvailable(mixer))
                    count++;
            }

            return count;
        }
    }

    public int UnassignedCount
    {
        get
        {
            int count = 0;

            foreach (MixerComrade mixer in mixers)
            {
                if (IsAvailable(mixer) &&
                    mixer.AssignedArea == null)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public void RegisterMixer(MixerComrade mixer)
    {
        if (mixer == null || mixers.Contains(mixer))
            return;

        mixers.Add(mixer);

        if (storage != null)
            mixer.AssignStorage(storage);

        NotifyChanged();
    }

    public void UnregisterMixer(MixerComrade mixer)
    {
        if (mixer == null)
            return;

        if (mixers.Remove(mixer))
        {
            mixer.AssignArea(null);
            NotifyChanged();
        }
    }

    private AreaSlot FindAreaSlot(EnemyArea area)
    {
        if (area == null)
            return null;

        foreach (AreaSlot slot in areas)
        {
            if (slot != null && slot.area == area)
                return slot;
        }

        return null;
    }

    public int GetAssignedCount(EnemyArea area)
    {
        if (area == null)
            return 0;

        int count = 0;

        foreach (MixerComrade mixer in mixers)
        {
            if (IsAvailable(mixer) &&
                mixer.AssignedArea == area)
            {
                count++;
            }
        }

        return count;
    }

    public int GetMaxAssignedCount(EnemyArea area)
    {
        AreaSlot slot = FindAreaSlot(area);

        return slot != null
            ? Mathf.Max(0, slot.maxComrades)
            : 0;
    }

    public int GetFreeSlots(EnemyArea area)
    {
        return Mathf.Max(
            0,
            GetMaxAssignedCount(area) -
            GetAssignedCount(area));
    }

    public bool TryAssignMixer(
        MixerComrade mixer,
        EnemyArea area)
    {
        if (!IsAvailable(mixer) || !mixers.Contains(mixer))
            return false;

        if (area == null)
        {
            mixer.AssignArea(null);
            NotifyChanged();
            return true;
        }

        AreaSlot slot = FindAreaSlot(area);

        if (slot == null || !area.isActiveAndEnabled)
            return false;

        if (mixer.AssignedArea == area)
            return true;

        if (GetFreeSlots(area) <= 0)
            return false;

        if (storage != null)
            mixer.AssignStorage(storage);

        mixer.AssignArea(area, slot.entryPoint);

        NotifyChanged();

        return true;
    }

    public bool SetAssignedCount(EnemyArea area, int desiredCount)
    {
        if (FindAreaSlot(area) == null || desiredCount < 0 || desiredCount > GetMaxAssignedCount(area)) return false;
        while (GetAssignedCount(area) < desiredCount)
            if (!AddMixerToArea(area)) return false;
        while (GetAssignedCount(area) > desiredCount)
            if (!RemoveMixerFromArea(area)) return false;
        return true;
    }

    public bool AddMixerToArea(EnemyArea area)
    {
        if (!CanAddMixerToArea(area)) return false;
        foreach (var worker in mixers)
        {
            if (worker == null || worker.AssignedArea != null || worker.CarriedItems != 0) continue;
            if (!worker.gameObject.activeSelf)
            {
                worker.transform.position = mixerSpawnPosition;
                worker.gameObject.SetActive(true);
            }
            if (TryAssignMixer(worker, area)) return true;
            worker.gameObject.SetActive(false);
        }
        return false;
    }

    public bool RemoveMixerFromArea(EnemyArea area)
    {
        if (area == null) return false;
        for (int i = mixers.Count - 1; i >= 0; i--)
        {
            var worker = mixers[i];
            if (!IsAvailable(worker) || worker.AssignedArea != area) continue;
            worker.AssignArea(null);
            if (worker.CarriedItems == 0) worker.gameObject.SetActive(false);
            NotifyChanged();
            return true;
        }
        return false;
    }

    // ================================================= Carrier assignment

    private bool IsAvailable(CarrierComrade carrier)
    {
        return carrier != null &&
               carrier.isActiveAndEnabled;
    }

    public int TotalCarriers
    {
        get
        {
            int count = 0;

            foreach (CarrierComrade carrier in carriers)
            {
                if (IsAvailable(carrier))
                    count++;
            }

            return count;
        }
    }

    public int UnassignedCarrierCount
    {
        get
        {
            int count = 0;

            foreach (CarrierComrade carrier in carriers)
            {
                if (IsAvailable(carrier) &&
                    !carrier.IsAssigned &&
                    carrier.CanChangeAssignment)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public void RegisterCarrier(CarrierComrade carrier)
    {
        if (carrier == null || carriers.Contains(carrier))
            return;

        carriers.Add(carrier);

        NotifyChanged();
    }

    public bool UnregisterCarrier(CarrierComrade carrier)
    {
        if (carrier == null ||
            !carriers.Contains(carrier) ||
            !carrier.TryClearAssignment())
        {
            return false;
        }

        carriers.Remove(carrier);

        NotifyChanged();

        return true;
    }

    public CarrierRoute FindCarrierRoute(string routeId)
    {
        if (string.IsNullOrWhiteSpace(routeId))
            return null;

        foreach (CarrierRoute route in carrierRoutes)
        {
            if (route != null &&
                route.routeId == routeId)
            {
                return route;
            }
        }

        return null;
    }

    public bool IsRouteAvailable(string routeId)
    {
        CarrierRoute route = FindCarrierRoute(routeId);

        if (route == null ||
            route.oven == null ||
            !route.oven.IsAvailable)
        {
            return false;
        }

        if (route.mode == CarrierComrade.TransportMode.RawDelivery)
        {
            return storage != null &&
                   storage.IsAvailable &&
                   storage.Accepts(route.oven.RawItem);
        }

        return route.counter != null &&
               route.counter.AcceptsCookedItem(
                   route.oven.CookedItem);
    }

    private bool MatchesRoute(
        CarrierComrade carrier,
        CarrierRoute route)
    {
        if (carrier == null ||
            route == null ||
            !carrier.IsAssigned ||
            carrier.Mode != route.mode ||
            carrier.AssignedOven != route.oven)
        {
            return false;
        }

        if (route.mode == CarrierComrade.TransportMode.RawDelivery)
            return carrier.Storage == storage;

        return carrier.AssignedCounter == route.counter;
    }

    public string GetCarrierRouteId(CarrierComrade carrier)
    {
        foreach (CarrierRoute route in carrierRoutes)
        {
            if (MatchesRoute(carrier, route))
                return route.routeId;
        }

        return string.Empty;
    }

    public int GetAssignedCarrierCount(string routeId)
    {
        CarrierRoute route = FindCarrierRoute(routeId);

        if (route == null)
            return 0;

        int count = 0;

        foreach (CarrierComrade carrier in carriers)
        {
            if (IsAvailable(carrier) && !carrier.Retiring &&
                MatchesRoute(carrier, route))
            {
                count++;
            }
        }

        return count;
    }

    public int GetMaxCarrierCount(string routeId)
    {
        CarrierRoute route = FindCarrierRoute(routeId);

        return route != null
            ? Mathf.Max(0, route.maxComrades)
            : 0;
    }

    public int GetFreeCarrierSlots(string routeId)
    {
        return Mathf.Max(
            0,
            GetMaxCarrierCount(routeId) -
            GetAssignedCarrierCount(routeId));
    }

    // ------------------------------------------------ Individual carrier

    public bool TryAssignCarrier(
        CarrierComrade carrier,
        string routeId)
    {
        if (!IsAvailable(carrier) ||
            !carriers.Contains(carrier))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(routeId))
            return TryUnassignCarrier(carrier);

        CarrierRoute route = FindCarrierRoute(routeId);

        if (route == null || route.mode != CarrierComrade.TransportMode.CookedDelivery ||
            !cookedPool.Contains(carrier) || carrier.Retiring)
            return false;

        if (MatchesRoute(carrier, route))
            return true;

        if (!carrier.CanChangeAssignment ||
            !IsRouteAvailable(routeId) ||
            GetFreeCarrierSlots(routeId) <= 0)
        {
            return false;
        }

        bool success;

        if (route.mode == CarrierComrade.TransportMode.RawDelivery)
        {
            success = carrier.TryAssignRoute(
                storage,
                route.oven,
                route.ovenAccessPoint,
                route.storagePickupPoint);
        }
        else
        {
            success = carrier.TryAssignCookedRoute(
                route.oven,
                route.counter,
                route.ovenAccessPoint,
                route.counterAccessPoint);
        }

        if (success)
            NotifyChanged();

        return success;
    }

    public bool TryUnassignCarrier(CarrierComrade carrier)
    {
        if (!IsAvailable(carrier) ||
            !carriers.Contains(carrier) ||
            !carrier.TryClearAssignment())
        {
            return false;
        }

        NotifyChanged();

        return true;
    }

    // ------------------------------------------------ Group carrier control

    public bool AddCarrierToRoute(string routeId)
    {
        if (!CanAddCookedCarrier(routeId)) return false;
        foreach (var worker in carriers)
        {
            if (worker == null || !cookedPool.Contains(worker) || worker.IsAssigned ||
                !worker.CanChangeAssignment || worker.Retiring) continue;
            if (!worker.gameObject.activeSelf)
            {
                worker.transform.position = carrierSpawnPosition;
                worker.gameObject.SetActive(true);
            }
            if (TryAssignCarrier(worker, routeId)) return true;
            worker.gameObject.SetActive(false);
        }
        return false;
    }

    public bool RemoveCarrierFromRoute(string routeId)
    {
        var route = FindCarrierRoute(routeId);
        if (route == null || route.mode != CarrierComrade.TransportMode.CookedDelivery) return false;
        for (int i = carriers.Count - 1; i >= 0; i--)
        {
            var worker = carriers[i];
            if (!IsAvailable(worker) || worker.Retiring || !MatchesRoute(worker, route)) continue;
            worker.RequestRetirement();
            NotifyChanged();
            return true;
        }
        return false;
    }

    public bool SetAssignedCarrierCount(string routeId, int desiredCount)
    {
        var route = FindCarrierRoute(routeId);
        if (route == null || route.mode != CarrierComrade.TransportMode.CookedDelivery ||
            desiredCount < 0 || desiredCount > GetMaxCarrierCount(routeId)) return false;
        while (GetAssignedCarrierCount(routeId) < desiredCount)
            if (!AddCarrierToRoute(routeId)) return false;
        while (GetAssignedCarrierCount(routeId) > desiredCount)
            if (!RemoveCarrierFromRoute(routeId)) return false;
        return true;
    }

    // ================================================= Editor testing

#if UNITY_EDITOR

    [Header("Assignment Testing")]
    [SerializeField] private EnemyArea selectedArea;

    [SerializeField] private string selectedCarrierRouteId;

    [ContextMenu("Assignment / Add Mixer")]
    private void TestAddMixer()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"Add Mixer: {AddMixerToArea(selectedArea)}",
            this);
    }

    [ContextMenu("Assignment / Remove Mixer")]
    private void TestRemoveMixer()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"Remove Mixer: {RemoveMixerFromArea(selectedArea)}",
            this);
    }

    [ContextMenu("Assignment / Add Carrier")]
    private void TestAddCarrier()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"Add Carrier: " +
            $"{AddCarrierToRoute(selectedCarrierRouteId)}",
            this);
    }

    [ContextMenu("Assignment / Remove Carrier")]
    private void TestRemoveCarrier()
    {
        if (!Application.isPlaying)
            return;

        Debug.Log(
            $"Remove Carrier: " +
            $"{RemoveCarrierFromRoute(selectedCarrierRouteId)}",
            this);
    }

    [ContextMenu("Assignment / Show Assignments")]
    private void ShowAssignments()
    {
        Debug.Log(
            $"Mixers: {TotalMixers}\n" +
            $"Unassigned Mixers: {UnassignedCount}\n" +
            $"Carriers: {TotalCarriers}\n" +
            $"Unassigned Carriers: {UnassignedCarrierCount}",
            this);

        foreach (AreaSlot slot in areas)
        {
            if (slot == null || slot.area == null)
                continue;

            Debug.Log(
                $"{slot.area.name}: " +
                $"{GetAssignedCount(slot.area)}/" +
                $"{slot.maxComrades}",
                this);
        }

        foreach (CarrierRoute route in carrierRoutes)
        {
            if (route == null)
                continue;

            Debug.Log(
                $"{route.routeId}: " +
                $"{GetAssignedCarrierCount(route.routeId)}/" +
                $"{route.maxComrades} | " +
                $"Available: {IsRouteAvailable(route.routeId)}",
                this);
        }
    }

#endif
}
