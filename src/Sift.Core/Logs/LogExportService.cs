using System.Globalization;
using System.Text;
using Sift.Core.Engine;

namespace Sift.Core.Logs;

/// <summary>Writes DNS query logs as RFC 4180 CSV with spreadsheet formula protection.</summary>
public static class LogExportService
{
    public static readonly IReadOnlyList<string> Headers =
        ["Time", "Domain", "Status", "Block Reason", "App", "Package Name", "Query Type", "Response Time (ms)", "Resolved IP", "Country"];

    public static string ToCsv(IEnumerable<QueryRecord> records, Func<string, string?>? countryLookup = null)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", Headers.Select(EscapeCsv)));
        foreach (var r in records)
        {
            var status = r.Blocked ? "Blocked" : "Allowed";
            var reason = r.Blocked ? QuerySession.BlockReasonLabel(r.BlockedBy) : "-";
            var qtype = QueryTypeName(r.QType);
            var ip = r.Ip.Length > 0 ? r.Ip : "-";
            var country = ip == "-" ? "-" : countryLookup?.Invoke(ip) ?? "-";
            if (country.Length == 0) country = "-";
            var row = new[]
            {
                r.Time.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                r.Domain,
                status,
                reason,
                "System",
                "-",
                qtype,
                r.Ms.ToString(CultureInfo.InvariantCulture),
                ip,
                country,
            };
            builder.AppendLine(string.Join(",", row.Select(EscapeCsv)));
        }
        return builder.ToString();
    }

    public static void WriteCsv(string path, IEnumerable<QueryRecord> records, Func<string, string?>? countryLookup = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(path, ToCsv(records, countryLookup), new UTF8Encoding(false));
    }

    public static string EscapeCsv(string? value)
    {
        var text = value ?? "";
        var neutral = text.StartsWith('=') || text.StartsWith('+') || text.StartsWith('@') ||
                      (text.StartsWith('-') && text.Length > 1 && !text[1..].All(c => char.IsDigit(c) || c == '.'));
        if (neutral) text = "'" + text;
        if (text.Contains(',') || text.Contains('"') || text.Contains('\n') || text.Contains('\r'))
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        return text;
    }

    public static string QueryTypeName(int qtype) => qtype switch
    {
        1 => "A",
        2 => "NS",
        5 => "CNAME",
        6 => "SOA",
        12 => "PTR",
        15 => "MX",
        16 => "TXT",
        28 => "AAAA",
        65 => "HTTPS",
        _ => qtype.ToString(CultureInfo.InvariantCulture),
    };
}
