using System.Text;
using System.Text.Json;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Reports;

/// <summary>Attendance summary + popular events analytics (Staff: own events, Admin: all).</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }

    public record Row(int Id, string Title, string Category, DateTime Start, bool Cancelled, bool Past, int Capacity,
                      int Registered, int Attended, int Waitlisted, int Dropped, int Pending, decimal Revenue)
    {
        public int Seats => Registered + Attended + Pending;
        public int Absent => Past ? Registered : 0;
        public double FillRate => Capacity == 0 ? 0 : Seats * 100.0 / Capacity;
        public double? AttendanceRate => Past && (Attended + Registered) > 0 ? Attended * 100.0 / (Attended + Registered) : null;
    }

    public List<Row> Rows { get; set; } = new();
    public SelectList Categories { get; set; } = null!;
    public string PopularJson { get; set; } = "{}";
    public string CategoryJson { get; set; } = "{}";
    public string TrendJson { get; set; } = "{}";
    public int TotalRegistrations { get; set; }
    public double OverallAttendance { get; set; }
    public decimal NetRevenue { get; set; }

    private async Task BuildAsync()
    {
        From ??= DateTime.Today.AddMonths(-3);
        To ??= DateTime.Today.AddMonths(3);
        var to = To.Value.Date.AddDays(1);
        var uid = User.GetUserId();

        var q = _db.Events.Include(e => e.Category).Where(e => e.StartDateTime >= From && e.StartDateTime < to);
        if (!User.IsAdmin()) q = q.Where(e => e.OrganizerId == uid);
        if (CategoryId != null) q = q.Where(e => e.CategoryId == CategoryId);

        var now = DateTime.Now;
        Rows = await q.OrderBy(e => e.StartDateTime).Select(e => new Row(
            e.Id, e.Title, e.Category!.Name, e.StartDateTime, e.Status == EventStatus.Cancelled, e.EndDateTime < now, e.Capacity,
            e.Registrations.Count(r => r.Status == RegistrationStatus.Registered),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Attended),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Waitlisted),
            e.Registrations.Count(r => r.Status == RegistrationStatus.Cancelled),
            e.Registrations.Count(r => r.Status == RegistrationStatus.PendingPayment),
            e.Registrations.SelectMany(r => r.Invoices).Where(i => i.Status == InvoiceStatus.Paid).Sum(i => (decimal?)i.Amount) ?? 0
        )).ToListAsync();

        // Refunds reduce revenue
        var ids = Rows.Select(r => r.Id).ToList();
        var refunds = await _db.AdjustmentNotes.Where(n => ids.Contains(n.Invoice!.Registration!.EventId) && n.Invoice.Status == InvoiceStatus.Refunded)
                                               .GroupBy(n => n.Invoice!.Registration!.EventId)
                                               .Select(g => new { g.Key, Total = g.Sum(n => n.Amount) }).ToListAsync();
        var paidRefunded = await _db.Invoices.Where(i => ids.Contains(i.Registration!.EventId) && i.Status == InvoiceStatus.Refunded)
                                             .GroupBy(i => i.Registration!.EventId)
                                             .Select(g => new { g.Key, Total = g.Sum(i => i.Amount) }).ToListAsync();
        Rows = Rows.Select(r => r with
        {
            Revenue = r.Revenue + (paidRefunded.FirstOrDefault(x => x.Key == r.Id)?.Total ?? 0)
                                - (refunds.FirstOrDefault(x => x.Key == r.Id)?.Total ?? 0)
        }).ToList();

        TotalRegistrations = Rows.Sum(r => r.Seats + r.Waitlisted);
        var pastAtt = Rows.Where(r => r.Past && !r.Cancelled).Sum(r => r.Attended);
        var pastAll = Rows.Where(r => r.Past && !r.Cancelled).Sum(r => r.Attended + r.Registered);
        OverallAttendance = pastAll == 0 ? 0 : pastAtt * 100.0 / pastAll;
        NetRevenue = Rows.Sum(r => r.Revenue);

        var popular = Rows.Where(r => !r.Cancelled).OrderByDescending(r => r.Seats + r.Waitlisted).Take(8).ToList();
        PopularJson = JsonSerializer.Serialize(new
        {
            labels = popular.Select(r => r.Title.Length > 28 ? r.Title[..28] + "…" : r.Title),
            seats = popular.Select(r => r.Seats), waitlist = popular.Select(r => r.Waitlisted)
        });
        var cats = Rows.GroupBy(r => r.Category).Select(g => new { g.Key, Count = g.Sum(r => r.Seats) }).ToList();
        var colors = await _db.Categories.ToDictionaryAsync(c => c.Name, c => c.ColorHex);
        CategoryJson = JsonSerializer.Serialize(new
        {
            labels = cats.Select(c => c.Key), data = cats.Select(c => c.Count),
            colors = cats.Select(c => colors.GetValueOrDefault(c.Key, "#64748b"))
        });

        var regDates = await _db.Registrations.Where(r => ids.Contains(r.EventId))
                                              .Select(r => r.RegisteredAt).ToListAsync();
        var months = Enumerable.Range(0, 6).Select(i => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(i - 5)).ToList();
        TrendJson = JsonSerializer.Serialize(new
        {
            labels = months.Select(m => m.ToString("MMM yyyy")),
            data = months.Select(m => regDates.Count(d => d.Year == m.Year && d.Month == m.Month))
        });

        Categories = new SelectList(await _db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
    }

    public async Task OnGetAsync() => await BuildAsync();

    public async Task<IActionResult> OnGetExportAsync()
    {
        await BuildAsync();
        var sb = new StringBuilder();
        sb.AppendLine(Csv.Row("Event", "Category", "Date", "Status", "Capacity", "Seats taken", "Fill %", "Attended", "Absent",
                              "Attendance %", "Waitlisted", "Dropped", "Unpaid", "Net revenue (RM)"));
        foreach (var r in Rows)
            sb.AppendLine(Csv.Row(r.Title, r.Category, r.Start.ToString("yyyy-MM-dd HH:mm"),
                r.Cancelled ? "Cancelled" : r.Past ? "Completed" : "Upcoming", r.Capacity, r.Seats, r.FillRate.ToString("0.0"),
                r.Attended, r.Absent, r.AttendanceRate?.ToString("0.0") ?? "", r.Waitlisted, r.Dropped, r.Pending, r.Revenue.ToString("0.00")));
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(),
                    "text/csv", $"attendance-summary-{DateTime.Now:yyyyMMdd}.csv");
    }
}
