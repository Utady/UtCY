namespace ServiceLib.Common;

public static class RuleFileUtils
{
    private const int MmdbMarkerRange = 128 * 1024;
    private static readonly byte[] _mmdbMarker = [0xAB, 0xCD, 0xEF, .. "MaxMind.com"u8];

    /// <summary>
    /// Tells a complete rule file from an error page or a file that was cut off.
    /// </summary>
    public static bool IsValid(string filePath, string fileName)
    {
        try
        {
            using var stream = File.OpenRead(filePath);
            return Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".srs" => StartsWith(stream, "SRS"u8),
                ".mmdb" or ".metadb" => HasMmdbMarker(stream),
                ".dat" => IsGeoList(stream),
                _ => stream.Length > 0,
            };
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(RuleFileUtils), ex);
            return false;
        }
    }

    private static bool StartsWith(Stream stream, ReadOnlySpan<byte> expected)
    {
        Span<byte> start = stackalloc byte[expected.Length];
        return stream.ReadAtLeast(start, start.Length, false) == start.Length && start.SequenceEqual(expected);
    }

    private static bool HasMmdbMarker(Stream stream)
    {
        stream.Seek(-Math.Min(stream.Length, MmdbMarkerRange), SeekOrigin.End);
        var end = new byte[Math.Min(stream.Length, MmdbMarkerRange)];
        stream.ReadExactly(end);
        return end.AsSpan().LastIndexOf(_mmdbMarker) >= 0;
    }

    /// <summary>
    /// geoip.dat and geosite.dat are a list of protobuf entries: 0x0A, the length, the data. The last one
    /// ends exactly at the end of the file.
    /// </summary>
    private static bool IsGeoList(Stream stream)
    {
        if (stream.Length == 0)
        {
            return false;
        }
        while (stream.Position < stream.Length)
        {
            if (stream.ReadByte() != 0x0A)
            {
                return false;
            }
            long length = 0;
            for (var shift = 0; ; shift += 7)
            {
                var part = stream.ReadByte();
                if (part < 0 || shift > 35)
                {
                    return false;
                }
                length |= (long)(part & 0x7F) << shift;
                if (part < 0x80)
                {
                    break;
                }
            }
            if (length > stream.Length - stream.Position)
            {
                return false;
            }
            stream.Seek(length, SeekOrigin.Current);
        }
        return true;
    }
}
