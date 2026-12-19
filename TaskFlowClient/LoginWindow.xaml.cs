using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace TaskFlowClient;

public partial class LoginWindow : Window
{
    private static HttpClient http => ApiClient.Client;

    public string LoggedInLogin { get; private set; } = "";
    public string LoggedInSip { get; private set; } = "";

    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => LoginBox.Focus();
    }

    private void LoginBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            PasswordBox.Focus();
            e.Handled = true;
        }
    }

    private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _ = DoLoginAsync();
            e.Handled = true;
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e) =>
        await DoLoginAsync();

    private async System.Threading.Tasks.Task DoLoginAsync()
    {
        var login = LoginBox.Text.Trim();
        var password = PasswordBox.Password;

        if (login.Length == 0)
        {
            SetStatus("Введите логин.", true);
            LoginBox.Focus();
            return;
        }
        if (password.Length == 0)
        {
            SetStatus("Введите пароль.", true);
            PasswordBox.Focus();
            return;
        }

        try
        {
            var response = await http.PostAsJsonAsync("/api/auth/login",
                new { login, password });

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                SetStatus("Неверный логин или пароль.", true);
                PasswordBox.Clear();
                PasswordBox.Focus();
                return;
            }
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            LoggedInLogin = payload.GetProperty("login").GetString() ?? login;
            LoggedInSip = payload.TryGetProperty("sipNumber", out var sip)
                ? sip.GetString() ?? ""
                : "";

            DialogResult = true;
        }
        catch (HttpRequestException)
        {
            SetStatus("Сервер недоступен. Проверьте, что он запущен.", true);
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка входа: " + ex.Message, true);
        }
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
