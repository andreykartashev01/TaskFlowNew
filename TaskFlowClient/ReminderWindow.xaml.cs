using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace TaskFlowClient;

public class ReminderItem
{
    public TaskItemDto Task { get; }
    public bool IsOverdue { get; }
    public string OverdueText { get; }

    public ReminderItem(TaskItemDto task)
    {
        Task = task;
        IsOverdue = task.DueDate!.Value.Date < DateTime.Today;

        if (IsOverdue)
        {
            int days = (DateTime.Today - task.DueDate!.Value.Date).Days;
            OverdueText = days switch
            {
                1 => "Просрочен на 1 день",
                2 or 3 or 4 => $"Просрочен на {days} дня",
                _ => $"Просрочен на {days} дней"
            };
        }
        else
        {
            OverdueText = "Истекает сегодня";
        }
    }
}

public partial class ReminderWindow : Window
{
    public ReminderWindow(IEnumerable<TaskItemDto> overdueTasks)
    {
        InitializeComponent();

        var items = overdueTasks
            .OrderBy(t => t.DueDate)
            .ThenBy(t => t.Title)
            .Select(t => new ReminderItem(t))
            .ToList();

        int overdue = items.Count(i => i.IsOverdue);
        int today = items.Count - overdue;

        SummaryText.Text =
            (overdue > 0 ? $"Просрочено: {overdue}. " : "") +
            (today > 0 ? $"Истекает сегодня: {today}." : "");

        TasksList.ItemsSource = items;
    }

    private void GoToTasks_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void RemindLater_Click(object sender, RoutedEventArgs e) => Close();
}