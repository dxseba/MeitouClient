using Meitou.Simulation.Items;

namespace Meitou.StackSort;

/// <summary>
/// Some grids' items as they lay (each item's record, cell and units, in list order), to notice that a grid changed since: a cycle's layout
/// no longer shown, a watched grid to search again. The simulation step compares it with the live grids every step without allocating.
/// </summary>
sealed class GridMark
{
    readonly (string Record, int X, int Y, int Quantity)[] _items;

    GridMark((string, int, int, int)[] items) => _items = items;

    /// <summary>
    /// The grids' items as they lie now.
    /// </summary>
    public static GridMark Of(List<Packer.Grid> grids)
    {
        var items = new List<(string, int, int, int)>();
        foreach (var grid in grids)
        {
            foreach (var item in grid.Inventory.Items)
            {
                if (item.Section == grid.Section) items.Add((item.Record, item.X, item.Y, item.Quantity));
            }
        }
        return new GridMark([.. items]);
    }

    /// <summary>
    /// Whether <paramref name="root"/>'s grids (as <see cref="Packer.Grids"/> takes them) still hold what this mark holds.
    /// </summary>
    public bool Matches(Inventory root, bool bag)
    {
        int at = 0;
        if (!bag && !Holds(root, "main", ref at)) return false;
        if (bag && root.Backpack?.Contents is { } contents && !Holds(contents, "backpack_content", ref at)) return false;

        return at == _items.Length;
    }

    bool Holds(Inventory inventory, string section, ref int at)
    {
        foreach (var item in inventory.Items)
        {
            if (item.Section != section) continue;
            if (at >= _items.Length || !Same(_items[at], item)) return false;

            at++;
        }
        return true;
    }

    static bool Same((string Record, int X, int Y, int Quantity) kept, ItemInstance item) =>
        kept.X == item.X && kept.Y == item.Y && kept.Quantity == item.Quantity && string.Equals(kept.Record, item.Record, StringComparison.Ordinal);
}
