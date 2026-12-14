using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Player;
using Meitou.Simulation.Trading;

namespace Meitou.SentientSands;

/// <summary>
/// A shop's real goods, which the requests send as an NPC's <c>stock</c> and the deal's <c>SELL_ITEM</c> / <c>BUY_ITEM</c> take from and put into:
/// a squad shop's stock grid, or a building shop's stock containers (its <see cref="Shop.Stock"/> is only the trade window's copy). Money items
/// are not goods. Serial step only.
/// </summary>
static class ShopGoods
{
    /// <summary>The inventories that hold the shop's goods, in the shop's order (a container whose zone is not loaded is left out).</summary>
    public static List<Inventory> Boxes(World world, Shop shop)
    {
        if (shop.Building is null) return [shop.Stock];

        var boxes = new List<Inventory>(shop.Containers.Count);
        foreach (string id in shop.Containers)
        {
            if (world.Fixtures.Find(id)?.Contents is { } contents) boxes.Add(contents);
        }

        return boxes;
    }

    /// <summary>The shop's goods, without money items.</summary>
    public static IEnumerable<ItemInstance> Items(World world, Shop shop) =>
        Boxes(world, shop).SelectMany(box => box.All()).Where(item => item.ItemFunction != PlayerSystem.MoneyFunction);
}
