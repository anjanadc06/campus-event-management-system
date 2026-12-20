using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Statements;

/// <summary>Weekly timetable of the user's events with clash detection.</summary>
public class TimetableModel : PageModel
{
    private readonly AppDbContext _db;
    public TimetableModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public DateTime? Week { get; set; }

    public DateTime WeekStart { get; set; }
    public bool JumpedToNext { get; set; }
    public List<Registration> Items { get; set; } = new();
    public HashSet<int> Clashing { get; set; } = new();
    public List<Registration> NextUp { get; set; } = new();
    public const int FirstHour = 7, LastHour = 23, HourPx = 44;

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        var d = (Week ?? DateTime.Today).Date;
        if (Week == null)
        {
            // Nothing this week? Jump to the week of the next upcoming event so the grid is useful
            var next = await _db.Registrations.Where(r => r.UserId == uid && r.Event!.Status == EventStatus.Scheduled &&
                            r.Status != RegistrationStatus.Cancelled && r.Event.StartDateTime >= DateTime.Today)
                            .OrderBy(r => r.Event!.StartDateTime).Select(r => (DateTime?)r.Event!.StartDateTime).FirstOrDefaultAsync();
            var thisMonday = d.AddDays(-(((int)d.DayOfWeek + 6) % 7));
            if (next != null && next.Value >= thisMonday.AddDays(7)) { d = next.Value.Date; JumpedToNext = true; }
        }
        WeekStart = d.AddDays(-(((int)d.DayOfWeek + 6) % 7));   // Monday
        var weekEnd = WeekStart.AddDays(7);

        var mine = _db.Registrations.Include(r => r.Event).ThenInclude(e => e!.Category)
            .Where(r => r.UserId == uid && r.Event!.Status == EventStatus.Scheduled &&
                   (r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.PendingPayment ||
                    r.Status == RegistrationStatus.Waitlisted || r.Status == RegistrationStatus.Attended));

        Items = await mine.Where(r => r.Event!.StartDateTime >= WeekStart && r.Event.StartDateTime < weekEnd)
                          .OrderBy(r => r.Event!.StartDateTime).ToListAsync();

        // Timetable matching: flag any two events that overlap in time
        foreach (var a in Items)
            foreach (var b in Items)
                if (a.Id != b.Id && a.Event!.StartDateTime < b.Event!.EndDateTime && b.Event.StartDateTime < a.Event.EndDateTime)
                    Clashing.Add(a.Id);

        NextUp = await mine.Where(r => r.Event!.StartDateTime >= DateTime.Now)
                           .OrderBy(r => r.Event!.StartDateTime).Take(8).ToListAsync();
    }
}
