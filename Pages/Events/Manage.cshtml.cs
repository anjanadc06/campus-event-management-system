using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Organizer dashboard: the events I organise (Admin sees all).</summary>
public class ManageModel : PageModel
{
    private readonly AppDbContext _db;
    public ManageModel(AppDbContext db) => _db = db;

    public record Row(Event Event, int Registered, int Waitlisted, int Attended, int Pending, int OpenEnquiries);
    public List<Row> Rows { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string Filter { get; set; } = "upcoming";

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        var now = DateTime.Now;
        var q = _db.Events.Include(e => e.Category).AsQueryable();
        if (!User.IsAdmin()) q = q.Where(e => e.OrganizerId == uid);
        q = Filter switch
        {
            "past" => q.Where(e => e.EndDateTime < now),
            "cancelled" => q.Where(e => e.Status == EventStatus.Cancelled),
            "all" => q,
            _ => q.Where(e => e.EndDateTime >= now && e.Status == EventStatus.Scheduled)
        };

        Rows = await q.OrderBy(e => e.StartDateTime).Select(e => new Row(
            e,
            e.Registrations.Count(r => r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.Attended),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Waitlisted),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Attended),
            e.Registrations.Count(r => r.Status == RegistrationStatus.PendingPayment),
            e.Enquiries.Count(x => x.Status == EnquiryStatus.Open))).ToListAsync();
    }
}
