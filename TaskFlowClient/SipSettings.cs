using System;
using System.IO;
using System.Text.Json;

namespace TaskFlowClient
{
    public class SipSettings
    {
        public string Server { get; set; } = "127.0.0.1";
        public string Login { get; set; } = "1001";
        public string Password { get; set; } = "ChangeMe_1001";
        public string DisplayName { get; set; } = "";   // логин пользователя для отображения

        public static SipSettings Current { get; private set; } = new SipSettings();

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TaskFlowClient", "sipsettings.json");

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    Current = JsonSerializer.Deserialize<SipSettings>(File.ReadAllText(FilePath)) ?? new SipSettings();
            }
            catch { Current = new SipSettings(); }
        }

        public static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
