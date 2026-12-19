using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowWeb.Data;

namespace TaskFlowWeb.Controllers;

[ApiController]
[Route("api/[controller]")] 
public class JournalController : ControllerBase
{
    private readonly AppDbContext _db;
    public JournalController(AppDbContext db) => _db = db;

    // GET api/journal?type=Звонок&search=101&limit=2000
    [HttpGet]
    public async Task<IActionResult> Get(string? type, string? search, int limit = 2000)
    {
        var query = _db.JournalEntries.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(j => j.Type.StartsWith(type));

        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.ToLower();
            query = query.Where(j =>
                j.Actor.ToLower().Contains(s) ||
                j.Object.ToLower().Contains(s) ||
                j.Details.ToLower().Contains(s) ||
                j.OldValue.ToLower().Contains(s) ||
                j.NewValue.ToLower().Contains(s));
        }

        var items = await query
            .OrderByDescending(j => j.Timestamp)
            .Take(Math.Clamp(limit, 1, 5000))
            .ToListAsync();

        return Ok(items);
    }

    // DELETE api/journal/cleanup?days=90
    [HttpDelete("cleanup")]
    public async Task<IActionResult> Cleanup(int days = 90)
    {
        var cutoff = DateTime.UtcNow.AddDays(-days);
        int removed = await _db.JournalEntries
            .Where(j => j.Timestamp < cutoff)
            .ExecuteDeleteAsync();
        return Ok(new { removed });
    }
}
