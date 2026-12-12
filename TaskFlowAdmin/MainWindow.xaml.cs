using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace TaskFlowAdmin;

public partial class MainWindow : Window
{
    private readonly HttpClient http = new()
    {
        BaseAddress = new Uri(Config.ServerUrl)
    };

    private List<string> logins = new();
    private string selectedLogin = "";

    public MainWindow()
    {
        InitializeComponent();
        ServerText.Text = Config.ServerUrl;
        Loaded += async (_, _) => await LoadUsersAsync();
    }

    // ---------- Чтение ----------

    private async System.Threading.Tasks.Task LoadUsersAsync()
    {
        SetStatus("Загрузка…", false);
        try
        {
            logins = await http.GetFromJsonAsync<List<string>>("/api/users")
                     ?? new List<string>();

            UsersList.ItemsSource = logins.OrderBy(l => l).ToList();
            UsersCountText.Text = logins.Count.ToString();
            SetStatus($"Сервер: {Config.ServerUrl}", false);
        }
        catch (Exception ex)
        {
            UsersList.ItemsSource = null;
            UsersCountText.Text = "—";
            SetStatus("Ошибка загрузки: " + ex.Message, true);
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) =>
        _ = LoadUsersAsync();

    // ---------- Добавление ----------

    private async void AddUserButton_Click(object sender, RoutedEventArgs e)
    {
        var login = NewLoginBox.Text.Trim();
        var password = NewPasswordBox.Password;

        if (login.Length == 0)
        {
            Warn("Введите логин.");
            NewLoginBox.Focus();
            return;
        }
        if (password.Length < 4)
        {
            Warn("Пароль — минимум 4 символа.");
            NewPasswordBox.Focus();
            return;
        }

        try
        {
            var response = await http.PostAsJsonAsync("/api/users",
                new { login, password });

            if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                Warn("Пользователь с таким логином уже существует.");
                return;
            }
            response.EnsureSuccessStatusCode();

            NewLoginBox.Clear();
            NewPasswordBox.Clear();
            SetStatus($"Пользователь «{login}» добавлен.", false);
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            Warn("Не удалось добавить: " + ex.Message);
        }
    }

    // ---------- Переименование ----------

    private async void RenameUserButton_Click(object sender, RoutedEventArgs e)
    {
        var current = GetSelectedLogin();
        if (current is null) return;

        var newLogin = Prompt("Переименование", $"Новый логин для «{current}»:", current);
        if (string.IsNullOrWhiteSpace(newLogin) || newLogin.Trim() == current) return;

        try
        {
            var response = await http.PutAsJsonAsync($"/api/users/{current}",
                new { newLogin = newLogin.Trim() });
            response.EnsureSuccessStatusCode();

            SetStatus($"«{current}» переименован в «{newLogin.Trim()}».", false);
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            Warn("Не удалось переименовать: " + ex.Message);
        }
    }

    // ---------- Смена пароля ----------

    private async void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
    {
        var current = GetSelectedLogin();
        if (current is null) return;

        var password = Prompt("Смена пароля", $"Новый пароль для «{current}»:", "");
        if (string.IsNullOrWhiteSpace(password)) return;

        try
        {
            var response = await http.PutAsJsonAsync($"/api/users/{current}",
                new { newPassword = password });
            response.EnsureSuccessStatusCode();

            SetStatus($"Пароль «{current}» обновлён.", false);
        }
        catch (Exception ex)
        {
            Warn("Не удалось сменить пароль: " + ex.Message);
        }
    }

    // ---------- Удаление ----------

    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var current = GetSelectedLogin();
        if (current is null) return;

        if (!MsgBox.Confirm("Подтверждение", $"Удалить пользователя «{current}»?"))
            return;
        try
        {
            var response = await http.DeleteAsync($"/api/users/{current}");
            response.EnsureSuccessStatusCode();

            SetStatus($"Пользователь «{current}» удалён.", false);
            await LoadUsersAsync();
        }
        catch (Exception ex)
        {
            Warn("Не удалось удалить: " + ex.Message);
        }
    }

    // ---------- Помощники ----------

    private string? GetSelectedLogin()
    {
        if (UsersList.SelectedItem is string s) return s;
        Warn("Выберите пользователя в списке.");
        return null;
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            isError
                ? System.Windows.Media.Color.FromRgb(0xC4, 0x48, 0x5A)
                : System.Windows.Media.Color.FromRgb(0x3D, 0x5A, 0x98));
    }

    private void Warn(string text) => SetStatus(text, true);

    private string? Prompt(string title, string label, string initial)
    {
        var dialog = new PromptDialog(title, label, initial) { Owner = this };
        return dialog.ShowDialog() == true ? dialog.Answer : null;
    }
}
