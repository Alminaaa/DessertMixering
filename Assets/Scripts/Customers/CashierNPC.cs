
using UnityEngine;

/// <summary>
/// Represents an automated cashier.
///
/// The CashDesk handles all customer payments.
/// This component only provides cashier availability
/// and payment speed.
///
/// Activate this object to enable automatic payments.
/// </summary>
public class CashierNPC : MonoBehaviour
{
    [Header("Payment")]

    [Tooltip("Seconds required to process one customer payment.")]
    [SerializeField, Min(0.05f)]
    private float paymentDuration = 1.5f;

    public float PaymentDuration =>
        Mathf.Max(0.05f, paymentDuration);

    public bool IsAvailable =>
        isActiveAndEnabled;

    /// <summary>
    /// Changes the cashier's payment duration.
    /// Used by future cashier speed upgrades.
    /// </summary>
    public void SetPaymentDuration(float newDuration)
    {
        paymentDuration =
            Mathf.Max(0.05f, newDuration);
    }
}
