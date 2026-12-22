namespace ServiceLib.Models.Dto;

public class UpdateResult
{
    public bool Success { get; set; }
    public string? Msg { get; set; }
    public SemanticVersion? Version { get; set; }
    public string? Url { get; set; }

    /// <summary>
    /// Nothing to do, the installed version is the newest one
    /// </summary>
    public bool IsLatest { get; set; }

    public UpdateResult(bool success, string? msg)
    {
        Success = success;
        Msg = msg;
    }

    public UpdateResult(bool success, SemanticVersion? version)
    {
        Success = success;
        Version = version;
    }
}
