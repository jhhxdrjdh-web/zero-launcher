using System.Collections.Concurrent;
using System.IO;

namespace AetherStrap.Services;

public sealed record LogEntry(string Time, string Level, string Source, string Message);

public sealed class LogService
{
    private readonly ConcurrentQueue<LogEntry> _buffer = new();
    private readonly string _logFile;
    public event Action<LogEntry>? OnLog;

    public LogService()
    {
        AppPaths.EnsureAll();
        _logFile = Path.Combine(AppPaths.LogsDir, $"lumi-{DateTime.Now:yyyyMMdd}.log");
    }

    public void Info(string source, string msg) => Write("INFO", source, msg);
    public void Ok(string source, string msg) => Write("OK", source, msg);
    public void Warn(string source, string msg) => Write("WARN", source, msg);
    public void Error(string source, string msg) => Write("ERR", source, msg);

    private void Write(string level, string source, string msg)
    {
        var entry = new LogEntry(DateTime.Now.ToString("HH:mm:ss.fff"), level, source, msg);
        _buffer.Enqueue(entry);
        while (_buffer.Count > 500) _buffer.TryDequeue(out _);
        try { File.AppendAllText(_logFile, $"[{entry.Time}] [{level}] [{source}] {msg}{Environment.NewLine}"); } catch { }
        OnLog?.Invoke(entry);
    }

    public List<LogEntry> GetRecent() => _buffer.ToList();
    public void Clear() { while (_buffer.TryDequeue(out _)) { } }
}
