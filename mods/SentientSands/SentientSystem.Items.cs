using Meitou.Data.Fcs;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Trading;

namespace Meitou.SentientSands;

/// <summary>
/// The item actions of a deal (server <c>chat/offers.py</c> <c>_acts</c>): <c>GIVE_ITEM: name: count</c> (the NPC hands over what it carries),
/// <c>SELL_ITEM</c> (from its shop's goods, <see cref="ShopGoods"/>), <c>SPAWN_ITEM: name</c> (a charity item, made), <c>TAKE_ITEM: name: count</c>
/// (from the player's speaker, or the squad mate after <c>&gt;</c>, to the NPC) and <c>BUY_ITEM</c> (into the shop's goods). Items are found by
/// their shown name; a deal that moves fewer than it names is posted and logged.
/// </summary>
sealed partial class SentientSystem
{
    Dictionary<string, string>? _recordByName;

    bool RunItem(World world, ChatAction a, CharacterCold npc)
    {
        var (name, count) = ItemArgs(a.Args);
        var player = Inventory(world, a.Holder.IsNone ? a.Player : a.Holder);
        List<Inventory?> carried = [npc.Inventory], speaker = [Inventory(world, a.Player)];
        IReadOnlyList<Inventory?> shop = TradeSystem.ShopOf(world, npc) is { } s ? (IReadOnlyList<Inventory?>)ShopGoods.Boxes(world, s) : carried;
        int moved = a.Name switch
        {
            "GIVE_ITEM" => Move(carried, speaker, name, count),
            "SELL_ITEM" => Move(shop, speaker, name, count),
            "TAKE_ITEM" => Move([player], carried, name, count),
            "BUY_ITEM" => Move([player], shop, name, count),
            "SPAWN_ITEM" => Spawn(speaker[0], name, count = Math.Max(1, count)),
            _ => -1,
        };
        if (moved < 0) return false;

        if (moved < count) Short(world, a.Name, name, moved, count);
        return true;
    }

    void Short(World world, string action, string name, int moved, int count)
    {
        world.Post($"The deal moved {moved} of {count} {name}.");
        log($"{action} {name}: moved {moved} of {count} (not held under that name, or no room)");
    }

    /// <summary>
    /// <c>name: count</c>, the count after the last colon, because a name can hold colons ("The Pacifier: Guidance For A Troublemaker",
    /// "WANTED: Tinfist"); without a number there the whole is the name and the count 1.
    /// </summary>
    static (string Name, int Count) ItemArgs(string args)
    {
        int colon = args.LastIndexOf(':');
        if (colon >= 0 && int.TryParse(args[(colon + 1)..].Trim(), out int count)) return (args[..colon].Trim(), count);

        return (args.Trim(), 1);
    }

    static Inventory? Inventory(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int s) ? world.Characters.Cold(s)?.Inventory : null;

    /// <summary>
    /// Moves up to <paramref name="count"/> units of the item named <paramref name="name"/> from the first of <paramref name="from"/> that holds
    /// it into the first of <paramref name="into"/> with room; returns the units moved (a unit no box has room for goes back).
    /// </summary>
    static int Move(IReadOnlyList<Inventory?> from, IReadOnlyList<Inventory?> into, string name, int count)
    {
        int moved = 0;
        while (moved < count && Find(from, name) is ({ } box, { } item))
        {
            int n = Math.Min(count - moved, item.Quantity);
            if (!Put(box, item, n, into)) break;

            moved += n;
        }

        return moved;
    }

    static (Inventory Box, ItemInstance Item)? Find(IReadOnlyList<Inventory?> boxes, string name)
    {
        foreach (var box in boxes)
        {
            if (box?.All().FirstOrDefault(i => Named(i, name)) is { } item) return (box, item);
        }

        return null;
    }

    /// <summary>Takes <paramref name="n"/> units of <paramref name="item"/> out of <paramref name="box"/> into the first of <paramref name="into"/>
    /// that takes them; false (they stay) when none does.</summary>
    static bool Put(Inventory box, ItemInstance item, int n, IReadOnlyList<Inventory?> into)
    {
        var moved = n == item.Quantity ? item : item.WithQuantity(n);
        if (ReferenceEquals(moved, item)) box.Remove(item);
        else item.Quantity -= n;

        if (into.Any(target => target?.Add(moved) == true)) return true;

        if (ReferenceEquals(moved, item)) box.Add(item);
        else item.Quantity += n;
        return false;
    }

    static bool Named(ItemInstance item, string name) =>
        string.Equals(item.ShownName(), name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Makes <paramref name="count"/> of the record named <paramref name="name"/> in <paramref name="into"/>; returns the units
    /// made.</summary>
    int Spawn(Inventory? into, string name, int count)
    {
        if (into is null || RecordNamed(name) is not { } record || population.Items.Create(record, count) is not { } item) return 0;

        return into.Add(item) ? count : 0;
    }

    string? RecordNamed(string name)
    {
        _recordByName ??= BuildNames();
        return _recordByName.GetValueOrDefault(name.Trim());
    }

    Dictionary<string, string> BuildNames()
    {
        FcsRecordType[] types = [FcsRecordType.Item, FcsRecordType.Weapon, FcsRecordType.Armour, FcsRecordType.Crossbow, FcsRecordType.Container,
            FcsRecordType.MapItem, FcsRecordType.LimbReplacement];
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in types.SelectMany(population.Db.OfType).OrderBy(r => r.StringId, StringComparer.Ordinal)) names.TryAdd(r.Name, r.StringId);

        return names;
    }
}
