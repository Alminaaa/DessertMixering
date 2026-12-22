using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Brings customers to one counter and runs its queue:
/// - spawns customers at the entry point every few seconds (while the queue is not full)
/// - they walk along the path points and line up behind each other
/// - the first one takes a dessert from the counter and goes to the cash desk to pay
/// - while the counter is empty, waiting customers lose patience and leave angry
///
/// Customers are not saved: after loading, new ones simply come again.
///
/// Put this on the counter stand's root object (next to CounterStand).
/// </summary>
[RequireComponent(typeof(CounterStand))]
public class CustomerLine : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Customer customerPrefab;

    [Tooltip("Where customers appear and where they leave. Several counters can share one entry.")]
    [SerializeField] private Transform entryPoint;

    [Tooltip("Optional corner points from the entry to the queue, in walking order. Use them to walk around walls.")]
    [SerializeField] private List<Transform> pathPoints = new List<Transform>();

    [Tooltip("Where the first customer in line stands (in front of the counter).")]
    [SerializeField] private Transform queueFront;

    [Tooltip("Distance from one queue spot to the next (only for the straight line, when Waiting Area is off).")]
    [SerializeField] private Vector2 queueSpacing = new Vector2(0f, -0.8f);

    [Tooltip("Customers waiting for their turn stand in a loose group instead of a straight line.")]
    [SerializeField] private CrowdSpots waitingArea = new CrowdSpots();

    [Header("Spawning")]
    [Tooltip("A new customer comes every X seconds, random between min and max.")]
    [Min(0.1f)] public float spawnIntervalMin = 4f;
    [Min(0.1f)] public float spawnIntervalMax = 7f;

    [Tooltip("No new customers while this many are in line.")]
    [SerializeField, Min(1)] private int maxQueueLength = 5;

    [SerializeField] private bool spawnEnabled = true;

    [Header("Patience")]
    [Tooltip("Seconds a customer waits while the counter is EMPTY before leaving angry.")]
    [Min(1f)] public float maxWaitWithoutDessert = 30f;

    [Header("Buying")]
    [Tooltip("Short pause at the front before taking a dessert.")]
    [SerializeField, Min(0f)] private float buyDelay = 0.3f;

    [SerializeField] private SpriteRenderer itemVisualPrefab;
    [SerializeField, Min(0.05f)] private float flyDuration = 0.25f;
    [SerializeField] private int flyingSortingOrder = 20;

    [Header("After Buying")]
    [Tooltip("Where buyers go to pay. Empty = any open CashDesk in the scene. No open cash desk = they leave directly.")]
    [SerializeField] private CashDesk cashDesk;

    [SerializeField] private AudioClip buySFX;
    [SerializeField] private AudioClip angrySFX;

    public IReadOnlyList<Customer> Queue => queue;

    private CounterStand counter;
    private float spawnTimer;
    private float buyTimer;

    private readonly List<Customer> queue = new List<Customer>();
    private Customer frontCustomer;
    private readonly List<Vector3> routeBuffer = new List<Vector3>();

    private void Awake()
    {
        counter = GetComponent<CounterStand>();

        if (customerPrefab == null || entryPoint == null || queueFront == null)
            Debug.LogError($"[CustomerLine] {name}: Customer Prefab, Entry Point and Queue Front must be set.", this);
    }

    private void Start()
    {
        // The first customer comes a bit sooner.
        spawnTimer = NextSpawnDelay() * 0.5f;
    }

    private void Update()
    {
        if (customerPrefab == null || entryPoint == null || queueFront == null)
            return;

        float dt = Time.deltaTime;

        CleanUpQueue();
        UpdateSpawning(dt);
        UpdatePatience(dt);
        UpdateBuying(dt);
    }

    // ---------------------------------------------------------------- Spawning

    private void UpdateSpawning(float dt)
    {
        spawnTimer -= dt;
        if (spawnTimer > 0f)
            return;

        spawnTimer = NextSpawnDelay();

        if (spawnEnabled && queue.Count < maxQueueLength)
            SpawnCustomer();
    }

    private float NextSpawnDelay()
    {
        float min = Mathf.Min(spawnIntervalMin, spawnIntervalMax);
        float max = Mathf.Max(spawnIntervalMin, spawnIntervalMax);
        return Random.Range(min, max);
    }

    private void SpawnCustomer()
    {
        Customer customer = Instantiate(customerPrefab, entryPoint.position, Quaternion.identity);
        queue.Add(customer);

        routeBuffer.Clear();
        foreach (Transform point in pathPoints)
        {
            if (point != null)
                routeBuffer.Add(point.position);
        }
        Vector3 approach = routeBuffer.Count > 0 ? routeBuffer[routeBuffer.Count - 1] : entryPoint.position;
        routeBuffer.Add(GetSpotFor(customer, queue.Count - 1, approach));

        customer.Begin(routeBuffer);
    }

    // ---------------------------------------------------------------- Patience

    private void UpdatePatience(float dt)
    {
        // The clock only runs while there is nothing to buy.
        if (counter.HasStock)
            return;

        for (int i = queue.Count - 1; i >= 0; i--)
        {
            Customer customer = queue[i];
            if (customer.CurrentState != Customer.State.Waiting)
                continue;

            customer.WaitWithoutDessert += dt;

            if (customer.WaitWithoutDessert >= maxWaitWithoutDessert)
            {
                SoundPlayer.PlayAt(angrySFX, customer.transform.position, 1f, 0.1f);
                SendAway(customer, true);
            }
        }
    }

    // ---------------------------------------------------------------- Buying

    private void UpdateBuying(float dt)
    {
        if (queue.Count == 0)
        {
            buyTimer = 0f;
            return;
        }

        Customer front = queue[0];

        if (front.CurrentState != Customer.State.Waiting || !counter.HasStock)
        {
            buyTimer = 0f;
            return;
        }

        buyTimer += dt;
        if (buyTimer < buyDelay)
            return;

        buyTimer = 0f;

        if (!counter.TryTakeOne(out Vector3 from))
            return;

        ItemData item = counter.DessertItem;
        front.GiveItem(item);

        // The dessert flies to the customer and appears above the head on arrival.
        ItemFlyer flyer = ItemFlyer.Spawn(itemVisualPrefab, item, from, front.transform, Vector3.up * 0.9f,
            flyDuration, 0.4f, flyingSortingOrder, 1f, () =>
            {
                if (front != null)
                    front.ShowCarried(item);
            });

        if (flyer == null)
            front.ShowCarried(item);

        SoundPlayer.PlayAt(buySFX, front.transform.position, 1f, 0.1f);

        CashDesk desk = GetActiveCashDesk();

        if (desk != null)
        {
            // Go and pay: this counter's line no longer manages the customer.
            queue.Remove(front);
            waitingArea.Release(front);
            desk.Enqueue(front);
            RefreshSlots();
        }
        else
        {
            SendAway(front, false);
        }
    }

    /// <summary>
    /// The cash desk buyers should go to, or null if there is none open yet.
    /// Checked at every sale, because the desk can be unlocked during the game.
    /// </summary>
    private CashDesk GetActiveCashDesk()
    {
        if (cashDesk != null && cashDesk.isActiveAndEnabled)
            return cashDesk;

        // Not assigned (or still locked): use any open cash desk in the scene.
        CashDesk found = FindFirstObjectByType<CashDesk>();
        return found != null && found.isActiveAndEnabled ? found : null;
    }

    // ---------------------------------------------------------------- Queue

    /// <summary>Removes the customer from the line and sends it to the exit.</summary>
    private void SendAway(Customer customer, bool angry)
    {
        queue.Remove(customer);
        waitingArea.Release(customer);
        customer.Leave(BuildExitRoute(), angry);
        RefreshSlots();
    }

    private List<Vector3> BuildExitRoute()
    {
        // Back along the path points (in reverse) to the entry.
        List<Vector3> route = new List<Vector3>();

        for (int i = pathPoints.Count - 1; i >= 0; i--)
        {
            if (pathPoints[i] != null)
                route.Add(pathPoints[i].position);
        }

        route.Add(entryPoint.position);
        return route;
    }

    private void RefreshSlots()
    {
        if (!waitingArea.enabled)
        {
            for (int i = 0; i < queue.Count; i++)
                queue[i].MoveToSlot(GetSlotPosition(i));
            return;
        }

        // Only the customer whose turn it is moves (to the front). The others stay where they stand.
        if (queue.Count > 0 && queue[0] != frontCustomer)
        {
            frontCustomer = queue[0];
            waitingArea.Release(frontCustomer);
            frontCustomer.MoveToSlot(queueFront.position);
        }
    }

    /// <summary>Where a new customer at this place in the line should stand.</summary>
    private Vector3 GetSpotFor(Customer customer, int index, Vector3 from)
    {
        if (!waitingArea.enabled)
            return GetSlotPosition(index);

        if (index == 0)
        {
            frontCustomer = customer;
            return queueFront.position;
        }

        return waitingArea.Take(customer, from, queueFront.position);
    }

    private Vector3 GetSlotPosition(int index)
    {
        return queueFront.position + (Vector3)(queueSpacing * index);
    }

    private void CleanUpQueue()
    {
        bool removed = false;

        for (int i = queue.Count - 1; i >= 0; i--)
        {
            if (queue[i] == null)
            {
                queue.RemoveAt(i);
                removed = true;
            }
        }

        waitingArea.CleanUp();

        if (removed)
            RefreshSlots();
    }

    private void OnValidate()
    {
        if (spawnIntervalMax < spawnIntervalMin)
            spawnIntervalMax = spawnIntervalMin;
    }

#if UNITY_EDITOR
    // Yellow = queue spots, cyan = walking path from the entry.
    private void OnDrawGizmosSelected()
    {
        if (queueFront != null)
        {
            Gizmos.color = Color.yellow;

            if (waitingArea.enabled)
            {
                Gizmos.DrawWireSphere(queueFront.position, 0.2f);
                waitingArea.DrawGizmos(queueFront.position);
            }
            else
            {
                for (int i = 0; i < maxQueueLength; i++)
                    Gizmos.DrawWireSphere(GetSlotPosition(i), 0.2f);
            }
        }

        if (entryPoint == null)
            return;

        Gizmos.color = Color.cyan;
        Vector3 previous = entryPoint.position;
        Gizmos.DrawWireSphere(previous, 0.3f);

        foreach (Transform point in pathPoints)
        {
            if (point == null)
                continue;

            Gizmos.DrawLine(previous, point.position);
            previous = point.position;
        }

        if (queueFront != null)
            Gizmos.DrawLine(previous, GetSlotPosition(maxQueueLength - 1));
    }
#endif
}
