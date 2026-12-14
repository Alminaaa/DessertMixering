
using UnityEngine;

/// <summary>
/// Autonomous transportation companion.
/// Supports raw and cooked delivery routes.
/// </summary>
[RequireComponent(typeof(ComradeMotor))]
public class CarrierComrade : MonoBehaviour
{
    public enum TransportMode
    {
        RawDelivery,
        CookedDelivery
    }

    public enum State
    {
        Idle,
        MoveToSource,
        WaitForProduct,
        CollectProduct,
        MoveToDestination,
        DepositProduct,
        WaitForDestination
    }

    [Header("Data")]
    [SerializeField] private ComradeData data;

    [Header("Assignment")]
    [SerializeField] private TransportMode transportMode;
    [SerializeField] private ComradeStorage storage;
    [SerializeField] private OvenStand assignedOven;
    [SerializeField] private CounterStand assignedCounter;

    [Header("Access Points")]
    [SerializeField] private Transform ovenAccessPoint;
    [SerializeField] private Transform counterAccessPoint;
    [SerializeField] private Transform storagePickupPoint;

    [Header("Transportation")]
    [SerializeField, Min(0.02f)]
    private float transferInterval = 0.15f;

    [SerializeField, Min(0.1f)]
    private float accessDistance = 0.35f;

    [SerializeField, Min(0f)]
    private float partialDeliveryTimeout = 0f;

    [Header("Optional Visuals")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;
    [SerializeField] private Transform carryPoint;

    [Header("Runtime Info")]
    [SerializeField] private State currentState;
    [SerializeField] private int carriedItems;

    public State CurrentState => currentState;
    public TransportMode Mode => transportMode;

    public ComradeData Data => data;
    public ComradeStorage Storage => storage;
    public OvenStand AssignedOven => assignedOven;
    public CounterStand AssignedCounter => assignedCounter;

    public Transform OvenAccessPoint => ovenAccessPoint;
    public Transform CounterAccessPoint => counterAccessPoint;

    public ComradeInventory Inventory { get; private set; }

    public float MoveSpeed =>
        data != null ? data.moveSpeed : 0f;

    public int InventoryCapacity =>
        Inventory != null ? Inventory.Capacity : 0;

    public int CarriedItems =>
        Inventory != null ? Inventory.UsedSpace : 0;

    public bool IsInventoryFull =>
        Inventory != null && Inventory.IsFull;

    public bool IsAssigned => HasValidAssignment();

    public bool CanChangeAssignment =>
        Inventory != null && CarriedItems == 0;

    public ItemData AssignedItem =>
        assignedOven == null
            ? null
            : transportMode == TransportMode.RawDelivery
                ? assignedOven.RawItem
                : assignedOven.CookedItem;

    private ComradeMotor motor;

    private float transferTimer;
    private float productWaitTimer;

    // ------------------------------------------------ Initialization

    private void Awake()
    {
        motor = GetComponent<ComradeMotor>();

        Inventory = new ComradeInventory(
            data != null ? data.inventoryCapacity : 15);

        currentState = State.Idle;

        if (data == null)
        {
            Debug.LogError(
                $"[CarrierComrade] {name}: Missing data.",
                this);
        }
    }

    private void Update()
    {
        if (SaveManager.Instance != null &&
            !SaveManager.Instance.IsLoaded)
        {
            motor.Stop();
            return;
        }

        carriedItems = CarriedItems;

        if (data == null || Inventory == null)
        {
            EnterIdle();
            return;
        }

        if (!HasValidAssignment())
        {
            motor.Stop();

            currentState = CarriedItems > 0
                ? State.WaitForDestination
                : State.Idle;

            return;
        }

        float dt = Time.deltaTime;

        transferTimer = Mathf.Max(
            0f, transferTimer - dt);

        if (IsInventoryFull && !IsDeliveryState())
            EnterMoveToDestination();

        switch (currentState)
        {
            case State.Idle:
                if (IsInventoryFull)
                    EnterMoveToDestination();
                else
                    EnterMoveToSource();
                break;

            case State.MoveToSource:
                UpdateMoveToSource();
                break;

            case State.WaitForProduct:
                UpdateWaitForProduct(dt);
                break;

            case State.CollectProduct:
                UpdateCollectProduct();
                break;

            case State.MoveToDestination:
                UpdateMoveToDestination();
                break;

            case State.DepositProduct:
                UpdateDepositProduct();
                break;

            case State.WaitForDestination:
                UpdateWaitForDestination();
                break;
        }

        carriedItems = CarriedItems;
    }

    // ------------------------------------------------ Assignment

    private bool HasValidAssignment()
    {
        if (assignedOven == null || AssignedItem == null)
            return false;

        if (transportMode == TransportMode.RawDelivery)
            return storage != null;

        return assignedCounter != null &&
               assignedCounter.DessertItem ==
                   assignedOven.CookedItem;
    }

    public bool TryAssignRoute(
        ComradeStorage newStorage,
        OvenStand newOven,
        Transform newOvenAccessPoint = null,
        Transform newStoragePickupPoint = null)
    {
        if (!CanChangeAssignment ||
            newStorage == null ||
            newOven == null ||
            newOven.RawItem == null ||
            !newStorage.Accepts(newOven.RawItem))
        {
            return false;
        }

        transportMode = TransportMode.RawDelivery;

        storage = newStorage;
        assignedOven = newOven;
        assignedCounter = null;

        ovenAccessPoint = newOvenAccessPoint;
        counterAccessPoint = null;
        storagePickupPoint = newStoragePickupPoint;

        ResetRoute();

        return true;
    }

    public bool TryAssignCookedRoute(
        OvenStand newOven,
        CounterStand newCounter,
        Transform newOvenAccessPoint = null,
        Transform newCounterAccessPoint = null)
    {
        if (!CanChangeAssignment ||
            newOven == null ||
            newCounter == null ||
            newOven.CookedItem == null ||
            newOven.CookedItem != newCounter.DessertItem)
        {
            return false;
        }

        transportMode = TransportMode.CookedDelivery;

        storage = null;
        assignedOven = newOven;
        assignedCounter = newCounter;

        ovenAccessPoint = newOvenAccessPoint;
        counterAccessPoint = newCounterAccessPoint;
        storagePickupPoint = null;

        ResetRoute();

        return true;
    }

    public bool TryClearAssignment()
    {
        if (!CanChangeAssignment)
            return false;

        storage = null;
        assignedOven = null;
        assignedCounter = null;

        ovenAccessPoint = null;
        counterAccessPoint = null;
        storagePickupPoint = null;

        ResetRoute();

        return true;
    }

    private void ResetRoute()
    {
        transferTimer = 0f;
        productWaitTimer = 0f;

        EnterIdle();

        SaveManager.MarkDirty();
    }

    private bool IsSourceAvailable()
    {
        if (transportMode == TransportMode.RawDelivery)
        {
            return storage != null &&
                   storage.IsAvailable &&
                   storage.Accepts(AssignedItem);
        }

        return assignedOven != null &&
               assignedOven.IsAvailable;
    }

    private bool IsDestinationAvailable()
    {
        if (transportMode == TransportMode.RawDelivery)
        {
            return assignedOven != null &&
                   assignedOven.AcceptsRawItem(AssignedItem);
        }

        return assignedCounter != null &&
               assignedCounter.AcceptsCookedItem(AssignedItem);
    }

    private bool IsDeliveryState()
    {
        return currentState == State.MoveToDestination ||
               currentState == State.DepositProduct ||
               currentState == State.WaitForDestination;
    }

    // ------------------------------------------------ Positions

    private Vector2 GetOvenPosition()
    {
        if (ovenAccessPoint != null)
            return ovenAccessPoint.position;

        return assignedOven != null
            ? (Vector2)assignedOven.AccessPosition
            : (Vector2)transform.position;
    }

    private Vector2 GetSourcePosition()
    {
        if (transportMode == TransportMode.RawDelivery)
        {
            return storage != null
                ? (Vector2)storage.AccessPosition
                : (Vector2)transform.position;
        }

        return GetOvenPosition();
    }

    private Vector2 GetDestinationPosition()
    {
        if (transportMode == TransportMode.RawDelivery)
            return GetOvenPosition();

        if (counterAccessPoint != null)
            return counterAccessPoint.position;

        return assignedCounter != null
            ? (Vector2)assignedCounter.AccessPosition
            : (Vector2)transform.position;
    }

    // ------------------------------------------------ State transitions

    private void EnterIdle()
    {
        if (motor != null)
            motor.Stop();

        currentState = State.Idle;
    }

    private void EnterMoveToSource()
    {
        motor.Stop();

        transferTimer = 0f;
        productWaitTimer = 0f;

        currentState = State.MoveToSource;
    }

    private void EnterMoveToDestination()
    {
        motor.Stop();

        transferTimer = 0f;
        productWaitTimer = 0f;

        currentState = State.MoveToDestination;
    }

    // ------------------------------------------------ Source movement

    private void UpdateMoveToSource()
    {
        if (IsInventoryFull)
        {
            EnterMoveToDestination();
            return;
        }

        if (!IsSourceAvailable() ||
            !IsDestinationAvailable())
        {
            motor.Stop();
            return;
        }

        Vector2 destination = GetSourcePosition();

        if (motor.IsNear(destination, accessDistance))
        {
            motor.Stop();
            currentState = State.WaitForProduct;
            return;
        }

        motor.MoveTo(
            destination,
            MoveSpeed,
            accessDistance * 0.8f);
    }

    // ------------------------------------------------ Wait for product

    private void UpdateWaitForProduct(float dt)
    {
        motor.Stop();

        if (IsInventoryFull)
        {
            EnterMoveToDestination();
            return;
        }

        if (!IsSourceAvailable() ||
            !IsDestinationAvailable())
        {
            return;
        }

        if (!motor.IsNear(
                GetSourcePosition(), accessDistance))
        {
            EnterMoveToSource();
            return;
        }

        if (CarriedItems > 0 &&
            partialDeliveryTimeout > 0f)
        {
            productWaitTimer += dt;

            if (productWaitTimer >= partialDeliveryTimeout)
            {
                EnterMoveToDestination();
                return;
            }
        }

        if (transferTimer <= 0f)
            currentState = State.CollectProduct;
    }

    // ------------------------------------------------ Collection

    private void UpdateCollectProduct()
    {
        motor.Stop();

        if (IsInventoryFull)
        {
            EnterMoveToDestination();
            return;
        }

        if (!IsSourceAvailable() ||
            !IsDestinationAvailable())
        {
            currentState = State.WaitForProduct;
            return;
        }

        if (!motor.IsNear(
                GetSourcePosition(), accessDistance))
        {
            EnterMoveToSource();
            return;
        }

        if (transferTimer > 0f)
            return;

        transferTimer = transferInterval;

        ItemData item = AssignedItem;

        if (item == null || Inventory.FreeSpace <= 0)
        {
            currentState = State.WaitForProduct;
            return;
        }

        int added = Inventory.Add(item, 1);

        if (added <= 0)
        {
            currentState = State.WaitForProduct;
            return;
        }

        int withdrawn = WithdrawFromSource(
            item, out Vector3 from);

        if (withdrawn <= 0)
        {
            Inventory.Remove(item, added);

            currentState = State.WaitForProduct;
            return;
        }

        productWaitTimer = 0f;

        PlayPickupVisual(item, from);

        SaveManager.MarkDirty();

        if (IsInventoryFull)
            EnterMoveToDestination();
    }

    private int WithdrawFromSource(
        ItemData item,
        out Vector3 from)
    {
        from = transform.position;

        if (transportMode == TransportMode.RawDelivery)
        {
            from = storagePickupPoint != null
                ? storagePickupPoint.position
                : storage.transform.position;

            return storage.Withdraw(item, 1);
        }

        return assignedOven.WithdrawCooked(
            item, 1, out from);
    }

    // ------------------------------------------------ Destination movement

    private void UpdateMoveToDestination()
    {
        if (CarriedItems <= 0)
        {
            EnterMoveToSource();
            return;
        }

        if (!IsDestinationAvailable())
        {
            motor.Stop();
            currentState = State.WaitForDestination;
            return;
        }

        Vector2 destination = GetDestinationPosition();

        if (motor.IsNear(destination, accessDistance))
        {
            motor.Stop();

            transferTimer = 0f;

            currentState = State.DepositProduct;
            return;
        }

        motor.MoveTo(
            destination,
            MoveSpeed,
            accessDistance * 0.8f);
    }

    // ------------------------------------------------ Deposit

    private void UpdateDepositProduct()
    {
        motor.Stop();

        if (CarriedItems <= 0)
        {
            EnterMoveToSource();
            return;
        }

        if (!IsDestinationAvailable())
        {
            currentState = State.WaitForDestination;
            return;
        }

        if (!motor.IsNear(
                GetDestinationPosition(), accessDistance))
        {
            EnterMoveToDestination();
            return;
        }

        if (transferTimer > 0f)
            return;

        transferTimer = transferInterval;

        ItemData item = AssignedItem;

        if (item == null || Inventory.GetCount(item) <= 0)
        {
            currentState = State.WaitForDestination;
            return;
        }

        Vector3 from = carryPoint != null
            ? carryPoint.position
            : transform.position + Vector3.up * 0.5f;

        int accepted = DepositToDestination(item, from);

        if (accepted <= 0)
        {
            currentState = State.WaitForDestination;
            return;
        }

        Inventory.Remove(item, accepted);

        SaveManager.MarkDirty();

        if (CarriedItems <= 0)
            EnterMoveToSource();
    }

    private int DepositToDestination(
        ItemData item,
        Vector3 from)
    {
        if (transportMode == TransportMode.RawDelivery)
        {
            return assignedOven.DepositRaw(
                item, 1, from);
        }

        return assignedCounter.DepositCooked(
            item, 1, from);
    }

    private void UpdateWaitForDestination()
    {
        motor.Stop();

        if (CarriedItems <= 0)
        {
            EnterMoveToSource();
            return;
        }

        if (!IsDestinationAvailable() ||
            AssignedItem == null ||
            Inventory.GetCount(AssignedItem) <= 0)
        {
            return;
        }

        EnterMoveToDestination();
    }

    // ------------------------------------------------ Visuals

    private void PlayPickupVisual(
        ItemData item,
        Vector3 from)
    {
        if (itemVisualPrefab == null || item == null)
            return;

        Transform destination = carryPoint != null
            ? carryPoint
            : transform;

        ItemFlyer.Spawn(
            itemVisualPrefab,
            item,
            from,
            destination,
            Vector3.zero,
            0.25f,
            0.4f,
            20,
            0.6f);
    }

    private void OnDisable()
    {
        if (motor != null)
            motor.Stop();

        currentState = CarriedItems > 0
            ? State.WaitForDestination
            : State.Idle;
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        if (assignedOven == null)
            return;

        Gizmos.color = Color.blue;

        Gizmos.DrawLine(
            transform.position,
            GetSourcePosition());

        Gizmos.DrawWireSphere(
            GetSourcePosition(),
            accessDistance);

        Gizmos.color = Color.green;

        Gizmos.DrawLine(
            transform.position,
            GetDestinationPosition());

        Gizmos.DrawWireSphere(
            GetDestinationPosition(),
            accessDistance);
    }

#endif
}
