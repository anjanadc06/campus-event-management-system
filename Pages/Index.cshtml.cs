using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<EventCardVm> Upcoming { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
    public int UpcomingCount { get; set; }
    public int TotalRegistrations { get; set; }
    public int TotalUsers { get; set; }
    public int CompletedEvents { get; set; }

    public async Task OnGetAsync()
    {
        var now = DateTime.Now;
        var events = await _db.Events.Include(e => e.Category).Include(e => e.Organizer)
            .Where(e => e.StartDateTime > now && e.Status == EventStatus.Scheduled)
            .OrderBy(e => e.StartDateTime).Take(6).ToListAsync();

        var ids = events.Select(e => e.Id).ToList();
        var taken = await _db.Registrations
            .Where(r => ids.Contains(r.EventId) && (r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.Attended))
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        Upcoming = events.Select(e => new EventCardVm(e, taken.GetValueOrDefault(e.Id))).ToList();
        Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync();
        UpcomingCount = await _db.Events.CountAsync(e => e.StartDateTime > now && e.Status == EventStatus.Scheduled);
        CompletedEvents = await _db.Events.CountAsync(e => e.EndDateTime < now && e.Status == EventStatus.Scheduled);
        TotalRegistrations = await _db.Registrations.CountAsync(r => r.Status != RegistrationStatus.Cancelled);
        TotalUsers = await _db.Users.CountAsync(u => u.IsActive);
    }
}
