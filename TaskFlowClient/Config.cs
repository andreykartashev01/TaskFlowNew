using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;

namespace TaskFlowClient;

public static class Config
{
    public static string ServerUrl { get; set; } = "http://localhost:8081";

    private static HttpClient? _http;

    public static HttpClient Http => _http ??= Create();

    private static HttpClient Create()
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(ServerUrl)
        };
        return client;
    }

    // Вызывать после сохранения новых настроек, если ServerUrl изменился
    public static void ReloadHttpClient()
    {
        _http?.Dispose();
        _http = Create();
    }

    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "TaskFlow");

    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    private class ConfigData
    {
        public string ServerUrl { get; set; } = "";
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static void Load()
    {
        try
        {
            if (!File.Exists(ConfigPath))
            {
                Save();
                return;
            }

            var json = File.ReadAllText(ConfigPath);
            var loaded = JsonSerializer.Deserialize<ConfigData>(json, JsonOptions);

            if (loaded != null && !string.IsNullOrWhiteSpace(loaded.ServerUrl))
                ServerUrl = loaded.ServerUrl;
        }
        catch (JsonException)
        {
            ServerUrl = "http://localhost:8081";
            Save();
        }
        catch (IOException)
        {
            ServerUrl = "http://localhost:8081";
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            var data = new ConfigData { ServerUrl = ServerUrl };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(data, JsonOptions));
        }
        catch (IOException)
        {
            // не смогли сохранить — работаем с текущими значениями в памяти
        }
    }
}
