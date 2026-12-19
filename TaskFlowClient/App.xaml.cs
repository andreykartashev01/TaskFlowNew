namespace TaskFlowClient;

using System;
using System.IO;
using System.Windows;

public partial class App : Application
{
    public static string CurrentUser { get; private set; } = "";
    public static string CurrentSip { get; private set; } = "";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnExplicitShutdown; // пока логин — приложение не живёт на окнах

        SipSettings.Load();

        SipCallService.Instance.IncomingCall += () => Dispatcher.BeginInvoke(() =>
        {
            var win = new CallWindow(SipCallService.Instance.IncomingNumber ?? "неизвестный", true);
            win.Show();
        });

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
            CurrentSip = login.LoggedInSip;

           // MsgBox.Info("Диагностика", $"SIP-номер из логина: '{CurrentSip}'");

            // SIP: подключаемся только после входа.
            // SIP-аккаунт = номер пользователя из БД, отображаемое имя = логин.
            if (!string.IsNullOrEmpty(CurrentSip))
            {
                SipSettings.Current.Login = CurrentSip;
                SipSettings.Current.Password = CurrentSip; // пароль экстеншена = номеру (как 101/102 в pbxconfig.json)
                SipCallService.Instance.Connect();
            }
            // Без номера — не подключаемся к АТС: входящих не будет,
            // исходящие через клиентский стек тоже не нужны, книга продолжает работать.
            SipSettings.Current.DisplayName = CurrentUser;
            SipSettings.Save();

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
