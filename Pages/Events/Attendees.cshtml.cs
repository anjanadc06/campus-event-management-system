using System.ComponentModel.DataAnnotations;
using System.Text;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Participant list, attendance marking, CSV export and announcements for one event.</summary>
public class AttendeesModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly RegistrationService _reg;
    private readonly NotificationService _notify;
    public AttendeesModel(AppDbContext db, RegistrationService reg, NotificationService notify)
    {
        _db = db; _reg = reg; _notify = notify;
    }

    public Event Event { get; set; } = null!;
    public List<Registration> Registrations { get; set; } = new();
    public Dictionary<int, InvoiceStatus> PaymentStatus { get; set; } = new();

    [BindProperty] public List<int> Attended { get; set; } = new();
    [BindProperty, StringLength(150)] public string? AnnouncementTitle { get; set; }
    [BindProperty, StringLength(1500)] public string? AnnouncementMessage { get; set; }

    private async Task<IActionResult?> LoadAsync(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();
        if (!User.IsAdmin() && ev.OrganizerId != User.GetUserId()) return Forbid();
        Event = ev;
        Registrations = await _db.Registrations.Include(r => r.User).Where(r => r.EventId == id)
            .OrderBy(r => r.Status).ThenBy(r => r.RegisteredAt).ToListAsync();
        PaymentStatus = await _db.Invoices.Where(i => i.Registration!.EventId == id)
            .GroupBy(i => i.RegistrationId)
            .Select(g => new { g.Key, Status = g.OrderByDescending(i => i.IssuedAt).First().Status })
            .ToDictionaryAsync(x => x.Key, x => x.Status);
        return null;
    }

    public async Task<IActionResult> OnGetAsync(int id) => await LoadAsync(id) ?? Page();

    public async Task<IActionResult> OnPostAttendanceAsync(int id)
    {
        var early = await LoadAsync(id);
        if (early != null) return early;
        if (Event.StartDateTime > DateTime.Now.AddHours(1))
        {
            TempData["Error"] = "Attendance can only be taken from 1 hour before the event starts.";
            return RedirectToPage(new { id });
        }
        var changed = await _reg.SaveAttendanceAsync(id, Attended, User.GetUserId());
        TempData["Success"] = $"Attendance saved ({changed} change(s)).";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostCancelRegistrationAsync(int id, int registrationId)
    {
        var early = await LoadAsync(id);
        if (early != null) return early;
        var result = await _reg.CancelAsync(registrationId, User.GetUserId(), true);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostAnnounceAsync(int id)
    {
        var early = await LoadAsync(id);
        if (early != null) return early;
        if (string.IsNullOrWhiteSpace(AnnouncementTitle) || string.IsNullOrWhiteSpace(AnnouncementMessage))
        {
            TempData["Error"] = "Please enter a title and a message.";
            return RedirectToPage(new { id });
        }
        var recipients = Registrations.Where(r => r.Status != RegistrationStatus.Cancelled).Select(r => r.User!).ToList();
        foreach (var u in recipients)
            await _notify.NotifyAsync(u, $"{Event.Title}: {AnnouncementTitle.Trim()}", AnnouncementMessage.Trim(), Event.Id);
        TempData["Success"] = $"Announcement sent to {recipients.Count} participant(s).";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnGetExportAsync(int id)
    {
        var early = await LoadAsync(id);
        if (early != null) return early;
        var sb = new StringBuilder();
        sb.AppendLine(Csv.Row("No", "Name", "Matric/Staff No", "Email", "Phone", "Department", "Status", "Payment", "Registered At", "Remarks"));
        int n = 1;
        foreach (var r in Registrations)
            sb.AppendLine(Csv.Row(n++, r.User!.FullName, r.User.MatricOrStaffNo, r.User.Email, r.User.ContactNumber,
                r.User.Department, Ui.Label(r.Status), PaymentStatus.TryGetValue(r.Id, out var p) ? p.ToString() : (Event.IsPaid ? "-" : "Free"),
                r.RegisteredAt.ToString("yyyy-MM-dd HH:mm"), r.Remarks));
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(),
                    "text/csv", $"attendees-event-{id}.csv");
    }
}
