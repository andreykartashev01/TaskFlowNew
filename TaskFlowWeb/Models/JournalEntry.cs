namespace TaskFlowWeb.Models;

public class JournalEntry
{
    public int Id { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string Type { get; set; } = "";      // JournalTypes.*
    public string Actor { get; set; } = "";
    public string Object { get; set; } = "";
    public string OldValue { get; set; } = "";
    public string NewValue { get; set; } = "";
    public string Details { get; set; } = "";
}
