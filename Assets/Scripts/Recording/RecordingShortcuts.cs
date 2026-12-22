using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Keyboard shortcuts to jump to any part of the game for video recording. Editor only.
/// Made by Tools/Recording/Add Recording Shortcuts To Scene.
///
///   F1  +1000 money
///   F2  finish the current quest group (level up)
///   F3  open every unlock zone that is waiting for money (not the second kitchen)
///   F4  give the mixer
///   F5  "Kitchen ready":   tutorial done, donut oven + stand open, stands filled
///   F6  "Croissant gate":  level 3, croissant area waiting for its 200, money to open it all
///   F7  "Everything open": level 5, all zones open, lots of money, stands filled, tips waiting
///   F8  fill the stands and ovens, put tips in the tip box
///   T   open the tip box window (adds tips if it is empty)
///   G   fail ad setup: stands emptied, customers lose patience fast, the bag is full
///   H   hide / show the screen UI        K   slow motion on / off
///
/// The jumps only go forward. Start again with Tools/Recording/New Game (Delete Save).
/// </summary>
public class RecordingShortcuts : MonoBehaviour
{
#if UNITY_EDITOR
    [SerializeField, Range(0.1f, 1f)] private float slowMotionScale = 0.5f;

    private const string CroissantAreaId = "unlock_croissant_area";
    private const string SecondKitchenId = "kitchen_2";

    private bool busy;
    private bool uiHidden;
    private bool slowMotion;
    private CanvasGroup canvasGroup;

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || busy)
            return;

        if (kb.f1Key.wasPressedThisFrame) AddMoney(1000);
        if (kb.f2Key.wasPressedThisFrame) FinishGroup();
        if (kb.f3Key.wasPressedThisFrame) OpenWaitingZones(false);
        if (kb.f4Key.wasPressedThisFrame) GiveMixer();
        if (kb.f5Key.wasPressedThisFrame) StartCoroutine(Jump(1, false, 500, "Kitchen ready"));
        if (kb.f6Key.wasPressedThisFrame) StartCoroutine(Jump(3, true, 1200, "Croissant gate"));
        if (kb.f7Key.wasPressedThisFrame) StartCoroutine(Jump(5, false, 20000, "Everything open"));
        if (kb.f8Key.wasPressedThisFrame) FillStands();
        if (kb.tKey.wasPressedThisFrame) OpenTipBox();
        if (kb.gKey.wasPressedThisFrame) FailSetup();
        if (kb.hKey.wasPressedThisFrame) ToggleUI();
        if (kb.kKey.wasPressedThisFrame) ToggleSlowMotion();
    }

    // ---------------------------------------------------------------- Jumps

    private IEnumerator Jump(int targetLevel, bool keepCroissantClosed, int money, string label)
    {
        busy = true;
        CameraDirector.Suppressed = true;
        Debug.Log($"[Recording] '{label}' ...");

        GiveMixer();
        yield return null;

        QuestManager quests = QuestManager.Instance;

        for (int step = 0; step < 50; step++)
        {
            // Opening a zone shows the next one: repeat until nothing is waiting.
            while (OpenWaitingZones(keepCroissantClosed) > 0)
                yield return null;

            if (quests == null || quests.Level >= targetLevel || quests.AllGroupsDone)
                break;

            quests.DebugFinishCurrentGroup();
            yield return null;
            yield return null;
        }

        while (OpenWaitingZones(keepCroissantClosed) > 0)
            yield return null;

        AddMoney(money);

        if (!keepCroissantClosed)
            FillStands();

        SaveManager.MarkDirty();
        CameraDirector.Suppressed = false;
        busy = false;
        Debug.Log($"[Recording] '{label}' ready. Level {(quests != null ? quests.Level : 0)}");
    }

    private int OpenWaitingZones(bool keepCroissantClosed)
    {
        int opened = 0;

        foreach (UnlockZone zone in FindObjectsByType<UnlockZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (zone.CurrentState != UnlockZone.State.Visible)
                continue;

            if (zone.SaveId.Contains(SecondKitchenId))
                continue;

            if (keepCroissantClosed && zone.SaveId == CroissantAreaId)
                continue;

            zone.ForceUnlock();
            opened++;
        }

        return opened;
    }

    // ---------------------------------------------------------------- Single actions

    private void AddMoney(int amount)
    {
        PlayerInventory player = PlayerInventory.Instance;
        ItemData money = FindMoney();
        if (player == null || money == null || amount <= 0)
            return;

        player.TryAdd(money, amount);
        Debug.Log($"[Recording] +{amount} money");
    }

    private void FinishGroup()
    {
        if (QuestManager.Instance == null)
            return;

        GiveMixer();
        QuestManager.Instance.DebugFinishCurrentGroup();
        Debug.Log($"[Recording] Level {QuestManager.Instance.Level}");
    }

    private void GiveMixer()
    {
        MixerPickup pickup = FindAnyObjectByType<MixerPickup>(FindObjectsInactive.Include);
        if (pickup != null)
            pickup.ForcePick();
    }

    /// <summary>Open stands get cooked desserts, ovens get raw ones, the tip box gets tips.</summary>
    private void FillStands()
    {
        foreach (CounterStand counter in FindObjectsByType<CounterStand>(FindObjectsSortMode.None))
        {
            if (counter.IsAvailable && counter.DessertItem != null && counter.StockCount < 20)
                counter.DepositCooked(counter.DessertItem, 20 - counter.StockCount, counter.transform.position);
        }

        foreach (OvenStand oven in FindObjectsByType<OvenStand>(FindObjectsSortMode.None))
        {
            ItemData raw = GetField<ItemData>(oven, "rawItem");
            if (oven.IsAvailable && raw != null && oven.QueuedCount < 8)
                oven.DepositRaw(raw, 8 - oven.QueuedCount, oven.transform.position);
        }

        TipBox tipBox = FindAnyObjectByType<TipBox>();
        if (tipBox != null && tipBox.IsAvailable && tipBox.StoredTips < 100)
            tipBox.AddTip(150);

        Debug.Log("[Recording] Stands, ovens and tip box filled");
    }

    /// <summary>Opens the tip collect window from anywhere (the tip box must be open in the game).</summary>
    private void OpenTipBox()
    {
        TipBox tipBox = FindAnyObjectByType<TipBox>();
        TipCollectUI ui = TipCollectUI.Instance;

        if (tipBox == null || !tipBox.IsAvailable)
        {
            Debug.LogWarning("[Recording] The tip box is not open yet (quest group B). Press F7 first.");
            return;
        }

        if (ui == null)
        {
            Debug.LogWarning("[Recording] No TipCollectUI in the scene (Tools/Tip Box/Create Tip Collect UI).");
            return;
        }

        if (tipBox.StoredTips <= 0)
            tipBox.AddTip(150);

        ui.TryOpen(tipBox);
    }

    /// <summary>
    /// For the fail / frustration ad: every stand is emptied, waiting customers get angry
    /// after 1.5 seconds and the player's bag is full of raw desserts (capacity popup).
    /// Changes the game state: start a new game afterwards if needed.
    /// </summary>
    private void FailSetup()
    {
        foreach (CustomerLine line in FindObjectsByType<CustomerLine>(FindObjectsSortMode.None))
            line.maxWaitWithoutDessert = 1.5f;

        foreach (CounterStand counter in FindObjectsByType<CounterStand>(FindObjectsSortMode.None))
            while (counter.StockCount > 0 && counter.TryTakeOne(out _)) { }

        PlayerInventory player = PlayerInventory.Instance;
        OvenStand oven = FindAnyObjectByType<OvenStand>();
        ItemData raw = oven != null ? GetField<ItemData>(oven, "rawItem") : null;

        if (player != null && raw != null)
        {
            if (player.FreeSpace > 0)
                player.TryAdd(raw, player.FreeSpace);

            player.TryAdd(raw, 1); // already full: shows the capacity popup
        }

        Debug.Log("[Recording] Fail setup: stands empty, customers impatient, bag full");
    }

    private void ToggleUI()
    {
        if (canvasGroup == null)
        {
            BusinessUpgradeUI ui = FindAnyObjectByType<BusinessUpgradeUI>(FindObjectsInactive.Include);
            Canvas canvas = ui != null ? ui.GetComponentInParent<Canvas>(true) : null;
            if (canvas == null)
                return;

            canvas = canvas.rootCanvas;
            canvasGroup = canvas.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = canvas.gameObject.AddComponent<CanvasGroup>();
        }

        // Only invisible: the joystick still works.
        uiHidden = !uiHidden;
        canvasGroup.alpha = uiHidden ? 0f : 1f;
    }

    private void ToggleSlowMotion()
    {
        slowMotion = !slowMotion;
        Time.timeScale = slowMotion ? slowMotionScale : 1f;
    }

    private void OnDisable()
    {
        CameraDirector.Suppressed = false;
    }

    // ---------------------------------------------------------------- Helpers

    private static ItemData FindMoney()
    {
        CashDesk desk = FindAnyObjectByType<CashDesk>(FindObjectsInactive.Include);
        return desk != null ? GetField<ItemData>(desk, "moneyItem") : null;
    }

    private static T GetField<T>(object target, string field) where T : class
    {
        var info = target.GetType().GetField(field,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        return info != null ? info.GetValue(target) as T : null;
    }
#endif
}
