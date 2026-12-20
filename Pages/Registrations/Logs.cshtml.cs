using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Registrations;

/// <summary>Audit trail of every registration change (Organizer: own events, Admin: all).</summary>
public class LogsModel : PageModel
{
    private readonly AppDbContext _db;
    public LogsModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public int? EventId { get; set; }
    [BindProperty(SupportsGet = true)] public string? Act { get; set; }
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    public List<RegistrationLog> Logs { get; set; } = new();
    public SelectList Events { get; set; } = null!;
    public List<string> Actions { get; set; } = new();

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        var evq = _db.Events.AsQueryable();
        if (!User.IsAdmin()) evq = evq.Where(e => e.OrganizerId == uid);
        Events = new SelectList(await evq.OrderByDescending(e => e.StartDateTime).ToListAsync(), "Id", "Title");

        var q = _db.RegistrationLogs.Include(l => l.PerformedBy)
            .Include(l => l.Registration).ThenInclude(r => r!.User)
            .Include(l => l.Registration).ThenInclude(r => r!.Event).AsQueryable();
        if (!User.IsAdmin()) q = q.Where(l => l.Registration!.Event!.OrganizerId == uid);
        if (EventId != null) q = q.Where(l => l.Registration!.EventId == EventId);
        if (!string.IsNullOrEmpty(Act)) q = q.Where(l => l.Action == Act);
        if (!string.IsNullOrWhiteSpace(Q)) q = q.Where(l => l.Registration!.User!.FullName.Contains(Q) || l.Registration.User.Email.Contains(Q));

        Actions = await _db.RegistrationLogs.Select(l => l.Action).Distinct().OrderBy(a => a).ToListAsync();
        Logs = await q.OrderByDescending(l => l.Timestamp).Take(300).ToListAsync();
    }
}
