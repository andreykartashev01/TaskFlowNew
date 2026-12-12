namespace TaskFlowClient;

using System;
using System.IO;
using System.Windows;

public partial class App : Application
{
    public static string CurrentUser { get; private set; } = "";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown; // пока логин — приложение не живёт на окнах

        var login = new LoginWindow();
        if (login.ShowDialog() != true)
        {
            Shutdown(); // закрыл логин — честно закрываем сами
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose; // дальше рулит главное окно

        try
        {
            CurrentUser = login.LoggedInLogin;
            var main = new MainWindow(CurrentUser)
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            MainWindow = main;
            main.Show();
        }
        catch (Exception ex)
        {
            MsgBox.Info("TaskFlow", $"Не удалось открыть главное окно.\n\n{ex.Message}");
            Shutdown();
        }
    }
}

