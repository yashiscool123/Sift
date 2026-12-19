using System.Globalization;
using System.Net;
using System.Text;

namespace Sift.Core.GeoIp;

public sealed record GeoIpRecord(uint Start, uint End, string Country);

/// <summary>Sorted IPv4 range database built from sapics/ip-location-db CSV files.</summary>
public sealed class GeoIpDatabase
{
    private const string Magic = "SIFT-GEOIP-1";
    private readonly GeoIpRecord[] _records;

    public GeoIpDatabase(IEnumerable<GeoIpRecord> records)
    {
        _records = records.Where(r => r.End >= r.Start).OrderBy(r => r.Start).ToArray();
    }

    public int Count => _records.Length;

    public string? Lookup(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address)) return null;
        if (address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return null;
        var bytes = address.GetAddressBytes();
        var value = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        var low = 0;
        var high = _records.Length - 1;
        while (low <= high)
        {
            var mid = low + ((high - low) / 2);
            var record = _records[mid];
            if (value < record.Start) high = mid - 1;
            else if (value > record.End) low = mid + 1;
            else return record.Country;
        }
        return null;
    }

    public static GeoIpDatabase ParseCsv(Stream stream)
    {
        var records = new List<GeoIpRecord>();
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var parts = line.Split(',');
            if (parts.Length < 3) continue;
            if (!uint.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var start)) continue;
            if (!uint.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var end)) continue;
            var country = parts[2].Trim().ToUpperInvariant();
            if (country.Length != 2 || !char.IsLetter(country[0]) || !char.IsLetter(country[1])) continue;
            records.Add(new GeoIpRecord(start, end, country));
        }
        return new GeoIpDatabase(records);
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = path + ".tmp";
        using (var stream = File.Create(temp))
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: false))
        {
            writer.Write(Encoding.ASCII.GetBytes(Magic + "\n"));
            writer.Write(_records.Length);
            foreach (var record in _records)
            {
                writer.Write(record.Start);
                writer.Write(record.End);
                writer.Write((byte)record.Country[0]);
                writer.Write((byte)record.Country[1]);
            }
        }
        File.Move(temp, path, overwrite: true);
    }

    public static GeoIpDatabase? TryLoad(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: false);
            var header = Encoding.ASCII.GetString(reader.ReadBytes(Magic.Length + 1));
            if (header != Magic + "\n") return null;
            var count = reader.ReadInt32();
            if (count < 0 || count > 50_000_000) return null;
            var records = new List<GeoIpRecord>(count);
            for (var i = 0; i < count; i++)
            {
                var start = reader.ReadUInt32();
                var end = reader.ReadUInt32();
                var c0 = (char)reader.ReadByte();
                var c1 = (char)reader.ReadByte();
                records.Add(new GeoIpRecord(start, end, new string([c0, c1])));
            }
            return new GeoIpDatabase(records);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or EndOfStreamException)
        {
            return null;
        }
    }

    public static string CountryName(string code) => code.ToUpperInvariant() switch
    {
        "US" => "United States", "VN" => "Vietnam", "SG" => "Singapore", "JP" => "Japan", "GB" => "United Kingdom",
        "DE" => "Germany", "FR" => "France", "NL" => "Netherlands", "AU" => "Australia", "CA" => "Canada",
        "KR" => "South Korea", "TH" => "Thailand", "ID" => "Indonesia", "MY" => "Malaysia", "PH" => "Philippines",
        "TW" => "Taiwan", "CN" => "China", "IN" => "India", "BR" => "Brazil", "RU" => "Russia",
        "CH" => "Switzerland", "IT" => "Italy", "ES" => "Spain", "PL" => "Poland", "SE" => "Sweden",
        "NO" => "Norway", "FI" => "Finland", "DK" => "Denmark", "BE" => "Belgium", "AT" => "Austria",
        "IE" => "Ireland", "NZ" => "New Zealand", "HK" => "Hong Kong", "TR" => "Turkey", "UA" => "Ukraine",
        "ZA" => "South Africa", "MX" => "Mexico", "AE" => "United Arab Emirates", "SA" => "Saudi Arabia", "IL" => "Israel",
        _ => code.ToUpperInvariant(),
    };
}
