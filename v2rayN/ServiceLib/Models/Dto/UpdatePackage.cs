namespace ServiceLib.Models.Dto;

/// <summary>
/// A downloaded and checked update that is not installed yet.
/// </summary>
public record UpdatePackage(ECoreType CoreType, SemanticVersion Version, string FileName);

/// <summary>
/// A new core that was unpacked and tried. <see cref="Folder"/> holds the files to install.
/// </summary>
public record PreparedCore(ECoreType CoreType, SemanticVersion Version, string Folder, string ExeName);
