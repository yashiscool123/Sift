using System.Globalization;
using System.Text.Json;

namespace Sift.Core.Engine;

/// <summary>Parses the line protocol printed by native/sift-engine.</summary>
public static class EngineLineParser
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static EngineEvent? Parse(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var text = line.Trim();

        if (text == "STOPPED") return new EngineStoppedEvent();
        if (text == "STATS") return new EngineStatsEvent("");
        if (text.StartsWith("STATS ", StringComparison.Ordinal))
            return new EngineStatsEvent(text[6..].Trim());

        if (text.StartsWith("READY ", StringComparison.Ordinal))
            return ParseReady(text[6..].Trim());

        if (text.StartsWith("RULES ", StringComparison.Ordinal))
            return ParseRules(text[6..]);

        if (text.StartsWith("QUERY ", StringComparison.Ordinal))
            return ParseQuery(text[6..]);

        if (text.StartsWith("ML ", StringComparison.Ordinal))
            return ParseMl(text[3..]);

        return null;
    }

    private static EngineEvent? ParseMl(string value)
    {
        MlPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<MlPayload>(value, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
        if (payload is null || string.IsNullOrWhiteSpace(payload.Domain)) return null;
        return new EngineMlEvent(payload.Domain, payload.Blocked ?? false, payload.Category ?? "", payload.Score ?? 0, payload.Micros ?? 0);
    }

    private static EngineEvent? ParseReady(string value)
    {
        var colon = value.LastIndexOf(':');
        if (colon <= 0 || colon == value.Length - 1) return null;
        var host = value[..colon].Trim();
        if (!int.TryParse(value[(colon + 1)..].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port))
            return null;
        if (host.Length == 0 || port is < 1 or > 65535) return null;
        return new EngineReadyEvent(host, port);
    }

    private static EngineEvent ParseRules(string value)
    {
        var loaded = 0;
        var skipped = 0;
        foreach (var part in value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith("loaded=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(part[7..], NumberStyles.Integer, CultureInfo.InvariantCulture, out loaded);
            else if (part.StartsWith("skipped=", StringComparison.OrdinalIgnoreCase))
                int.TryParse(part[8..], NumberStyles.Integer, CultureInfo.InvariantCulture, out skipped);
        }
        return new EngineRulesEvent(loaded, skipped);
    }

    private static EngineEvent? ParseQuery(string value)
    {
        QueryPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<QueryPayload>(value, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
        if (payload is null || string.IsNullOrWhiteSpace(payload.Domain)) return null;
        return new EngineQueryEvent(
            payload.Domain,
            payload.Blocked ?? false,
            payload.Qtype ?? 0,
            payload.Ms ?? 0,
            payload.App ?? "",
            payload.Ip ?? "",
            payload.BlockedBy ?? "");
    }

    private sealed class QueryPayload
    {
        public string? Domain { get; set; }
        public bool? Blocked { get; set; }
        public int? Qtype { get; set; }
        public long? Ms { get; set; }
        public string? App { get; set; }
        public string? Ip { get; set; }
        public string? BlockedBy { get; set; }
    }

    private sealed class MlPayload
    {
        public string? Domain { get; set; }
        public bool? Blocked { get; set; }
        public string? Category { get; set; }
        public int? Score { get; set; }
        public double? Micros { get; set; }
    }
}
