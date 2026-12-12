using System.ComponentModel.DataAnnotations;

namespace TaskFlowWeb.Models;

public enum TaskItemStatus
{
    New = 0,
    InProgress = 1,
    Done = 2
}

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsDone { get; set; }
    public DateTime? DueDate { get; set; }
}

