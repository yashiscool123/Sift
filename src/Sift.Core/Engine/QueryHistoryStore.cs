using System.Text;
using System.Text.Json;
using Sift.Core.Storage;

namespace Sift.Core.Engine;

/// <summary>Appends DNS query records to a JSONL file so logs and statistics survive restarts.</summary>
public sealed class QueryHistoryStore
{
    private readonly object _gate = new();
    private readonly string _path;
    private readonly JsonSerializerOptions _json = new() { WriteIndented = false };

    public QueryHistoryStore(string? path = null) => _path = path ?? AppPaths.QueryLogFile;

    public string Path => _path;

    public IReadOnlyList<QueryRecord> Load(int max = 5000)
    {
        lock (_gate)
        {
            if (!File.Exists(_path)) return [];
            var list = new List<QueryRecord>();
            try
            {
                using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string? line;
                while ((line = reader.ReadLine()) is not null)
                {
                    if (line.Length == 0) continue;
                    try
                    {
                        var record = JsonSerializer.Deserialize<QueryRecord>(line, _json);
                        if (record is not null && !string.IsNullOrWhiteSpace(record.Domain)) list.Add(record);
                    }
                    catch (JsonException)
                    {
                        // Skip a damaged line and keep the rest of the history.
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return [];
            }
            if (max > 0 && list.Count > max) list = list.GetRange(list.Count - max, max);
            return list;
        }
    }

    public void Append(QueryRecord record)
    {
        try
        {
            lock (_gate)
            {
                var dir = System.IO.Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(_path, JsonSerializer.Serialize(record, _json) + "\n", new UTF8Encoding(false));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Logging must never break DNS handling.
        }
    }

    public void Save(IEnumerable<QueryRecord> records)
    {
        try
        {
            lock (_gate)
            {
                var dir = System.IO.Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var body = new StringBuilder();
                foreach (var record in records) body.Append(JsonSerializer.Serialize(record, _json)).Append('\n');
                var temp = _path + ".tmp";
                File.WriteAllText(temp, body.ToString(), new UTF8Encoding(false));
                File.Move(temp, _path, overwrite: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Keep whatever history file is already on disk.
        }
    }

    public void Clear()
    {
        try
        {
            lock (_gate)
            {
                if (File.Exists(_path)) File.Delete(_path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No-op.
        }
    }
}
