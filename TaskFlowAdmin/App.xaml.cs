using System;
using System.Windows;
namespace TaskFlowAdmin;


public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow = new MainWindow();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MsgBox.Info("TaskFlow Admin", $"Ошибка при запуске:\n\n{ex}");
            Shutdown();
        }
    }
}
