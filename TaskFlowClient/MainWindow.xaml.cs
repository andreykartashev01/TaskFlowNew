using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace TaskFlowClient;

public record TaskItemDto(int Id, string Title, string Description, bool IsDone, DateTime? DueDate);

public partial class MainWindow : Window
{
    //private string _apiUrl = "http://localhost:8081";

    private static HttpClient http => ApiClient.Client;

    private readonly string userLogin;

    private bool reminderShown;

    public MainWindow(string userLogin)
    {
        InitializeComponent();
        this.userLogin = userLogin;

 /*       // SIP: аккаунт и отображаемое имя = логин пользователя
        SipSettings.Current.Login = userLogin;
        SipSettings.Current.Password = userLogin;      // пароль SIP-аккаунта = логину (как в pbxconfig.json)
        SipSettings.Current.DisplayName = userLogin;
        SipSettings.Save();

        SipCallService.Instance.Connect();
*/
        if (UserNameText != null)
            UserNameText.Text = userLogin;

        Loaded += async (_, _) => await LoadTasksAsync();
    }



    // ---------- Задачи: загрузка ----------

    private async Task LoadTasksAsync()
    {
        SetStatus("Загрузка задач…", false);
        try
        {
            var tasks = await http.GetFromJsonAsync<List<TaskItemDto>>("/api/tasks")
                        ?? new List<TaskItemDto>();

            TasksList.ItemsSource = tasks
                .OrderBy(t => t.IsDone)
                .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
                .ThenBy(t => t.Id)
                .ToList();

            SetStatus($"Задач: {tasks.Count}. Не выполнено: {tasks.Count(t => !t.IsDone)}.", false);

            ShowReminderIfNeeded(tasks);

        }
        catch (Exception ex)
        {
            TasksList.ItemsSource = null;
            SetStatus("Ошибка загрузки задач: " + ex.Message, true);
        }
    }

    private void ShowReminderIfNeeded(List<TaskItemDto> tasks)
    {
        if (reminderShown) return;

        var due = tasks
            .Where(t => !t.IsDone && t.DueDate.HasValue)
            .Where(t => t.DueDate!.Value.Date <= DateTime.Today)
            .ToList();

        if (due.Count == 0) return;

        reminderShown = true;

        var window = new ReminderWindow(due) { Owner = this };
        window.Show();   // немодально: работа не блокируется
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) =>
        await LoadTasksAsync();

    // ---------- Задачи: добавление ----------

    private async void AddTaskButton_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim();
        var description = DescriptionBox.Text.Trim();
        var dueDate = DueDatePicker.SelectedDate;

        if (title.Length == 0)
        {
            SetStatus("Введите название задачи.", true);
            TitleBox.Focus();
            return;
        }

        try
        {
            var response = await http.PostAsJsonAsync("/api/tasks",
                new { title, description, dueDate });
            response.EnsureSuccessStatusCode();

            TitleBox.Clear();
            DescriptionBox.Clear();
            DueDatePicker.SelectedDate = null;
            TitleBox.Focus();

            SetStatus($"Задача «{title}» добавлена.", false);
            await LoadTasksAsync();
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось добавить задачу: " + ex.Message, true);
        }
    }

    // ---------- Задачи: редактирование задачи ----------
    private async void EditTask_Click(object sender, RoutedEventArgs e)
    {
        if (TasksList.SelectedItem is not TaskItemDto task)
        {
            SetStatus("Выберите задачу в списке.", true);
            return;
        }

        var window = new EditWindow(task) { Owner = this };
        if (window.ShowDialog() == true)
        {
            var updated = window.EditedTask;
            try
            {
                var response = await http.PutAsJsonAsync($"/api/tasks/{task.Id}", updated);
                response.EnsureSuccessStatusCode();

                SetStatus($"Задача «{updated.Title}» обновлена.", false);
                await LoadTasksAsync();
            }
            catch (Exception ex)
            {
                SetStatus("Не удалось обновить задачу: " + ex.Message, true);
            }
        }
    }



    // ---------- Задачи: удаление ----------

    private async void DeleteTaskButton_Click(object sender, RoutedEventArgs e)
    {
        if (TasksList.SelectedItem is not TaskItemDto task)
        {
            SetStatus("Выберите задачу в списке.", true);
            return;
        }

        if (!MsgBox.Confirm("Подтверждение", $"Удалить задачу «{task.Title}»?"))
            return;
        try
        {
            var response = await http.DeleteAsync($"/api/tasks/{task.Id}");
            response.EnsureSuccessStatusCode();

            SetStatus($"Задача «{task.Title}» удалена.", false);
            await LoadTasksAsync();
        }
        catch (Exception ex)
        {
            SetStatus("Не удалось удалить задачу: " + ex.Message, true);
        }
    }

    // ---------- Разделы ----------

    private void OpenPhonebookButton_Click(object sender, RoutedEventArgs e)
    {
        new PhonebookWindow(userLogin) { Owner = this }.ShowDialog();
    }

    private async void OpenSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        new SettingsWindow { Owner = this }.ShowDialog();
        ApiClient.Reload();          // применить новые настройки
        await LoadTasksAsync();      // перечитать задачи уже по новым настройкам
    }


    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        var login = new LoginWindow();
        if (login.ShowDialog() == true)
        {
            var main = new MainWindow(login.LoggedInLogin);
            main.Show();
        }
        Close();
    }

    // ---------- Помощник ----------

    private void SetStatus(string text, bool isError)
    {
        StatusText.Text = text;
        StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
            isError
                ? System.Windows.Media.Color.FromRgb(0xC4, 0x48, 0x5A)
                : System.Windows.Media.Color.FromRgb(0x3D, 0x5A, 0x98));
    }
}
