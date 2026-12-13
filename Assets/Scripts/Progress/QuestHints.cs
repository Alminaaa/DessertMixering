using UnityEngine;

/// <summary>
/// Finds where in the kitchen a quest task happens, for the hint button.
/// The place is chosen from the task type, so nothing has to be set up in the scene:
/// sell / money -> cash desk, collect -> nearest enemy area, bake -> oven,
/// place -> counter, price -> the stand's upgrade zone, tip -> tip box,
/// cashier -> cashier, unlock -> the unlock zone.
/// Only visible (active) objects are used.
/// </summary>
public static class QuestHints
{
    /// <summary>True if a place was found for this task.</summary>
    public static bool TryGetPosition(QuestTask task, out Vector3 position)
    {
        position = Vector3.zero;

        if (task == null)
            return false;

        switch (task.goal)
        {
            case QuestGoal.Sell:
            case QuestGoal.EarnMoney:
            case QuestGoal.SpendMoney:
                return TryGet(Object.FindFirstObjectByType<CashDesk>(), out position);

            case QuestGoal.Collect:
                return TryGetNearestEnemyArea(out position);

            case QuestGoal.Bake:
                return TryGet(FindOven(task.item), out position);

            case QuestGoal.PlaceOnCounter:
                return TryGet(FindCounter(task.item), out position);

            case QuestGoal.BuyPriceUpgrades:
            case QuestGoal.ReachPriceLevel:
                return TryGet(FindPriceZone(task.item), out position);

            case QuestGoal.BuyTipUpgrades:
            case QuestGoal.ReachTipLevel:
                if (TryGet(Object.FindFirstObjectByType<TipBoxUpgradeZone>(), out position))
                    return true;
                return TryGet(Object.FindFirstObjectByType<TipBox>(), out position);

            case QuestGoal.BuyCashierUpgrades:
            case QuestGoal.ReachCashierLevel:
                if (TryGet(Object.FindFirstObjectByType<CashierSpeedUpgradeZone>(), out position))
                    return true;
                if (TryGet(FindZone("unlock_cashier"), out position))
                    return true;
                return TryGet(Object.FindFirstObjectByType<CashDesk>(), out position);

            case QuestGoal.UnlockZone:
                return TryGet(FindZone(task.zoneId), out position);
        }

        return false;
    }

    private static bool TryGet(Component target, out Vector3 position)
    {
        position = target != null ? target.transform.position : Vector3.zero;
        return target != null;
    }

    private static Component FindOven(ItemData cookedItem)
    {
        // The oven of a product carries its StandUpgrade.
        foreach (StandUpgrade stand in Object.FindObjectsByType<StandUpgrade>(FindObjectsSortMode.None))
        {
            if (cookedItem == null || stand.ProductItem == cookedItem)
                return stand;
        }

        return Object.FindFirstObjectByType<OvenStand>();
    }

    private static Component FindCounter(ItemData dessertItem)
    {
        CounterStand any = null;

        foreach (CounterStand counter in Object.FindObjectsByType<CounterStand>(FindObjectsSortMode.None))
        {
            if (dessertItem == null || counter.DessertItem == dessertItem)
                return counter;

            any = counter;
        }

        return any;
    }

    private static Component FindPriceZone(ItemData product)
    {
        StandUpgradeZone fallback = null;

        foreach (StandUpgradeZone zone in Object.FindObjectsByType<StandUpgradeZone>(FindObjectsSortMode.None))
        {
            StandUpgrade stand = zone.Stand;

            if (stand == null || (product != null && stand.ProductItem != product))
                continue;

            // Prefer a stand that can still be upgraded.
            if (!stand.IsPriceLocked && !stand.IsPriceMaxed)
                return zone;

            if (fallback == null)
                fallback = zone;
        }

        return fallback;
    }

    private static Component FindZone(string saveId)
    {
        if (string.IsNullOrEmpty(saveId))
            return null;

        foreach (UnlockZone zone in Object.FindObjectsByType<UnlockZone>(FindObjectsSortMode.None))
        {
            if (zone.SaveId == saveId && zone.CurrentState == UnlockZone.State.Visible)
                return zone;
        }

        return null;
    }

    private static bool TryGetNearestEnemyArea(out Vector3 position)
    {
        position = Vector3.zero;

        Vector3 from = PlayerInventory.Instance != null ? PlayerInventory.Instance.transform.position : Vector3.zero;
        float best = float.MaxValue;
        bool found = false;

        foreach (EnemyArea area in EnemyArea.All)
        {
            if (area == null || !area.isActiveAndEnabled)
                continue;

            Vector3 center = area.Bounds.center;
            float distance = (center - from).sqrMagnitude;

            if (distance < best)
            {
                best = distance;
                position = center;
                found = true;
            }
        }

        return found;
    }
}
