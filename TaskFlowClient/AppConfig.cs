using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace TaskFlowClient;

public static class AppConfig
{
    public static string ApiUrl => LoadApiUrl();

    private static string LoadApiUrl()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "taskflow.json");

            if (!File.Exists(path))
            {
                return "http://localhost:8081/api/tasks";
            }

            var json = File.ReadAllText(path);
            var node = JsonNode.Parse(json);
            var server = node?["Server"]?.ToString();

            // Если сервер указан — формируем полный URL, иначе дефолт
            if (!string.IsNullOrWhiteSpace(server))
            {
                // TrimEnd('/') нужен, чтобы не получить двойной слэш, если пользователь поставил / в конце
                return server.TrimEnd('/') + "/api/tasks";
            }

            return "http://localhost:8081/api/tasks";
        }
        catch
        {
            // Любая ошибка (невалидный JSON, нет прав и т.д.) — молча возвращаем дефолт
            return "http://localhost:8081/api/tasks";
        }
    }
}
