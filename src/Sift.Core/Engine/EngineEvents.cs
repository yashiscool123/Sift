namespace Sift.Core.Engine;

public enum EngineState
{
    Stopped,
    Starting,
    Running,
    Faulted,
}

/// <summary>One parsed stdout line from the Go engine helper.</summary>
public abstract record EngineEvent;

public sealed record EngineRulesEvent(int Loaded, int Skipped) : EngineEvent;

public sealed record EngineReadyEvent(string Host, int Port) : EngineEvent;

public sealed record EngineQueryEvent(
    string Domain,
    bool Blocked,
    int QType,
    long Ms,
    string App,
    string Ip,
    string BlockedBy) : EngineEvent;

public sealed record EngineStatsEvent(string Raw) : EngineEvent;

public sealed record EngineMlEvent(
    string Domain,
    bool Blocked,
    string Category,
    int Score,
    double Micros) : EngineEvent;

public sealed record EngineStoppedEvent : EngineEvent;
