using System.Net.Http;

namespace TaskFlowClient;

public static class ApiClient
{
    private static HttpClient? _client;

    public static HttpClient Client => _client ??= Create();

    private static HttpClient Create()
    {
        var client = new HttpClient();
        client.BaseAddress = new Uri(Config.ServerUrl);
        return client;
    }

    // вызывать после сохранения настроек, если адрес менялся
    public static void Reload()
    {
        _client?.Dispose();
        _client = Create();
    }
}


