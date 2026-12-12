using System;
using System.Windows;

namespace TaskFlowClient;

public partial class EditTaskWindow : Window
{
    public EditTaskWindow(TaskItem task)
    {
        InitializeComponent();
        TitleBox.Text = task.Title;
        DescriptionBox.Text = task.Description;
        DuePicker.SelectedDate = task.DueDate;

        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    public string EditedTitle => TitleBox.Text.Trim();
    public DateTime? EditedDue => DuePicker.SelectedDate;
    public string EditedDescription => DescriptionBox.Text.Trim();


    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim();

        if (title.Length == 0)
        {
            ShowError("Введите текст задачи.");
            return;
        }
        if (DuePicker.SelectedDate.HasValue &&
            DuePicker.SelectedDate.Value.Date < DateTime.Today)
        {
            ShowError("Дата не может быть в прошлом.");
            return;
        }

        DialogResult = true;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
        => DialogResult = false;

    private void ShowError(string message)
    {
        TitleError.Text = message;
        TitleError.Visibility = Visibility.Visible;
    }
}
