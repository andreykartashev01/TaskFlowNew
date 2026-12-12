using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TaskFlowClient;

public static class Auth
{
    public static string CurrentUser { get; private set; } = "";

    public static void Logout()
    {
        CurrentUser = "";
    }


    private static HttpClient http => ApiClient.Client;

    public static bool TryLogin(string login, string password)
    {
        var users = LoadUsers();
        if (users.ValueKind != JsonValueKind.Object) return false;

        if (users.TryGetProperty(login, out var stored) &&
            string.Equals(stored.GetString(), Hash(password),
                StringComparison.OrdinalIgnoreCase))
        {
            CurrentUser = login;
            return true;
        }
        return false;
    }

    private static JsonElement LoadUsers()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "users.json");

        if (!File.Exists(path))
        {
            // Первый запуск: создаём admin / admin
            File.WriteAllText(path,
                "{\n  \"admin\": \"39695db8e02e1e35c8a189ec555b14878034b514693c5920bf1b1598e71f6bff\"\n}");
        }

        try
        {
            return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
        }
        catch
        {
            Logger.Warn("users.json повреждён — вход заблокирован");
            return default;
        }
    }

    private static string Hash(string password) =>
        Convert.ToHexString(SHA256.HashData(
            Encoding.UTF8.GetBytes("taskflow:" + password)));
}
