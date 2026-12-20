using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

/// <summary>Cancel an event: every participant is notified, paid fees are refunded with a credit note.</summary>
public class CancelModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    private readonly PaymentService _payments;
    public CancelModel(AppDbContext db, NotificationService notify, PaymentService payments)
    {
        _db = db; _notify = notify; _payments = payments;
    }

    public Event Event { get; set; } = null!;
    public int AffectedCount { get; set; }

    [BindProperty, Required, StringLength(500), Display(Name = "Reason for cancellation")]
    public string Reason { get; set; } = "";

    private async Task<IActionResult?> LoadAsync(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();
        if (!User.IsAdmin() && ev.OrganizerId != User.GetUserId()) return Forbid();
        if (ev.IsCancelled) { TempData["Error"] = "This event is already cancelled."; return RedirectToPage("/Events/Details", new { id }); }
        Event = ev;
        AffectedCount = await _db.Registrations.CountAsync(r => r.EventId == id && r.Status != RegistrationStatus.Cancelled);
        return null;
    }

    public async Task<IActionResult> OnGetAsync(int id) => await LoadAsync(id) ?? Page();

    public async Task<IActionResult> OnPostAsync(int id)
    {
        var early = await LoadAsync(id);
        if (early != null) return early;
        if (!ModelState.IsValid) return Page();

        Event.Status = EventStatus.Cancelled;
        Event.CancellationReason = Reason.Trim();
        Event.UpdatedAt = DateTime.Now;

        var regs = await _db.Registrations.Include(r => r.User)
            .Where(r => r.EventId == id && r.Status != RegistrationStatus.Cancelled).ToListAsync();
        foreach (var r in regs)
        {
            var old = r.Status;
            r.Status = RegistrationStatus.Cancelled;
            r.UpdatedAt = DateTime.Now;
            _db.RegistrationLogs.Add(new RegistrationLog
            {
                RegistrationId = r.Id, Action = "Cancelled", PerformedByUserId = User.GetUserId(),
                Details = $"Event cancelled by organizer (was {old})"
            });
        }
        await _db.SaveChangesAsync();

        foreach (var r in regs)
        {
            var billing = await _payments.HandleCancellationAsync(r, Event, r.User!, eventCancelledByOrganizer: true);
            await _notify.NotifyAsync(r.User!, $"EVENT CANCELLED: {Event.Title}",
                $"We're sorry - \"{Event.Title}\" scheduled for {Event.StartDateTime:dd MMM yyyy h:mm tt} has been cancelled.\n" +
                $"Reason: {Event.CancellationReason}" + (billing != null ? "\n" + billing : ""),
                Event.Id, "event.ics", IcsHelper.Build(Event));
        }

        TempData["Success"] = $"Event cancelled. {regs.Count} participant(s) were notified.";
        return RedirectToPage("/Events/Details", new { id });
    }
}
