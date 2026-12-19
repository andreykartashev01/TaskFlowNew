using System;
using System.Windows;

namespace TaskFlowClient;

public partial class EditWindow : Window
{
    public TaskItemDto EditedTask { get; private set; } = null!;

    private readonly TaskItemDto _original;

    public EditWindow(TaskItemDto task)
    {
        InitializeComponent();
        _original = task;
        TitleBox.Text = task.Title;
        DescriptionBox.Text = task.Description;
        DueDateBox.SelectedDate = task.DueDate?.Date;
        DoneBox.IsChecked = task.IsDone;
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        string title = TitleBox.Text.Trim();
        if (title.Length == 0)
        {
            MsgBox.Info("Введите название задачи.", "Проверка");
            TitleBox.Focus();
            return;
        }

        EditedTask = new TaskItemDto(
            _original.Id,
            title,
            DescriptionBox.Text.Trim(),
            DoneBox.IsChecked == true,
            DueDateBox.SelectedDate);

        DialogResult = true;
    }
}
