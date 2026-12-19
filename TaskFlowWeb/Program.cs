using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TaskFlowWeb.Data;
using TaskFlowWeb.Models;
using TaskFlowWeb.Services; // где лежит класс Journal; если namespace другой — поправьте

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://localhost:8081");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite("Data Source=taskflow.db"));

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

static string Hash(string password)
{
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
    return Convert.ToHexString(bytes).ToLowerInvariant();
}

// Кто действует: клиент может передавать заголовок X-User, иначе — admin
static string Actor(HttpContext http) =>
    http.Request.Headers["X-User"].FirstOrDefault() ?? "admin";

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    var conn = db.Database.GetDbConnection();
    conn.Open();
    using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Users') WHERE name='SipNumber'";
        if ((long)(cmd.ExecuteScalar() ?? 0L) == 0)
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE Users ADD COLUMN SipNumber TEXT NOT NULL DEFAULT ''";
            alter.ExecuteNonQuery();
            Console.WriteLine("Добавлена колонка SipNumber в таблицу Users.");
        }
    }
    conn.Close();

    if (!db.Users.Any())
    {
        db.Users.Add(new User { Login = "admin", PasswordHash = Hash("admin"), SipNumber = "103" });
        db.SaveChanges();
        Console.WriteLine("Создан пользователь по умолчанию: admin / admin (SIP 103)");
    }

    var admin = db.Users.FirstOrDefault(u => u.Login == "admin");
    if (admin is not null && string.IsNullOrEmpty(admin.SipNumber))
    {
        admin.SipNumber = "103";
        db.SaveChanges();
        Console.WriteLine("Пользователю admin назначен SIP-номер 103.");
    }

    Console.WriteLine($"Пользователей загружено: {db.Users.Count()}");
}

app.MapControllers();

app.MapGet("/api/tasks", (AppDbContext db) =>
    db.Tasks.OrderBy(t => t.IsDone)
            .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            .ToList());

app.MapPost("/api/tasks", (AppDbContext db, HttpContext http, TaskCreateDto dto) =>
{
    var title = dto.Title?.Trim() ?? "";
    if (title.Length == 0 || title.Length > 200)
        return Results.BadRequest("Название обязательно, не длиннее 200 символов.");

    var description = dto.Description?.Trim() ?? "";
    if (description.Length > 500)
        return Results.BadRequest("Описание — не длиннее 500 символов.");

    var task = new TaskItem
    {
        Title = title,
        Description = description,
        IsDone = false,
        DueDate = dto.DueDate
    };
    db.Tasks.Add(task);
    Journal.TaskChanged(Actor(http), task.Title, "Создана", "", "Не выполнена");
    db.SaveChanges();

    return Results.Created($"/api/tasks/{task.Id}", task);
});

app.MapPut("/api/tasks/{id:int}", (AppDbContext db, HttpContext http, int id, TaskItem updated) =>
{
    var task = db.Tasks.Find(id);
    if (task is null) return Results.NotFound();

    var title = updated.Title?.Trim() ?? "";
    if (title.Length == 0 || title.Length > 200)
        return Results.BadRequest("Название обязательно, не длиннее 200 символов.");

    var description = updated.Description?.Trim() ?? "";
    if (description.Length > 500)
        return Results.BadRequest("Описание — не длиннее 500 символов.");

    bool wasDone = task.IsDone;

    task.Title = title;
    task.Description = description;
    task.IsDone = updated.IsDone;
    task.DueDate = updated.DueDate;

    if (wasDone != task.IsDone)
    {
        string oldState = wasDone ? "выполнена" : "не выполнена";
        string newState = task.IsDone ? "выполнена" : "не выполнена";
        Journal.TaskChanged(Actor(http), task.Title, "Статус", oldState, newState);
    }
    else
    {
        Journal.TaskChanged(Actor(http), task.Title, "Изменена", "", "");
    }

    db.SaveChanges();

    return Results.Ok(task);
});

app.MapDelete("/api/tasks/{id:int}", (AppDbContext db, HttpContext http, int id) =>
{
    var task = db.Tasks.Find(id);
    if (task is null) return Results.NotFound();

    db.Tasks.Remove(task);
    Journal.TaskChanged(Actor(http), task.Title, "Удалена", task.IsDone ? "выполнена" : "не выполнена", "");
    db.SaveChanges();
    return Results.Ok();
});

app.MapPost("/api/auth/login", (AppDbContext db, HttpContext http, LoginDto dto) =>
{
    var hash = Hash(dto.Password ?? "");
    var user = db.Users.FirstOrDefault(u =>
        u.Login == dto.Login && u.PasswordHash == hash);

    var ip = http.Connection.RemoteIpAddress?.ToString() ?? "?";

    if (user is null)
    {
        Journal.Security(dto.Login ?? "", $"Неудачный вход с IP {ip}");
        return Results.Unauthorized();
    }

    Journal.Security(user.Login, $"Успешный вход с IP {ip}");
    return Results.Ok(new { login = user.Login, sipNumber = user.SipNumber });
});

app.MapGet("/api/users", (AppDbContext db) =>
    db.Users.OrderBy(u => u.Login)
            .Select(u => new { login = u.Login, sipNumber = u.SipNumber })
            .ToList());

app.MapPost("/api/users", (AppDbContext db, HttpContext http, UserCreateDto dto) =>
{
    var login = dto.Login?.Trim() ?? "";
    if (login.Length == 0 || login.Length > 50)
        return Results.BadRequest("Логин обязателен, не длиннее 50 символов.");
    if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 4)
        return Results.BadRequest("Пароль обязателен, минимум 4 символа.");
    if (db.Users.Any(u => u.Login == login))
        return Results.Conflict("Пользователь с таким логином уже существует.");

    var sip = dto.SipNumber?.Trim() ?? "";
    if (sip.Length > 0 && db.Users.Any(u => u.SipNumber == sip))
        return Results.Conflict($"SIP-номер {sip} уже занят.");

    db.Users.Add(new User { Login = login, PasswordHash = Hash(dto.Password), SipNumber = sip });
    Journal.UserChanged(Actor(http), login, "Создан", "", $"SIP: {sip}");
    db.SaveChanges();
    return Results.Created($"/api/users/{login}", login);
});

app.MapPut("/api/users/{login}", (AppDbContext db, HttpContext http, string login, UserUpdateDto dto) =>
{
    var user = db.Users.FirstOrDefault(u => u.Login == login);
    if (user is null) if (user is null) return Results.NotFound();

    string before = $"логин: {user.Login}; SIP: {user.SipNumber}";

    if (!string.IsNullOrWhiteSpace(dto.NewLogin) && dto.NewLogin.Trim() != login)
    {
        var newLogin = dto.NewLogin.Trim();
        if (newLogin.Length > 50)
            return Results.BadRequest("Логин не длиннее 50 символов.");
        if (db.Users.Any(u => u.Login == newLogin))
            return Results.Conflict("Пользователь с таким логином уже существует.");
        user.Login = newLogin;
    }

    if (!string.IsNullOrWhiteSpace(dto.NewPassword))
    {
        if (dto.NewPassword.Length < 4)
            return Results.BadRequest("Пароль — минимум 4 символа.");
        user.PasswordHash = Hash(dto.NewPassword);
    }

    if (dto.SipNumber != null)
    {
        var sip = dto.SipNumber.Trim();
        // сравниваем по самому объекту, а не по логину: если логин уже сменился,
        // сравнение по строке дало бы ложный «занят» для этого же пользователя
        if (sip.Length > 0 && db.Users.Any(u => u.SipNumber == sip && u != user))
            return Results.Conflict($"SIP-номер {sip} уже занят.");
        user.SipNumber = sip;
    }

    string after = $"логин: {user.Login}; SIP: {user.SipNumber}";
    Journal.UserChanged(Actor(http), user.Login, "Изменён", before, after);
    db.SaveChanges();
    return Results.Ok(user.Login);
});

app.MapDelete("/api/users/{login}", (AppDbContext db, HttpContext http, string login) =>
{
    var user = db.Users.FirstOrDefault(u => u.Login == login);
    if (user is null) return Results.NotFound();

    db.Users.Remove(user);
    Journal.UserChanged(Actor(http), login, "Удалён", "", "");
    db.SaveChanges();
    return Results.Ok();
});

app.Run();

// ---------- DTO: только после всех инструкций ----------

record TaskCreateDto(string Title, string Description, DateTime? DueDate);
record LoginDto(string Login, string Password);
record UserCreateDto(string Login, string Password, string? SipNumber);
record UserUpdateDto(string? NewLogin, string? NewPassword, string? SipNumber);
