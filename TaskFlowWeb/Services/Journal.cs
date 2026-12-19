using Microsoft.EntityFrameworkCore;
using TaskFlowWeb.Data;
using TaskFlowWeb.Models;

namespace TaskFlowWeb.Services;

public static class JournalTypes
{
    public const string Call = "Звонок";
    public const string TaskEdit = "Задача";
    public const string PhoneEdit = "Телефон";
    public const string UserEdit = "Пользователь";
    public const string IpChange = "IP-адрес";
    public const string Security = "Безопасность";
}

public static class Journal
{
    public static Func<AppDbContext> ContextFactory = () =>
        new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite("Data Source=taskflow.db").Options);

    public static void Write(string type, string actor, string obj,
        string oldValue = "", string newValue = "", string details = "")
    {
        try
        {
            using var db = ContextFactory();
            db.JournalEntries.Add(new JournalEntry
            {
                Timestamp = DateTime.UtcNow,
                Type = type,
                Actor = actor ?? "",
                Object = obj ?? "",
                OldValue = oldValue ?? "",
                NewValue = newValue ?? "",
                Details = details ?? ""
            });
            db.SaveChanges();
        }
        catch { /* журнал не должен ронять операции */ }
    }

    public static void Call(string from, string to, string details = "") =>
        Write(JournalTypes.Call, "АТС", $"{from} -> {to}", details: details);

    public static void TaskChanged(string actor, int taskId, string field, string old, string @new) =>
        Write(JournalTypes.TaskEdit, actor, $"Задача #{taskId}", old, @new, $"поле {field}");

    // Вариант с названием задачи: объект в журнале — само название
    public static void TaskChanged(string actor, string taskTitle, string action,
        string old, string @new) =>
        Write(JournalTypes.TaskEdit, actor, taskTitle, old, @new, action);

    public static void PhoneChanged(string actor, string ext, string field, string old, string @new) =>
        Write(JournalTypes.PhoneEdit, actor, $"Телефон {ext}", old, @new, $"поле {field}");

    public static void UserChanged(string actor, string user, string field, string old, string @new) =>
        Write(JournalTypes.UserEdit, actor, $"Пользователь {user}", old, @new, $"поле {field}");

    public static void IpChanged(string actor, string user, string old, string @new) =>
        Write(JournalTypes.IpChange, actor, $"Пользователь {user}", old, @new);

    public static void Security(string actor, string details) =>
        Write(JournalTypes.Security, actor, "", details: details);
}
