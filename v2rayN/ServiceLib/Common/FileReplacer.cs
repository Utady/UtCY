namespace ServiceLib.Common;

/// <summary>
/// Replaces files by renaming the old ones first. A file in use can be renamed but not overwritten,
/// and every step can be undone when a later one fails.
/// </summary>
public sealed class FileReplacer
{
    private const int Attempts = 12;
    private static readonly TimeSpan _pause = TimeSpan.FromMilliseconds(250);
    private readonly List<(string Target, string? Old)> _steps = [];

    public async Task Replace(string source, string target)
    {
        await Remove(target);
        await Retry(() => File.Move(source, target));
    }

    public async Task Remove(string target)
    {
        string? old = null;
        if (File.Exists(target))
        {
            old = $"{target}.{Guid.NewGuid().ToString("N")[..8]}.old";
            await Retry(() => File.Move(target, old));
        }
        _steps.Add((target, old));
    }

    /// <summary>
    /// Puts all the old files back.
    /// </summary>
    public void Rollback()
    {
        foreach (var (target, old) in Enumerable.Reverse(_steps))
        {
            try
            {
                File.Delete(target);
                if (old != null)
                {
                    File.Move(old, target);
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(FileReplacer), ex);
            }
        }
        _steps.Clear();
    }

    /// <summary>
    /// Deletes the old files. One that is still in use stays until <see cref="CleanUp"/> runs.
    /// </summary>
    public void Finish()
    {
        foreach (var (_, old) in _steps)
        {
            TryDelete(old);
        }
        _steps.Clear();
    }

    /// <summary>
    /// Deletes old files that an earlier update could not delete.
    /// </summary>
    public static void CleanUp(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }
        foreach (var file in Directory.GetFiles(folder, "*.old"))
        {
            if (Regex.IsMatch(file, @"\.[0-9a-f]{8}\.old$"))
            {
                TryDelete(file);
            }
        }
    }

    public static void TryDelete(string? file)
    {
        try
        {
            if (file != null)
            {
                File.Delete(file);
            }
        }
        catch
        {
            // Still in use
        }
    }

    /// <summary>
    /// The reason in words. The texts of .NET are left out of the app to keep it small.
    /// </summary>
    public static string GetReason(Exception ex)
    {
        return ex switch
        {
            InvalidDataException or EndOfStreamException => ResUI.MsgUpdateDamaged,
            FileNotFoundException => ex.Message,
            IOException or UnauthorizedAccessException => ResUI.MsgUpdateFileInUse,
            _ => ex.Message,
        };
    }

    private static async Task Retry(Action action)
    {
        for (var i = 1; ; i++)
        {
            try
            {
                action();
                return;
            }
            catch (Exception ex) when (i < Attempts && ex is IOException and not FileNotFoundException or UnauthorizedAccessException)
            {
                await Task.Delay(_pause);
            }
        }
    }
}
