using System.Net;

namespace Sift.Core.Filters;

/// <summary>Extracts blocked domains from raw filter list files for URL filtering.</summary>
public static class FilterListDomainParser
{
    private static readonly char[] UrlSyntax = ['$', '/', '\\', '*'];

    public static HashSet<string> ParseFile(string path)
    {
        try
        {
            return ParseLines(File.ReadLines(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static HashSet<string> ParseLines(IEnumerable<string> lines)
    {
        var domains = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in lines)
        {
            var domain = ParseLine(line);
            if (domain is not null) domains.Add(domain);
        }
        return domains;
    }

    public static string? ParseLine(string line)
    {
        line = line.TrimStart('\uFEFF').Trim();
        if (line.Length == 0 || line[0] is '#' or '!') return null;
        if (line.StartsWith("@@", StringComparison.Ordinal)) return null;
        if (line.Contains("##", StringComparison.Ordinal) ||
            line.Contains("#@#", StringComparison.Ordinal) ||
            line.Contains("#?#", StringComparison.Ordinal) ||
            line.Contains("#$#", StringComparison.Ordinal) ||
            line.Contains("#%#", StringComparison.Ordinal)) return null;

        if (line.StartsWith("*.", StringComparison.Ordinal)) line = line[2..];
        if (line.StartsWith("server=/", StringComparison.Ordinal) ||
            line.StartsWith("address=/", StringComparison.Ordinal))
        {
            var clean = line.StartsWith("server=/", StringComparison.Ordinal) ? line[8..] : line[9..];
            var slash = clean.IndexOf('/');
            if (slash >= 0) line = clean[..slash];
        }
        if (line.IndexOfAny(UrlSyntax) >= 0 && !line.StartsWith("||", StringComparison.Ordinal)) return null;

        var isAbp = line.StartsWith("||", StringComparison.Ordinal);
        string domain;
        if (isAbp)
        {
            domain = line[2..];
            if (domain.StartsWith("*.", StringComparison.Ordinal)) domain = domain[2..];
            if (domain.StartsWith('*')) domain = domain[1..];
            if (domain.IndexOfAny(['/', '*', '?']) >= 0) return null;

            var dollar = domain.IndexOf('$');
            if (dollar >= 0)
            {
                var domainName = domain[..dollar];
                if (domainName.EndsWith('^')) domainName = domainName[..^1];
                var singleLabelTld = domainName.Length > 0 && !domainName.Contains('.');
                foreach (var rawOption in domain[(dollar + 1)..].Split(','))
                {
                    var option = rawOption.Trim().ToLowerInvariant();
                    if (option is "" or "important" or "all" or "dns" or "cname" or "network" ||
                        option.StartsWith("dnstype", StringComparison.Ordinal) ||
                        option.StartsWith("ctag", StringComparison.Ordinal) ||
                        (singleLabelTld && option.StartsWith("denyallow=", StringComparison.Ordinal)))
                        continue;
                    return null;
                }
                domain = domain[..dollar];
            }
            var caret = domain.IndexOf('^');
            if (caret >= 0) domain = domain[..caret];
        }
        else if (line.StartsWith("0.0.0.0 ", StringComparison.Ordinal) ||
                 line.StartsWith("127.0.0.1 ", StringComparison.Ordinal))
        {
            var fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            domain = fields.Length >= 2 ? fields[1] : "";
            var hash = domain.IndexOf('#');
            if (hash >= 0) domain = domain[..hash];
        }
        else if (!line.Any(c => c is ' ' or '\t') && line.Contains('.'))
        {
            domain = line;
        }
        else
        {
            return null;
        }

        domain = domain.Trim().ToLowerInvariant();
        if (domain.Length == 0 || domain is "localhost" or "localhost.localdomain" or "local" or "broadcasthost")
            return null;
        if (!domain.Contains('.') && !isAbp) return null;
        if (!IsValidDomain(domain)) return null;
        return domain;
    }

    private static bool IsValidDomain(string domain)
    {
        if (domain[0] >= '0' && domain[0] <= '9')
        {
            var digitsOrDots = domain.All(c => (c >= '0' && c <= '9') || c == '.');
            if (digitsOrDots && IPAddress.TryParse(domain, out _)) return false;
        }
        foreach (var label in domain.Split('.'))
        {
            if (label.Length == 0) return false;
            for (var i = 0; i < label.Length; i++)
            {
                var c = label[i];
                if ((c < 'a' || c > 'z') && (c < '0' || c > '9') && c is not ('-' or '_')) return false;
                if (c is '-' or '_' && (i == 0 || i == label.Length - 1)) return false;
            }
        }
        return true;
    }
}
