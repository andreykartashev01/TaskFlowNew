using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;

namespace TaskFlowClient;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => ServerUrlBox.Text = Config.ServerUrl;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var url = ServerUrlBox.Text.Trim();

        if (url.Length == 0 || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
        {
            SetStatus("Введите корректный адрес, например http://localhost:8081", true);
            return;
        }

        Config.ServerUrl = url.TrimEnd('/');
        Config.Save();
        SetStatus("Сохранено. Перезапустите клиент и админку, чтобы адрес применился.", false);
    }

    private void RunAdminButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var adminPath = ""; // var adminPath  = "C:\\new\\TaskFlow\\TaskFlowAdmin\\bin\\Debug\\net11.0-windows\\TaskFlowAdmin.exe";  //FindAdminPath();

            var nearby = Path.Combine(AppContext.BaseDirectory, "Admin\\TaskFlowAdmin.exe");
            if (File.Exists(nearby)) adminPath = nearby;
            
            if (adminPath is null)
            {
                MsgBox.Info("Админка", "Не найден TaskFlowAdmin.exe. Убедитесь, что проект TaskFlowAdmin собран.");
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = adminPath,
                UseShellExecute = true
            });

            SetStatus("Административная консоль запущена.", false);
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось запустить админку: " + ex.Message, true);
        }
    }

/*    private static string? FindAdminPath()
    {
        // 1. Рядом с клиентом (после публикации)
        var nearby = Path.Combine(AppContext.BaseDirectory, "TaskFlowAdmin.exe");
        if (File.Exists(nearby)) return nearby;

        // 2. Любая сборка в bin\Debug соседнего проекта (режим разработки)
        var solutionDir = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", ".."));
        var adminBin = Path.Combine(solutionDir, "TaskFlowAdmin", "bin");

        if (Directory.Exists(adminBin))
        {
            var exe = Directory.EnumerateFiles(adminBin, "TaskFlowAdmin.exe",
                SearchOption.AllDirectories).FirstOrDefault();
            if (exe is not null) return exe;
        }

        return null;
    }*/
    private static string? FindAdminPath()
    {
        var nearby = Path.Combine(AppContext.BaseDirectory, "TaskFlowAdmin.exe");
        return File.Exists(nearby) ? nearby : null;
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            isError
                ? System.Windows.Media.Color.FromRgb(0xC4, 0x48, 0x5A)
                : System.Windows.Media.Color.FromRgb(0x3D, 0x5A, 0x98));
    }
}
