using System.Globalization;

namespace Sift.Core.Engine;

public enum QueryFilter
{
    All,
    Blocked,
    Allowed,
}

public sealed record QueryRecord(
    DateTimeOffset Time,
    string Domain,
    bool Blocked,
    int QType,
    long Ms,
    string Ip,
    string BlockedBy);

/// <summary>In-memory log and counters for the current local test session. Nothing is written to disk.</summary>
public sealed class QuerySession
{
    private readonly object _gate = new();
    private readonly Queue<QueryRecord> _records = new();

    public QuerySession(int capacity = 500) => Capacity = Math.Max(1, capacity);

    public int Capacity { get; }
    public event EventHandler? Changed;

    public int Count { get { lock (_gate) return _records.Count; } }

    public int BlockedCount
    {
        get
        {
            lock (_gate) return _records.Count(r => r.Blocked);
        }
    }

    public void Add(EngineQueryEvent e) =>
        Add(new QueryRecord(DateTimeOffset.Now, e.Domain, e.Blocked, e.QType, e.Ms, e.Ip, e.BlockedBy));

    public void Add(QueryRecord record)
    {
        lock (_gate)
        {
            _records.Enqueue(record);
            while (_records.Count > Capacity) _records.Dequeue();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (_records.Count == 0) return;
            _records.Clear();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Returns records newest first, with an optional blocked / allowed filter.</summary>
    public IReadOnlyList<QueryRecord> Snapshot(QueryFilter filter = QueryFilter.All, int limit = int.MaxValue)
    {
        lock (_gate)
        {
            var list = new List<QueryRecord>(Math.Min(limit, _records.Count));
            for (var i = _records.Count - 1; i >= 0 && list.Count < limit; i--)
            {
                var r = _records.ElementAt(i);
                if (filter == QueryFilter.Blocked && !r.Blocked) continue;
                if (filter == QueryFilter.Allowed && r.Blocked) continue;
                list.Add(r);
            }
            return list;
        }
    }

    public static string FormatBlockRate(int blocked, int total) =>
        total <= 0 ? "0%" : $"{Math.Round(blocked * 100.0 / total, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)}%";

    public static string BlockReasonLabel(string blockedBy) => blockedBy switch
    {
        "custom_block" => "Custom rule",
        "ad_filter" or "filter_list" => "Ad filter list",
        "" => "Unknown reason",
        _ => blockedBy,
    };

    public IReadOnlyList<string> TopBlocked(int limit = 5)
    {
        lock (_gate)
        {
            return _records.Where(r => r.Blocked)
                .GroupBy(r => r.Domain, StringComparer.OrdinalIgnoreCase)
                .Select(g => (Domain: g.Key, Count: g.Count()))
                .OrderByDescending(x => x.Count).ThenBy(x => x.Domain, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(x => $"{x.Domain} — {x.Count}")
                .ToList();
        }
    }

    public IReadOnlyList<string> BlockReasons(int limit = 5)
    {
        lock (_gate)
        {
            return _records.Where(r => r.Blocked)
                .GroupBy(r => BlockReasonLabel(r.BlockedBy))
                .Select(g => (Label: g.Key, Count: g.Count()))
                .OrderByDescending(x => x.Count).ThenBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
                .Take(limit)
                .Select(x => $"{x.Label} — {x.Count}")
                .ToList();
        }
    }
}
