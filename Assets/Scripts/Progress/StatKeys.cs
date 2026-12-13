/// <summary>
/// Names of everything the game counts. Quests use these names to read progress.
///
/// Totals use the plain name ("sold"). Per-item counts add the item id
/// ("sold:puding_cooked"), so a quest can ask for "any dessert" or one kind.
/// </summary>
public static class StatKeys
{
    /// <summary>Desserts paid for at the cash desk.</summary>
    public const string Sold = "sold";

    /// <summary>Money received from any source.</summary>
    public const string MoneyEarned = "money_earned";

    /// <summary>Money paid for anything (upgrades, unlock zones...).</summary>
    public const string MoneySpent = "money_spent";

    /// <summary>Raw desserts picked up from defeated enemies.</summary>
    public const string Collected = "collected";

    /// <summary>Desserts that finished baking in an oven.</summary>
    public const string Baked = "baked";

    /// <summary>Cooked desserts the player put on a counter.</summary>
    public const string PlacedOnCounter = "placed_on_counter";

    /// <summary>Product price upgrades bought (any product).</summary>
    public const string PriceUpgrades = "upgrade_price";

    /// <summary>Tip box upgrades bought.</summary>
    public const string TipUpgrades = "upgrade_tip";

    /// <summary>Cashier speed upgrades bought.</summary>
    public const string CashierUpgrades = "upgrade_cashier";

    /// <summary>The per-item version of a stat, e.g. ForItem(Sold, "puding_cooked").</summary>
    public static string ForItem(string stat, string itemId)
    {
        return string.IsNullOrEmpty(itemId) ? stat : stat + ":" + itemId;
    }
}
