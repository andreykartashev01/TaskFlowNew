using System;
using System.IO;
using System.Text.Json;

namespace TaskFlowClient; // в TaskFlowAdmin: namespace TaskFlowAdmin;
                          // в TaskFlowWeb: namespace TaskFlowWeb;

public static class Config
{
    private const string Fallback = "http://localhost:8081";

    public static string ServerUrl { get; } = Load();

    private static string Load()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TaskFlow", "config.json");
        try
        {
            if (File.Exists(path))
            {
                var json = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
                if (json.TryGetProperty("serverUrl", out var value) &&
                    value.GetString() is { Length: > 0 } url)
                    return url.TrimEnd('/');
            }
        }
        catch
        {
            // битый конфиг — не повод падать, вернём запасной адрес
        }
        return Fallback;
    }
}
