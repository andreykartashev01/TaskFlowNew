using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TaskFlowWeb.Data;
using TaskFlowWeb.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

static string Hash(string password)
{
    var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
    return Convert.ToHexString(bytes).ToLowerInvariant();
}

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();

    if (!db.Users.Any())
    {
        db.Users.Add(new User { Login = "admin", PasswordHash = Hash("admin") });
        db.SaveChanges();
        Console.WriteLine("Создан пользователь по умолчанию: admin / admin");
    }

    Console.WriteLine($"Пользователей загружено: {db.Users.Count()}");
}

app.MapGet("/api/tasks", (AppDbContext db) =>
    db.Tasks.OrderBy(t => t.IsDone)
            .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
            .ToList());

app.MapPost("/api/tasks", (AppDbContext db, TaskCreateDto dto) =>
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
    db.SaveChanges();

    return Results.Created($"/api/tasks/{task.Id}", task);
});

app.MapPut("/api/tasks/{id:int}", (AppDbContext db, int id, TaskItem updated) =>
{
    var task = db.Tasks.Find(id);
    if (task is null) return Results.NotFound();

    var title = updated.Title?.Trim() ?? "";
    if (title.Length == 0 || title.Length > 200)
        return Results.BadRequest("Название обязательно, не длиннее 200 символов.");

    var description = updated.Description?.Trim() ?? "";
    if (description.Length > 500)
        return Results.BadRequest("Описание — не длиннее 500 символов.");

    task.Title = title;
    task.Description = description;
    task.IsDone = updated.IsDone;
    task.DueDate = updated.DueDate;
    db.SaveChanges();

    return Results.Ok(task);
});

app.MapDelete("/api/tasks/{id:int}", (AppDbContext db, int id) =>
{
    var task = db.Tasks.Find(id);
    if (task is null) return Results.NotFound();

    db.Tasks.Remove(task);
    db.SaveChanges();
    return Results.Ok();
});

app.MapPost("/api/auth/login", (AppDbContext db, LoginDto dto) =>
{
    var hash = Hash(dto.Password ?? "");
    var user = db.Users.FirstOrDefault(u =>
        u.Login == dto.Login && u.PasswordHash == hash);

    return user is null
        ? Results.Unauthorized()
        : Results.Ok(new { login = user.Login });
});

app.MapGet("/api/users", (AppDbContext db) =>
    db.Users.Select(u => u.Login).OrderBy(l => l).ToList());

app.MapPost("/api/users", (AppDbContext db, UserCreateDto dto) =>
{
    var login = dto.Login?.Trim() ?? "";
    if (login.Length == 0 || login.Length > 50)
        return Results.BadRequest("Логин обязателен, не длиннее 50 символов.");
    if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < 4)
        return Results.BadRequest("Пароль обязателен, минимум 4 символа.");
    if (db.Users.Any(u => u.Login == login))
        return Results.Conflict("Пользователь с таким логином уже существует.");

    db.Users.Add(new User { Login = login, PasswordHash = Hash(dto.Password) });
    db.SaveChanges();
    return Results.Created($"/api/users/{login}", login);
});

app.MapPut("/api/users/{login}", (AppDbContext db, string login, UserUpdateDto dto) =>
{
    var user = db.Users.FirstOrDefault(u => u.Login == login);
    if (user is null) return Results.NotFound();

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

    db.SaveChanges();
    return Results.Ok(user.Login);
});

app.MapDelete("/api/users/{login}", (AppDbContext db, string login) =>
{
    var user = db.Users.FirstOrDefault(u => u.Login == login);
    if (user is null) return Results.NotFound();

    db.Users.Remove(user);
    db.SaveChanges();
    return Results.Ok();
});

app.Run();

// ---------- DTO: только после всех инструкций ----------

record TaskCreateDto(string Title, string Description, DateTime? DueDate);
record LoginDto(string Login, string Password);
record UserCreateDto(string Login, string Password);
record UserUpdateDto(string? NewLogin, string? NewPassword);
