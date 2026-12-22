
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Handles manual and automated customer payments.
///
/// Customers wait in one shared queue.
/// The player can take payments manually.
/// An active cashier can take payments automatically.
///
/// All payments are processed here to prevent
/// duplicate payments for the same customer.
/// </summary>
public class CashDesk : MonoBehaviour
{
    [Header("Money")]
    [Tooltip("The money item (Money).")]
    [SerializeField] private ItemData moneyItem;

    [Header("Tip Box")]
    [SerializeField] private TipBox tipBox;

    [Header("Payment")]
    [Tooltip("Seconds to take one manual payment.")]
    [Min(0.05f)]
    public float paymentDuration = 0.5f;

    [Header("Cashier")]
    [Tooltip("Optional automated cashier.")]
    [SerializeField] private CashierNPC cashier;

    [Header("References (zone auto-filled if empty)")]

    [Tooltip("The payment circle behind the desk.")]
    [SerializeField] private InteractionZone zone;

    [Tooltip("Where the first customer in line stands.")]
    [SerializeField] private Transform queueFront;

    [Tooltip("Distance from one queue spot to the next.")]
    [SerializeField] private Vector2 queueSpacing =
        new Vector2(0f, -0.8f);

    [Tooltip("Queue spots. Extra customers wait at the last spot.")]
    [SerializeField, Min(1)]
    private int maxQueueSlots = 10;

    [Tooltip("Customers waiting to pay stand in a loose group instead of a straight line.")]
    [SerializeField] private CrowdSpots waitingArea = new CrowdSpots();

    private Customer frontCustomer;

    [Tooltip("Where paid customers walk to and disappear.")]
    [SerializeField] private Transform exitPoint;

    [Tooltip("Optional corner points from the desk to the exit.")]
    [SerializeField] private List<Transform> exitPathPoints =
        new List<Transform>();

    [Header("Visuals")]

    [Tooltip("Small sprite prefab for the flying money.")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;

    [SerializeField, Min(0.05f)]
    private float flyDuration = 0.35f;

    [SerializeField]
    private int flyingSortingOrder = 20;

    [SerializeField]
    private AudioClip paySFX;

    public IReadOnlyList<Customer> Queue => queue;

    public bool HasCashier =>
        cashier != null &&
        cashier.IsAvailable;

        public bool IsCashierWorking =>
    cashier != null && cashier.IsWorking;

    public bool IsManualPaymentActive =>
        zone != null &&
        zone.IsPlayerInside;

    public bool IsAutomaticPaymentActive =>
    IsCashierWorking &&
    !IsManualPaymentActive;


    public bool IsProcessingPayment { get; private set; }

    public float PaymentProgress01 { get; private set; }

    private bool showingBar;

    private Customer processingCustomer;

    private readonly List<Customer> queue =
        new List<Customer>();

    private void Awake()
    {
        if (zone == null)
            zone = GetComponentInChildren<InteractionZone>();

        if (moneyItem == null ||
            queueFront == null ||
            exitPoint == null ||
            zone == null)
        {
            Debug.LogError(
                $"[CashDesk] {name}: Money Item, Queue Front, " +
                "Exit Point and a payment zone are required.",
                this);
        }
    }

    /// <summary>
    /// A customer with a dessert arrives to pay.
    /// </summary>
    public void Enqueue(Customer customer)
    {
        if (customer == null ||
            queue.Contains(customer))
            return;

        queue.Add(customer);

        Vector3 spot;

        if (!waitingArea.enabled)
        {
            spot = GetSlotPosition(queue.Count - 1);
        }
        else if (queue.Count == 1)
        {
            frontCustomer = customer;
            spot = queueFront.position;
        }
        else
        {
            spot = waitingArea.Take(customer, customer.transform.position, queueFront.position);
        }

        customer.JoinQueue(spot);
    }

    // ------------------------------------------------ Price

    /// <summary>
    /// Returns the current selling price,
    /// including stand upgrades.
    /// </summary>
    public static int GetPrice(ItemData item)
    {
        if (item == null)
            return 0;

        StandUpgrade upgrade =
            StandUpgrade.FindForProduct(item);

        if (upgrade != null)
            return upgrade.CurrentSellPrice;

        return Mathf.Max(0, item.sellPrice);
    }

    private void Update()
    {
        CleanUpQueue();

        UpdatePayment(Time.deltaTime);
    }

    // ------------------------------------------------ Payment

    private void UpdatePayment(float dt)
    {
        Customer front =
            queue.Count > 0
                ? queue[0]
                : null;

        bool manualPayment =
            IsManualPaymentActive;

        bool automaticPayment = IsCashierWorking;

        PlayerInventory inventory =
            PlayerInventory.Instance;

        bool canPay =
            front != null &&
            front.CurrentState == Customer.State.Waiting &&
            inventory != null &&
            moneyItem != null &&
            (manualPayment || automaticPayment);

        if (!canPay)
        {
            ResetPayment();
            return;
        }

        // A new customer always starts a new payment.
        if (processingCustomer != front)
        {
            ResetPayment();

            processingCustomer = front;
        }

        IsProcessingPayment = true;

        // Manual payment takes priority when the player
        // is inside the payment zone.
        float duration = manualPayment
            ? Mathf.Max(0.05f, paymentDuration)
            : cashier.PaymentDuration;

        // Normalized progress allows a safe transition
        // between manual and automated payment.
        PaymentProgress01 = Mathf.Clamp01(
            PaymentProgress01 + dt / duration);

        if (manualPayment)
        {
            ShowBar(PaymentProgress01);
        }
        else
        {
            HideBar();
        }

        if (PaymentProgress01 < 1f)
            return;

        // Only one payment is processed for this customer.
        bool paymentSucceeded =
            TakePayment(front, inventory, manualPayment);

        if (paymentSucceeded)
        {
            ResetPayment();
        }
    }

    private bool TakePayment(
        Customer customer,
        PlayerInventory player,
        bool manualPayment)
    {
        if (customer == null ||
            player == null ||
            moneyItem == null)
            return false;

        // Only the current front customer may pay.
        if (queue.Count == 0 ||
            queue[0] != customer)
            return false;

        int productPrice = GetPrice(customer.CarriedItem);

        int tipAmount = tipBox != null
         ? tipBox.GetTipForSale()
         : 0;

        // The tip does not go to the player: it collects in the tip box.
        int amount = productPrice;

        // Real inventory transaction.
        if (amount > 0)
        {
            if (!player.TryAdd(moneyItem, amount))
                return false;

            // Flying money is visual only.
            Transform target = manualPayment
                ? player.transform
                : cashier.transform;

            ItemFlyer.Spawn(
                itemVisualPrefab,
                moneyItem,
                customer.transform.position +
                    Vector3.up * 0.8f,
                target,
                Vector3.up * 0.6f,
                flyDuration,
                0.5f,
                flyingSortingOrder,
                0.6f);
        }

        if (tipAmount > 0)
        {
            tipBox.AddTip(tipAmount);

            ItemFlyer.Spawn(
                itemVisualPrefab,
                moneyItem,
                customer.transform.position +
                    Vector3.up * 0.8f,
                null,
                tipBox.CoinTarget,
                flyDuration,
                0.5f,
                flyingSortingOrder,
                0.45f);
        }

        GameStats.Record(StatKeys.Sold, 1, customer.CarriedItem);
        SoundPlayer.PlayAt(paySFX, transform.position, 1f, 0.1f);

        queue.Remove(customer);
        waitingArea.Release(customer);

        customer.Leave(
            BuildExitRoute(),
            false);

        RefreshSlots();

        return true;
    }

    private void ResetPayment()
    {
        PaymentProgress01 = 0f;

        IsProcessingPayment = false;

        processingCustomer = null;

        HideBar();
    }

    // ------------------------------------------------ Queue

    private Vector3 GetSlotPosition(int index)
    {
        int slot = Mathf.Min(
            index,
            maxQueueSlots - 1);

        return queueFront.position +
               (Vector3)(queueSpacing * slot);
    }

    private void RefreshSlots()
    {
        if (!waitingArea.enabled)
        {
            for (int i = 0; i < queue.Count; i++)
            {
                queue[i].MoveToSlot(
                    GetSlotPosition(i));
            }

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

    private List<Vector3> BuildExitRoute()
    {
        List<Vector3> route =
            new List<Vector3>();

        foreach (Transform point in exitPathPoints)
        {
            if (point != null)
                route.Add(point.position);
        }

        route.Add(exitPoint.position);

        return route;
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

    // ------------------------------------------------ Player progress bar

    private void ShowBar(float progress)
    {
        if (PlayerProgressBar.Instance == null)
            return;

        PlayerProgressBar.Instance.Show(
            this,
            progress);

        showingBar = true;
    }

    private void HideBar()
    {
        if (!showingBar)
            return;

        showingBar = false;

        if (PlayerProgressBar.Instance != null)
        {
            PlayerProgressBar.Instance.Hide(this);
        }
    }

    private void OnDisable()
    {
        ResetPayment();
    }

#if UNITY_EDITOR

    private void OnDrawGizmosSelected()
    {
        // Yellow = customer queue positions.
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
                for (int i = 0; i < maxQueueSlots; i++)
                {
                    Gizmos.DrawWireSphere(
                        GetSlotPosition(i),
                        0.2f);
                }
            }
        }

        // Cyan = customer exit route.
        if (exitPoint == null)
            return;

        Gizmos.color = Color.cyan;

        Vector3 previous = queueFront != null
            ? queueFront.position
            : transform.position;

        foreach (Transform point in exitPathPoints)
        {
            if (point == null)
                continue;

            Gizmos.DrawLine(
                previous,
                point.position);

            previous = point.position;
        }

        Gizmos.DrawLine(
            previous,
            exitPoint.position);

        Gizmos.DrawWireSphere(
            exitPoint.position,
            0.3f);
    }

#endif
}
