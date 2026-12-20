using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Registrations;

/// <summary>My registrations (add/drop) + full add/drop history for the logged-in user.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly RegistrationService _reg;
    public IndexModel(AppDbContext db, RegistrationService reg) { _db = db; _reg = reg; }

    public List<Registration> Upcoming { get; set; } = new();
    public List<Registration> Past { get; set; } = new();
    public List<Registration> Dropped { get; set; } = new();
    public List<RegistrationLog> History { get; set; } = new();
    public Dictionary<int, Invoice> OpenInvoices { get; set; } = new();

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        var now = DateTime.Now;
        var all = await _db.Registrations.Include(r => r.Event).ThenInclude(e => e!.Category)
            .Where(r => r.UserId == uid).OrderBy(r => r.Event!.StartDateTime).ToListAsync();

        Dropped = all.Where(r => r.Status == RegistrationStatus.Cancelled).ToList();
        Upcoming = all.Where(r => r.Status != RegistrationStatus.Cancelled && r.Event!.EndDateTime >= now).ToList();
        Past = all.Where(r => r.Status != RegistrationStatus.Cancelled && r.Event!.EndDateTime < now)
                  .OrderByDescending(r => r.Event!.StartDateTime).ToList();

        OpenInvoices = await _db.Invoices.Where(i => i.UserId == uid && i.Status == InvoiceStatus.Unpaid)
                                         .ToDictionaryAsync(i => i.RegistrationId);

        History = await _db.RegistrationLogs.Include(l => l.Registration).ThenInclude(r => r!.Event)
            .Where(l => l.Registration!.UserId == uid).OrderByDescending(l => l.Timestamp).Take(50).ToListAsync();
    }

    public async Task<IActionResult> OnPostCancelAsync(int registrationId)
    {
        var result = await _reg.CancelAsync(registrationId, User.GetUserId(), false);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToPage();
    }
}
