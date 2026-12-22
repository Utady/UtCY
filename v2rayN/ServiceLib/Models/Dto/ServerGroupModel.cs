namespace ServiceLib.Models.Dto;

/// <summary>
/// A subscription as a group of the "All" list. The id is empty for servers without a subscription.
/// </summary>
public partial class ServerGroupModel : ReactiveObject
{
    public string Id { get; init; } = string.Empty;

    [Reactive]
    public partial string Name { get; set; }

    [Reactive]
    public partial bool IsExpanded { get; set; }

    [Reactive]
    public partial bool CanMoveUp { get; set; }

    [Reactive]
    public partial bool CanMoveDown { get; set; }

    // Read out by screen readers
    public override string ToString() => Name;
}
