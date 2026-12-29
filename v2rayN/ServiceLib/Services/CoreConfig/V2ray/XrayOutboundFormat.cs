namespace ServiceLib.Services.CoreConfig;

/// <summary>
/// Outbounds that somebody else has written, for example the provider of a subscription. Since 26.12.22 Xray refuses
/// the nested form with <c>vnext</c> or <c>servers</c> and ignores <c>mux</c>. The new form works with the versions
/// before too, so an update of the core does not end such a server.
/// </summary>
public static class XrayOutboundFormat
{
    // What the versions before used for "concurrency" when there was none
    private const int _defaultMuxConcurrency = 128;

    /// <summary>
    /// Brings the outbounds of a whole configuration into the new form
    /// </summary>
    /// <returns>Null when there is nothing to change, or when it cannot be read</returns>
    public static string? Update(string content)
    {
        try
        {
            if (JsonUtils.ParseJson(content) is not JsonObject config || config["outbounds"] is not JsonArray outbounds)
            {
                return null;
            }
            var isChanged = false;
            foreach (var outbound in outbounds)
            {
                isChanged |= Update(outbound as JsonObject);
            }
            return isChanged && JsonUtils.Serialize(config, nullValue: true) is { Length: > 0 } updated ? updated : null;
        }
        catch (ArgumentException)
        {
            // The same name twice in one object. Xray can read that.
            return null;
        }
    }

    /// <returns>Whether something was changed</returns>
    public static bool Update(JsonObject? outbound)
    {
        if (outbound?["protocol"] is not JsonValue || outbound["settings"] is not JsonObject settings)
        {
            return false;
        }
        var protocol = outbound["protocol"]!.ToString().ToLowerInvariant();
        return protocol switch
        {
            "vless" or "vmess" => Flatten(settings, "vnext", true) | AddMultiplex(settings, outbound["mux"] as JsonObject),
            "socks" or "http" => Flatten(settings, "servers", true),
            "trojan" or "shadowsocks" => Flatten(settings, "servers", false),
            _ => false,
        };
    }

    /// <summary>
    /// The settings of <c>multiplex</c> that do the same as those of <c>mux</c>. Null when all of it is off.
    /// </summary>
    /// <param name="concurrency">Below zero: not for TCP</param>
    /// <param name="xudpConcurrency">Without it UDP goes the way of TCP</param>
    /// <param name="xudpProxyUDP443">What happens to QUIC</param>
    public static Multiplex4Ray? GetMultiplex(int? concurrency, int? xudpConcurrency, string? xudpProxyUDP443)
    {
        var tcp = concurrency switch
        {
            null or 0 => _defaultMuxConcurrency,
            < 0 => 0,
            _ => concurrency.Value,
        };
        var udp = Math.Max(xudpConcurrency ?? 0, 0);
        return tcp == 0 && udp == 0
            ? null
            : new()
            {
                maxInnerConns = tcp > 0 ? tcp : null,
                xudpMaxInnerConns = udp > 0 ? udp : null,
                xudpProxyUDP443 = xudpProxyUDP443.IsNullOrEmpty() ? null : xudpProxyUDP443,
            };
    }

    private static bool Flatten(JsonObject settings, string listName, bool hasUsers)
    {
        if (!settings.ContainsKey(listName))
        {
            return false;
        }
        if (settings["address"] != null)
        {
            // This is the one that was used if there were both
            return settings.Remove(listName);
        }
        if (settings[listName] is not JsonArray { Count: 1 } servers || servers[0] is not JsonObject server)
        {
            // No version takes more than one
            return false;
        }

        List<JsonObject> parts = [server];
        if (hasUsers && server["users"] is JsonArray { Count: > 0 } users)
        {
            if (users.Count > 1 || users[0] is not JsonObject user)
            {
                return false;
            }
            parts.Add(user);
        }

        settings.Remove(listName);
        foreach (var (key, value) in parts.SelectMany(t => t))
        {
            if (!hasUsers || key != "users")
            {
                settings[key] = value?.DeepClone();
            }
        }
        return true;
    }

    private static bool AddMultiplex(JsonObject settings, JsonObject? mux)
    {
        if (settings.ContainsKey("multiplex") || JsonUtils.Deserialize<Mux4Ray>(mux?.ToJsonString()) is not { enabled: true } old
            || GetMultiplex(old.concurrency, old.xudpConcurrency, old.xudpProxyUDP443) is not { } multiplex)
        {
            return false;
        }
        settings["multiplex"] = JsonUtils.ParseJson(JsonUtils.Serialize(multiplex));
        return true;
    }
}
