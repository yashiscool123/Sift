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

/// <summary>Query log and counters for the local DNS engine. Records persist through QueryHistoryStore.</summary>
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

    /// <summary>Replaces the session with persisted history ordered oldest first.</summary>
    public void Seed(IEnumerable<QueryRecord> records)
    {
        lock (_gate)
        {
            _records.Clear();
            foreach (var record in records)
            {
                _records.Enqueue(record);
                while (_records.Count > Capacity) _records.Dequeue();
            }
        }
        Changed?.Invoke(this, EventArgs.Empty);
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

    /// <summary>Removes records older than the retention window. Days &lt;= 0 keeps every record.</summary>
    public int PruneOlderThan(int days)
    {
        if (days <= 0) return 0;
        return Prune(DateTimeOffset.Now.AddDays(-days));
    }

    /// <summary>Removes records older than the cutoff time and returns how many were removed.</summary>
    public int Prune(DateTimeOffset cutoff)
    {
        int removed;
        lock (_gate)
        {
            var keep = _records.Where(r => r.Time >= cutoff).ToList();
            removed = _records.Count - keep.Count;
            if (removed == 0) return 0;
            _records.Clear();
            foreach (var record in keep) _records.Enqueue(record);
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return removed;
    }

    public int CountSince(DateTimeOffset since)
    {
        lock (_gate) return _records.Count(r => r.Time >= since);
    }

    public int BlockedCountSince(DateTimeOffset since)
    {
        lock (_gate) return _records.Count(r => r.Time >= since && r.Blocked);
    }

    /// <summary>Returns records newest first, with an optional blocked / allowed filter.</summary>
    public IReadOnlyList<QueryRecord> Snapshot(QueryFilter filter = QueryFilter.All, int limit = int.MaxValue)
    {
        lock (_gate)
        {
            var records = _records.ToArray();
            var list = new List<QueryRecord>(Math.Min(limit, records.Length));
            for (var i = records.Length - 1; i >= 0 && list.Count < limit; i--)
            {
                var r = records[i];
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
        "custom_app_rule" => "Per-app rule",
        "ad_filter" or "filter_list" => "Ad filter list",
        "ml_ads" => "ML classifier · Ads",
        "ml_telemetry" => "ML classifier · Telemetry",
        "ml_tracking" => "ML classifier · Tracking",
        "ml_phishing" => "ML classifier · Phishing",
        "ml_dga" => "ML classifier · DGA",
        "ml_classifier" => "ML classifier",
        "upstream_dns" => "Blocked by upstream DNS",
        "" => "Unknown reason",
        _ when blockedBy.StartsWith("ruleset:", StringComparison.OrdinalIgnoreCase) => "Ruleset: " + blockedBy[8..],
        _ => blockedBy,
    };

    /// <summary>Returns records oldest first for writing back to disk.</summary>
    public IReadOnlyList<QueryRecord> SnapshotOldestFirst()
    {
        lock (_gate) return _records.ToArray();
    }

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
