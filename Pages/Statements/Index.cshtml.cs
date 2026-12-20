using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Statements;

/// <summary>Student statement: participation record + registration summary + financial summary.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }

    public User Student { get; set; } = null!;
    public List<Registration> Registrations { get; set; } = new();
    public Dictionary<RegistrationStatus, int> Summary { get; set; } = new();
    public int Absent { get; set; }
    public double AttendanceRate { get; set; }
    public List<(string Category, int Count)> ByCategory { get; set; } = new();
    public decimal Invoiced { get; set; }
    public decimal Paid { get; set; }
    public decimal Credited { get; set; }
    public decimal Outstanding { get; set; }
    public List<Invoice> Invoices { get; set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var uid = User.GetUserId();
        var user = await _db.Users.FindAsync(uid);
        if (user == null) return RedirectToPage("/Account/Login");
        Student = user;

        From ??= DateTime.Today.AddMonths(-6);
        To ??= DateTime.Today.AddMonths(6);
        var to = To.Value.Date.AddDays(1);

        Registrations = await _db.Registrations.Include(r => r.Event).ThenInclude(e => e!.Category)
            .Where(r => r.UserId == uid && r.Event!.StartDateTime >= From && r.Event.StartDateTime < to)
            .OrderBy(r => r.Event!.StartDateTime).ToListAsync();

        Summary = Enum.GetValues<RegistrationStatus>().ToDictionary(s => s, s => Registrations.Count(r => r.Status == s));
        var now = DateTime.Now;
        Absent = Registrations.Count(r => r.Status == RegistrationStatus.Registered && r.Event!.EndDateTime < now);
        var finished = Summary[RegistrationStatus.Attended] + Absent;
        AttendanceRate = finished == 0 ? 0 : Summary[RegistrationStatus.Attended] * 100.0 / finished;
        ByCategory = Registrations.Where(r => r.Status != RegistrationStatus.Cancelled)
            .GroupBy(r => r.Event!.Category!.Name).Select(g => (g.Key, g.Count())).OrderByDescending(x => x.Item2).ToList();

        Invoices = await _db.Invoices.Include(i => i.Payments).Include(i => i.AdjustmentNotes)
            .Include(i => i.Registration).ThenInclude(r => r!.Event)
            .Where(i => i.UserId == uid && i.IssuedAt >= From && i.IssuedAt < to).OrderBy(i => i.IssuedAt).ToListAsync();
        Invoiced = Invoices.Sum(i => i.Amount);
        Paid = Invoices.SelectMany(i => i.Payments).Where(p => p.Status == PaymentStatus.Success).Sum(p => p.Amount);
        Credited = Invoices.SelectMany(i => i.AdjustmentNotes).Where(n => n.Invoice!.Status == InvoiceStatus.Refunded).Sum(n => n.Amount);
        Outstanding = Invoices.Where(i => i.Status == InvoiceStatus.Unpaid).Sum(i => i.Amount);
        return Page();
    }
}
