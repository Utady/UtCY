namespace ServiceLib.Handler;

/// <summary>
/// Groups the "All" list by subscription
/// </summary>
public static class ServerGroupHandler
{
    /// <summary>
    /// Group of servers without a subscription, or whose subscription no longer exists
    /// </summary>
    public const string NoSubId = "";

    /// <summary>
    /// Group ids in display order, including the ones without a server
    /// </summary>
    public static List<string> GetOrder(IEnumerable<SubItem> subItems, int? noSubSort)
    {
        var subs = subItems.OrderBy(t => t.Sort).ToList();
        var order = subs.Select(t => t.Id).ToList();
        var index = noSubSort is null ? order.Count : subs.TakeWhile(t => t.Sort < noSubSort).Count();
        order.Insert(index, NoSubId);
        return order;
    }

    /// <summary>
    /// Ids of the collapsed groups. A group that was not listed so far, because it has no server right now
    /// or none that matches the filter, keeps its state. Deleted subscriptions are left out.
    /// </summary>
    public static List<string> GetCollapsed(IEnumerable<string>? saved, IEnumerable<ServerGroupModel> listed, IEnumerable<SubItem> subItems)
    {
        var groups = listed.ToList();
        var known = subItems.Select(t => t.Id).Append(NoSubId).ToHashSet();
        return (saved ?? [])
            .Where(id => groups.All(t => t.Id != id))
            .Concat(groups.Where(t => !t.IsExpanded).Select(t => t.Id))
            .Where(known.Contains)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Moves a group past its nearest neighbour that is visible. Returns null when it is already at the edge.
    /// </summary>
    public static List<string>? Move(List<string> order, ICollection<string> visibleIds, string id, bool up)
    {
        var visible = order.Where(visibleIds.Contains).ToList();
        var index = visible.IndexOf(id);
        var target = index + (up ? -1 : 1);
        if (index < 0 || target < 0 || target >= visible.Count)
        {
            return null;
        }
        var result = order.Where(t => t != id).ToList();
        result.Insert(result.IndexOf(visible[target]) + (up ? 0 : 1), id);
        return result;
    }

    /// <summary>
    /// Stores the order. The subscription chips follow it as well.
    /// </summary>
    public static async Task<int> SaveOrder(Config config, List<string> order)
    {
        var subItems = await AppManager.Instance.SubItems() ?? [];
        foreach (var item in subItems)
        {
            item.Sort = (order.IndexOf(item.Id) + 1) * 10;
        }
        config.UiItem.NoSubGroupSort = (order.IndexOf(NoSubId) + 1) * 10;

        await SQLiteHelper.Instance.UpdateAllAsync(subItems);
        return await ConfigHandler.SaveConfig(config);
    }
}
