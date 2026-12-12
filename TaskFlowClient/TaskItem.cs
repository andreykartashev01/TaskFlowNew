
namespace TaskFlowClient;

public class TaskItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsDone { get; set; }
    public DateTime? DueDate { get; set; }

    // Вычисляемые свойства для интерфейса
    public bool IsOverdue =>
        DueDate.HasValue && !IsDone && DueDate.Value.Date < DateTime.Today;

    public string DueText =>
        DueDate.HasValue ? DueDate.Value.ToString("d.MM.yyyy") : "";
}