using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TaskFlowClient;

public class Contact
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string Note { get; set; } = "";
}

public static class PhonebookStore
{
    private static string PathFor(string user)
    {
        var safe = string.Join("_", user.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TaskFlowClient", $"phonebook_{safe}.json");
    }

    public static List<Contact> Load(string user)
    {
        var path = PathFor(user);
        if (!File.Exists(path)) return new List<Contact>();
        try
        {
            return JsonSerializer.Deserialize<List<Contact>>(File.ReadAllText(path))
                   ?? new List<Contact>();
        }
        catch
        {
            Logger.Warn($"Не удалось прочитать справочник для {user}");
            return new List<Contact>();
        }
    }

    public static void Save(string user, List<Contact> contacts)
    {
        var path = PathFor(user);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(contacts,
            new JsonSerializerOptions { WriteIndented = true }));
    }
}
