using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(InteractionZone))]
public class TipBoxUpgradeZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private InteractionZone zone;
    [SerializeField] private TipBox tipBox;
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
        if (tipBox == null) tipBox = GetComponentInParent<TipBox>();
    }
    private void Update()
    {
        if (tipBox == null || zone == null || (SaveManager.Instance != null && !SaveManager.Instance.IsLoaded)) return;
        UpdatePayment(Time.deltaTime);
        RefreshUI();
    }
    private void UpdatePayment(float dt)
    {
        if (!zone.IsPlayerInside) { accumulator = 0; purchasedThisVisit = false; return; }
        if (requireReentry && purchasedThisVisit) return;
        var player = zone.Player;
        if (!tipBox.HasValidUpgrade || player == null) { accumulator = 0; return; }
        int previous = tipBox.TipLevel;
        float duration = Mathf.Max(0.1f, fillDuration);
        if (tipBox.RemainingCost == 0)
        {
            accumulator += dt;
            if (accumulator < duration) return;
            tipBox.PayUpgrade(0);
        }
        else
        {
            if (player.GetCount(tipBox.MoneyItem) <= 0) { accumulator = 0; return; }
            accumulator += tipBox.NextUpgradeCost / duration * dt;
            int requested = Mathf.FloorToInt(accumulator);
            if (requested <= 0) return;
            accumulator -= requested;
            if (tipBox.PayUpgrade(requested) > 0) SpawnCoin(player);
        }
        if (tipBox.TipLevel != previous) { purchasedThisVisit = true; accumulator = 0; }
    }
    private void SpawnCoin(PlayerInventory player)
    {
        if (Time.time < nextCoinTime) return;
        nextCoinTime = Time.time + coinInterval;
        if (itemVisualPrefab != null)
            ItemFlyer.Spawn(itemVisualPrefab, tipBox.MoneyItem, player.transform.position + Vector3.up * 0.6f,
                transform, Vector3.zero, 0.3f, 0.8f, flyingSortingOrder, 0.5f);
        SoundPlayer.Play(payTickSFX, 0.6f, 0.1f);
    }
    private void RefreshUI()
    {
        float target = tipBox.PaymentProgress01;
        displayedFill = lastLevel != tipBox.TipLevel ? target : Mathf.MoveTowards(displayedFill, target, fillSmoothing * Time.deltaTime);
        lastLevel = tipBox.TipLevel;
        if (fillImage != null) fillImage.fillAmount = displayedFill;
        SetText(costLabel, tipBox.IsMaxed ? "MAX" : tipBox.IsLocked ? "LOCKED" : !tipBox.HasValidUpgrade ? "N/A" : tipBox.RemainingCost.ToString());
        SetText(titleLabel, "TIP");
        SetText(levelLabel, $"Lv. {tipBox.TipLevel}/{tipBox.UnlockedTipLevelLimit}");
        SetText(valueLabel, tipBox.IsLocked || tipBox.IsMaxed ? tipBox.CurrentTipAmount.ToString() : $"{tipBox.CurrentTipAmount} → {tipBox.NextTipAmount}");
    }
    private static void SetText(TMP_Text label, string value) { if (label != null && label.text != value) label.text = value; }
    private void OnDisable() { accumulator = 0; nextCoinTime = 0; purchasedThisVisit = false; lastLevel = -1; }
}
