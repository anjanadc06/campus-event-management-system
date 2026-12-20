using CampusEvents.Data;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Event search: keyword, date range, category, organizer, fee type and status.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
    [BindProperty(SupportsGet = true)] public int? OrganizerId { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }
    [BindProperty(SupportsGet = true)] public string Show { get; set; } = "upcoming";   // upcoming | past | all
    [BindProperty(SupportsGet = true)] public string? Fee { get; set; }                 // free | paid
    [BindProperty(SupportsGet = true)] public string Sort { get; set; } = "date";       // date | popular | title

    public List<EventCardVm> Results { get; set; } = new();
    public SelectList Categories { get; set; } = null!;
    public SelectList Organizers { get; set; } = null!;

    public async Task OnGetAsync()
    {
        Categories = new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
        Organizers = new SelectList(await _db.Users.Where(u => u.Role != UserRole.Student)
                                                   .OrderBy(u => u.FullName).ToListAsync(), "Id", "FullName");

        var now = DateTime.Now;
        var query = _db.Events.Include(e => e.Category).Include(e => e.Organizer).AsQueryable();

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var term = Q.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.Description.Contains(term) ||
                                     e.Venue.Contains(term) || e.Organizer!.FullName.Contains(term) ||
                                     (e.SpeakerName != null && e.SpeakerName.Contains(term)));
        }
        if (CategoryId != null) query = query.Where(e => e.CategoryId == CategoryId);
        if (OrganizerId != null) query = query.Where(e => e.OrganizerId == OrganizerId);
        if (From != null) query = query.Where(e => e.StartDateTime >= From.Value.Date);
        if (To != null) query = query.Where(e => e.StartDateTime < To.Value.Date.AddDays(1));
        if (Fee == "free") query = query.Where(e => e.Fee == 0);
        if (Fee == "paid") query = query.Where(e => e.Fee > 0);
        query = Show switch
        {
            "past" => query.Where(e => e.EndDateTime < now),
            "all" => query,
            _ => query.Where(e => e.EndDateTime >= now)
        };

        var events = await query.ToListAsync();
        var ids = events.Select(e => e.Id).ToList();
        var taken = await _db.Registrations
            .Where(r => ids.Contains(r.EventId) && (r.Status == RegistrationStatus.Registered ||
                        r.Status == RegistrationStatus.Attended || r.Status == RegistrationStatus.PendingPayment))
            .GroupBy(r => r.EventId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        Results = events.Select(e => new EventCardVm(e, taken.GetValueOrDefault(e.Id))).ToList();
        Results = Sort switch
        {
            "popular" => Results.OrderByDescending(r => r.SeatsTaken).ToList(),
            "title" => Results.OrderBy(r => r.Event.Title).ToList(),
            _ => Show == "past" ? Results.OrderByDescending(r => r.Event.StartDateTime).ToList()
                                : Results.OrderBy(r => r.Event.StartDateTime).ToList()
        };
    }
}
