using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Monthly calendar of all events.</summary>
public class CalendarModel : PageModel
{
    private readonly AppDbContext _db;
    public CalendarModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public int? Year { get; set; }
    [BindProperty(SupportsGet = true)] public int? Month { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }

    public DateTime FirstOfMonth { get; set; }
    public DateTime GridStart { get; set; }
    public List<Event> Events { get; set; } = new();
    public List<Category> Categories { get; set; } = new();

    public async Task OnGetAsync()
    {
        var y = Year ?? DateTime.Today.Year;
        var m = Month ?? DateTime.Today.Month;
        if (m < 1 || m > 12) m = DateTime.Today.Month;
        FirstOfMonth = new DateTime(y, m, 1);

        // Grid starts on the Monday on/before the 1st of the month, 6 weeks long
        int offset = ((int)FirstOfMonth.DayOfWeek + 6) % 7;
        GridStart = FirstOfMonth.AddDays(-offset);
        var gridEnd = GridStart.AddDays(42);

        var q = _db.Events.Include(e => e.Category)
                          .Where(e => e.StartDateTime >= GridStart && e.StartDateTime < gridEnd);
        if (CategoryId != null) q = q.Where(e => e.CategoryId == CategoryId);
        Events = await q.OrderBy(e => e.StartDateTime).ToListAsync();
        Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync();
    }
}
