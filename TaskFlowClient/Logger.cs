using System;
using System.IO;

namespace TaskFlowClient;

public static class Logger
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO ", message);
    public static void Warn(string message) => Write("WARN ", message);
    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "logs");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"app-{DateTime.Now:yyyy-MM-dd}.log");
                File.AppendAllText(file,
                    $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch { /* журнал не должен ронять приложение */ }
    }
}
