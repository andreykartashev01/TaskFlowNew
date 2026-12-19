using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace TaskFlowClient;

public partial class EventJournalWindow : Window
{
    // Подставьте сюда свой способ получения адреса сервера (как в api/users)
    private static readonly HttpClient Http = new() { BaseAddress = new Uri("http://localhost:8081/") };

    private sealed class RowViewModel
    {
        public DateTime TimeLocal { get; set; }
        public string Type { get; set; } = "";
        public string Actor { get; set; } = "";
        public string Object { get; set; } = "";
        public string OldValue { get; set; } = "";
        public string NewValue { get; set; } = "";
        public string Details { get; set; } = "";

        public string ToClipboardText() =>
            $"{TimeLocal:dd.MM.yyyy HH:mm:ss}\t{Type}\t{Actor}\t{Object}\t{OldValue}\t{NewValue}\t{Details}";
    }

    private sealed class JournalDto
    {
        public DateTime Timestamp { get; set; }
        public string Type { get; set; } = "";
        public string Actor { get; set; } = "";
        public string Object { get; set; } = "";
        public string OldValue { get; set; } = "";
        public string NewValue { get; set; } = "";
        public string Details { get; set; } = "";
    }

    private ObservableCollection<RowViewModel> _all = new();

    public EventJournalWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Load();
    }

    private async Task Load()
    {
        try
        {
            StatusText.Text = "Загрузка…";
            var items = await Http.GetFromJsonAsync<JournalDto[]>("api/journal?limit=2000");
            _all = new ObservableCollection<RowViewModel>((items ?? Array.Empty<JournalDto>())
                .Select(e => new RowViewModel
                {
                    TimeLocal = e.Timestamp.ToLocalTime(),
                    Type = e.Type, Actor = e.Actor, Object = e.Object,
                    OldValue = e.OldValue, NewValue = e.NewValue, Details = e.Details
                }));
            ApplyFilter();
            StatusText.Text = $"Загружено записей: {_all.Count}";
        }
        catch (Exception excp)
        {
            StatusText.Text = "Ошибка загрузки";
            MessageBox.Show("Не удалось загрузить журнал: " + excp.Message + excp.StackTrace +
                "\nПроверьте, что сервер запущен.", "Журнал событий",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            if (excp.StackTrace is not null)
              Clipboard.SetText(excp.StackTrace);
        }
    }

    private void ApplyFilter()
    {
        if (LstTypes == null || TxtSearch == null || TxtCount == null || Grid == null) return;

        string prefix = (LstTypes.SelectedItem as System.Windows.Controls.ListBoxItem)?.Tag as string ?? "";

        string search = TxtSearch.Text.Trim();

        var filtered = _all.Where(r =>
            (prefix.Length == 0 || r.Type.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) &&
            (search.Length == 0 ||
                r.Actor.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.Object.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.Details.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.NewValue.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                r.OldValue.Contains(search, StringComparison.OrdinalIgnoreCase)));

        Grid.ItemsSource = new ObservableCollection<RowViewModel>(filtered);
        TxtCount.Text = $"Показано: {filtered.Count()} из {_all.Count}";
    }

    private void LstTypes_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        => ApplyFilter();
    private void TxtSearch_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => ApplyFilter();
    private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await Load();
    private void Grid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) { }
    
    private void BtnCopy_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not RowViewModel row) return;
        try { Clipboard.SetText(row.ToClipboardText()); }
        catch (Exception excp)
        {
            MessageBox.Show("Не удалось скопировать: " + excp.Message,
                "Журнал событий", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void BtnCleanup_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show("Удалить записи журнала старше 90 дней?",
            "Журнал событий", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        try
        {
            using var resp = await Http.DeleteAsync("api/journal/cleanup?days=90");
            resp.EnsureSuccessStatusCode();
            await Load();
        }
        catch (Exception excp)
        {
            MessageBox.Show("Не удалось очистить журнал: " + excp.Message,
                "Журнал событий", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }    
}

public class JournalTypeToBrushConverter : IValueConverter
{
    private static readonly Brush Calls = new SolidColorBrush(Color.FromRgb(0xE3, 0xEE, 0xFA)); // голубоватый
    private static readonly Brush Routine = new SolidColorBrush(Color.FromRgb(0xEC, 0xF4, 0xEF)); // зеленоватый
    private static readonly Brush Admin = new SolidColorBrush(Color.FromRgb(0xFB, 0xF4, 0xEA)); // песочный
    private static readonly Brush Alert = new SolidColorBrush(Color.FromRgb(0xFB, 0xEC, 0xEB)); // мягкий красный

    /*private static readonly Brush All = new SolidColorBrush(Color.FromRgb(0xE8, 0xED, 0xF2));
    private static readonly Brush Call = new SolidColorBrush(Color.FromRgb(0x5B, 0x8D, 0xBE));
    private static readonly Brush Task = new SolidColorBrush(Color.FromRgb(0x6F, 0xA5, 0x7F));
    private static readonly Brush Phone = new SolidColorBrush(Color.FromRgb(0x6F, 0xA5, 0x7F));
    private static readonly Brush User = new SolidColorBrush(Color.FromRgb(0xC8, 0x9B, 0x5E));
    private static readonly Brush Ip = new SolidColorBrush(Color.FromRgb(0xC8, 0x9B, 0x5E));
    private static readonly Brush Security = new SolidColorBrush(Color.FromRgb(0xC9, 0x6A, 0x5E));*/


    static JournalTypeToBrushConverter()
    {
        foreach (var b in new[] { Calls, Routine, Admin, Alert }) b.Freeze();
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string t = value as string ?? "";
        if (t.StartsWith("Звонок")) return Calls;
        if (t.StartsWith("Задача") || t.StartsWith("Телефон")) return Routine;
        if (t.StartsWith("Пользователь") || t.StartsWith("IP-адрес")) return Admin;
        if (t.StartsWith("Безопасность")) return Alert;
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
