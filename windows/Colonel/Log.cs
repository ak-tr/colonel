namespace Colonel;

/// Writes to %TEMP%\colonel.log when COLONEL_LOG is set. It never records what's typed outside a shortcode.
internal static class Log
{
    private static readonly string? path = Environment.GetEnvironmentVariable("COLONEL_LOG") is { Length: > 0 }
        ? Path.Combine(Path.GetTempPath(), "colonel.log") : null;
    private static readonly object gate = new();

    public static void Write(string message)
    {
        if (path == null) return;
        lock (gate) File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} [{Environment.CurrentManagedThreadId}] {message}\n");
    }
}
