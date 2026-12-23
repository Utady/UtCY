namespace ServiceLib.Handler;

/// <param name="Min">The least that is of use</param>
/// <param name="Content">With this nothing in the column is cut</param>
/// <param name="Wanted">The width of the user</param>
/// <param name="Rank">
/// 0 is always shown. The higher the number, the sooner the column steps aside, together with the others of its rank.
/// </param>
public sealed record FitColumn(string Name, double Min, double Content, double Wanted, int Rank)
{
    /// <summary>
    /// For a column that says nothing new: it is shown only when nothing else is cut
    /// </summary>
    public const int Spare = 99;
}

/// <summary>
/// Fits the columns of the server list into the window, so that nothing is cut or has to be scrolled sideways
/// </summary>
public static class ColumnFitHandler
{
    /// <summary>
    /// Widths of the columns that are shown. Room to spare goes to the columns that are cut first, then to all.
    /// </summary>
    public static Dictionary<string, double> Fit(double available, IEnumerable<FitColumn> columns)
    {
        var ordered = columns.OrderBy(t => t.Rank).ToList();
        var shown = ordered.TakeWhile(t => t.Rank == 0
            || ordered.Where(c => c.Rank <= t.Rank)
                .Sum(c => t.Rank == FitColumn.Spare && c.Rank < t.Rank ? Math.Max(c.Min, c.Content) : c.Min) <= available).ToList();

        var min = shown.Sum(t => t.Min);
        var wanted = shown.Sum(t => Math.Max(t.Min, t.Wanted));
        var cut = shown.Sum(t => Math.Max(0, t.Content - Math.Max(t.Min, t.Wanted)));
        var filled = Math.Clamp(available - wanted, 0, cut);
        return shown.ToDictionary(t => t.Name, t =>
        {
            var width = Math.Max(t.Min, t.Wanted);
            if (wanted <= available)
            {
                if (cut > 0)
                {
                    width += Math.Max(0, t.Content - width) * filled / cut;
                }
                return Math.Floor(width * available / (wanted + filled));
            }
            var share = wanted > min ? Math.Max(0, available - min) / (wanted - min) : 0;
            return Math.Floor(t.Min + ((width - t.Min) * share));
        });
    }

    /// <summary>
    /// The column the user has dragged gets its new width, the other ones share the rest. None is hidden by it.
    /// </summary>
    public static Dictionary<string, double> Resize(double available, IEnumerable<FitColumn> shown, string name, double width)
    {
        var columns = shown.ToList();
        var others = columns.Where(t => t.Name != name).Select(t => t with { Rank = 0 }).ToList();
        var min = columns.First(t => t.Name == name).Min;
        var fixedWidth = Math.Floor(Math.Clamp(width, min, Math.Max(min, available - others.Sum(t => t.Min))));

        var widths = others.Count > 0 ? Fit(available - fixedWidth, others) : [];
        widths[name] = fixedWidth;
        return widths;
    }
}
