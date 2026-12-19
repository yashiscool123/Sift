using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Sift.Core.Vpn;

/// <summary>Parses the VPN Gate API CSV and server-list HTML into VpnServer records.</summary>
public static partial class VpnGateParser
{
    private static readonly Regex IpRegex = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex RowRegex = new(@"<tr>(.*?)</tr>", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex RemoteRegex = new(@"^\s*remote\s+(\S+)\s+(\d+)", RegexOptions.Multiline | RegexOptions.Compiled);

    [GeneratedRegex(@"<tr>(.*?)</tr>", RegexOptions.Singleline)]
    private static partial Regex RowPattern();

    public static IReadOnlyList<VpnServer> Parse(string apiCsv, string? html = null)
    {
        var servers = new Dictionary<string, VpnServer>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var rawLine in apiCsv.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith('#') || line.StartsWith('*')) continue;
            var fields = ParseCsvLine(line);
            if (fields.Count < 15) continue;
            var server = FromFields(fields);
            if (server is null) continue;
            servers[server.Id] = server;
            order.Add(server.Id);
        }

        if (!string.IsNullOrEmpty(html))
        {
            foreach (var support in ParseProtocols(html))
            {
                if (!servers.TryGetValue(support.Key, out var server)) continue;
                server.SupportsL2tp = support.Value.L2tp;
                server.SupportsOpenVpn = server.HasOpenVpnConfig || support.Value.OpenVpn;
                server.SupportsSstp = support.Value.Sstp;
                server.SupportsSoftEther = support.Value.SoftEther;
            }
        }

        return order.Select(id => servers[id]).ToList();
    }

    public static Dictionary<string, ProtocolSupport> ParseProtocols(string html)
    {
        var result = new Dictionary<string, ProtocolSupport>(StringComparer.OrdinalIgnoreCase);
        var rows = html.Contains("<tr>", StringComparison.Ordinal)
            ? RowRegex.Matches(html)
            : RowPattern().Matches(html);
        foreach (Match match in rows)
        {
            var row = match.Groups[1].Value;
            if (!row.Contains("vg_table_row_", StringComparison.Ordinal) || !row.Contains("width='32'", StringComparison.Ordinal))
                continue;
            var ipMatch = IpRegex.Match(row);
            if (!ipMatch.Success) continue;
            var ip = ipMatch.Value;
            if (!IPAddress.TryParse(ip, out var parsed)) continue;
            var support = new ProtocolSupport(
                row.Contains("howto_l2tp.aspx", StringComparison.OrdinalIgnoreCase),
                row.Contains("do_openvpn.aspx", StringComparison.OrdinalIgnoreCase),
                row.Contains("howto_sstp.aspx", StringComparison.OrdinalIgnoreCase),
                row.Contains("howto_softether.aspx", StringComparison.OrdinalIgnoreCase));
            result[parsed.ToString()] = support;
        }
        return result;
    }

    private static VpnServer? FromFields(List<string> f)
    {
        var ipText = f[1].Trim();
        if (!IPAddress.TryParse(ipText, out var ip)) return null;
        var normalizedIp = ip.ToString();
        var server = new VpnServer
        {
            Id = normalizedIp,
            HostName = f[0].Trim(),
            IP = normalizedIp,
            Score = ParseInt(f[2]),
            ApiPingMs = ParseInt(f[3]),
            SpeedMbps = ParseDouble(f[4]) / 1_000_000d,
            CountryLong = f[5].Trim(),
            CountryShort = f[6].Trim(),
            Sessions = ParseInt(f[7]),
            UptimeDays = ParseDouble(f[8]) / 86_400_000d,
            TotalUsers = (long)ParseDouble(f[9]),
            TotalTrafficGb = ParseDouble(f[10]) / 1_000_000_000d,
            LogPolicy = f[11].Trim(),
            Operator = f[12].Trim(),
            Message = f[13].Trim(),
        };

        var base64 = f[14].Trim();
        if (base64.Length > 0)
        {
            try
            {
                var config = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
                server.OpenVpnConfig = config;
                server.HasOpenVpnConfig = config.Length > 0;
                server.SupportsOpenVpn = server.HasOpenVpnConfig;
                var remote = RemoteRegex.Match(config);
                if (remote.Success)
                {
                    server.OpenVpnRemote = remote.Groups[1].Value;
                    server.OpenVpnPort = ParseInt(remote.Groups[2].Value);
                }
            }
            catch (FormatException)
            {
                // A bad base64 block only means this server has no usable OpenVPN config.
            }
        }
        return server;
    }

    public static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                    else inQuotes = false;
                }
                else current.Append(c);
                continue;
            }
            if (c == '"') { inQuotes = true; continue; }
            if (c == ',') { fields.Add(current.ToString()); current.Clear(); continue; }
            current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }

    private static int ParseInt(string text) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static double ParseDouble(string text) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    public readonly record struct ProtocolSupport(bool L2tp, bool OpenVpn, bool Sstp, bool SoftEther);
}
