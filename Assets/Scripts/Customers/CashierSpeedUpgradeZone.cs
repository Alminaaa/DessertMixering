using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(InteractionZone))]
public class CashierSpeedUpgradeZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private CashierNPC cashier;
    [Header("Payment")]
    [SerializeField, Min(0.1f)] private float fillDuration = 2f;
    [SerializeField] private bool requireReentry = true;
    [Header("UI")]
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text costLabel;
    [SerializeField] private TMP_Text titleLabel;
    [SerializeField] private TMP_Text levelLabel;
    [SerializeField] private TMP_Text valueLabel;
    [SerializeField, Min(0.1f)] private float fillSmoothing = 3f;
    [Header("Payment Visuals (Optional)")]
    [SerializeField] private SpriteRenderer itemVisualPrefab;
    [SerializeField, Min(0.02f)] private float coinInterval = 0.06f;
    [SerializeField] private int flyingSortingOrder = 20;
    [SerializeField] private AudioClip payTickSFX;
    private float accumulator, nextCoinTime, displayedFill;
    private bool purchasedThisVisit;
    private int lastLevel = -1;

    private void Awake()
    {
        if (zone == null) zone = GetComponent<InteractionZone>();
        if (cashier == null) cashier = GetComponentInParent<CashierNPC>();
    }
    private void Update()
    {
        if (cashier == null || zone == null || (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)) return;
        UpdatePayment(Time.deltaTime);
        RefreshUI();
    }
    private void UpdatePayment(float dt)
    {
        if (!zone.IsPlayerInside) { accumulator = 0; purchasedThisVisit = false; return; }
        if (requireReentry && purchasedThisVisit) return;
        var player = zone.Player;
        if (!cashier.HasValidUpgrade || player == null) { accumulator = 0; return; }
        int previous = cashier.SpeedLevel;
        float duration = Mathf.Max(0.1f, fillDuration);
        if (cashier.RemainingCost == 0)
        {
            accumulator += dt;
            if (accumulator < duration) return;
            cashier.PayUpgrade(0);
        }
        else
        {
            if (player.GetCount(cashier.MoneyItem) <= 0) { accumulator = 0; return; }
            accumulator += cashier.NextUpgradeCost / duration * dt;
            int requested = Mathf.FloorToInt(accumulator);
            if (requested <= 0) return;
            accumulator -= requested;
            if (cashier.PayUpgrade(requested) > 0) SpawnCoin(player);
        }
        if (cashier.SpeedLevel != previous) { purchasedThisVisit = true; accumulator = 0; }
    }
    private void SpawnCoin(PlayerInventory player)
    {
        if (Time.time < nextCoinTime) return;
        nextCoinTime = Time.time + coinInterval;
        if (itemVisualPrefab != null)
            ItemFlyer.Spawn(itemVisualPrefab, cashier.MoneyItem, player.transform.position + Vector3.up * 0.6f,
                transform, Vector3.zero, 0.3f, 0.8f, flyingSortingOrder, 0.5f);
        SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
    }
    private void RefreshUI()
    {
        float target = cashier.PaymentProgress01;
        displayedFill = lastLevel != cashier.SpeedLevel ? target : Mathf.MoveTowards(displayedFill, target, fillSmoothing * Time.deltaTime);
        lastLevel = cashier.SpeedLevel;
        if (fillImage != null) fillImage.fillAmount = displayedFill;
        SetText(costLabel, cashier.IsMaxed ? "MAX" : cashier.IsLocked ? "LOCKED" : !cashier.HasValidUpgrade ? "N/A" : cashier.RemainingCost.ToString());
        SetText(titleLabel, "SPEED");
        SetText(levelLabel, $"Lv. {cashier.SpeedLevel}/{cashier.UnlockedSpeedLevelLimit}");
        SetText(valueLabel, cashier.IsLocked || cashier.IsMaxed ? cashier.PaymentDuration.ToString("0.##") + "s" : $"{cashier.PaymentDuration:0.##}s → {cashier.NextPaymentDuration:0.##}s");
    }
    private static void SetText(TMP_Text label, string value) { if (label != null && label.text != value) label.text = value; }
    private void OnDisable() { accumulator = 0; nextCoinTime = 0; purchasedThisVisit = false; lastLevel = -1; }
}
