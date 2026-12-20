using System.Data;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

public record ServiceResult(bool Success, string Message, int? InvoiceId = null);

/// <summary>One validation rule shown on the event page (green tick / red cross).</summary>
public record EligibilityCheck(string Rule, bool Passed, string Detail);

/// <summary>
/// All business rules for event registration (enrolment) and add/drop:
///  - validation: registration window, eligibility (faculty), PREREQUISITE event,
///    TIMETABLE CLASH with the user's other events, SEAT AVAILABILITY
///  - full events -> waitlist with automatic promotion when a seat is released
///  - paid events -> invoice + payment gateway; cancellation -> credit note
///  - every change is written to RegistrationLogs (add/drop history)
///  - a notification (in-app + e-mail + SMS) is sent for every change
/// </summary>
public class RegistrationService
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    private readonly PaymentService _payments;

    public RegistrationService(AppDbContext db, NotificationService notify, PaymentService payments)
    {
        _db = db; _notify = notify; _payments = payments;
    }

    /// <summary>Statuses that occupy a seat.</summary>
    public static readonly RegistrationStatus[] SeatStatuses =
        { RegistrationStatus.Registered, RegistrationStatus.Attended, RegistrationStatus.PendingPayment };

    public Task<int> SeatsTakenAsync(int eventId) =>
        _db.Registrations.CountAsync(r => r.EventId == eventId && (r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.Attended || r.Status == RegistrationStatus.PendingPayment));

    // ------------------------------------------------------------------ VALIDATION
    public async Task<List<EligibilityCheck>> CheckEligibilityAsync(Event ev, int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        var checks = new List<EligibilityCheck>();

        checks.Add(ev.RegistrationOpen
            ? new("Registration window", true, ev.RegistrationDeadline != null ? $"Open until {ev.RegistrationDeadline:dd MMM yyyy h:mm tt}" : "Open")
            : new("Registration window", false, ev.IsCancelled ? "Event cancelled" : "Registration is closed"));

        if (!string.IsNullOrEmpty(ev.EligibleDepartment))
        {
            var ok = string.Equals(user?.Department, ev.EligibleDepartment, StringComparison.OrdinalIgnoreCase);
            checks.Add(new("Eligibility", ok, ok ? $"You are in {ev.EligibleDepartment}" : $"Only open to {ev.EligibleDepartment}"));
        }

        if (ev.PrerequisiteEventId != null)
        {
            var pre = await _db.Events.FindAsync(ev.PrerequisiteEventId);
            var attended = await _db.Registrations.AnyAsync(r => r.EventId == ev.PrerequisiteEventId &&
                                r.UserId == userId && r.Status == RegistrationStatus.Attended);
            checks.Add(new("Prerequisite", attended, attended
                ? $"Completed \"{pre?.Title}\""
                : $"You must first attend \"{pre?.Title}\""));
        }

        // Timetable clash: overlapping events the user already holds a seat for
        var clashes = await _db.Registrations.Include(r => r.Event)
            .Where(r => r.UserId == userId && r.EventId != ev.Id && (r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.Attended || r.Status == RegistrationStatus.PendingPayment)
                     && r.Event!.Status == EventStatus.Scheduled
                     && r.Event.StartDateTime < ev.EndDateTime && r.Event.EndDateTime > ev.StartDateTime)
            .Select(r => r.Event!.Title).ToListAsync();
        checks.Add(clashes.Count == 0
            ? new("Timetable clash", true, "No clash with your registered events")
            : new("Timetable clash", false, "Clashes with: " + string.Join(", ", clashes)));

        var taken = await SeatsTakenAsync(ev.Id);
        var left = ev.Capacity - taken;
        // A full event is not a hard failure - the user can join the waitlist
        checks.Add(new("Seat availability", left > 0, left > 0 ? $"{left} of {ev.Capacity} seats left" : "Event full - you will join the waitlist"));

        return checks;
    }

    // ------------------------------------------------------------------ REGISTER (ADD)
    public async Task<ServiceResult> RegisterAsync(int eventId, int userId, string? remarks)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId);
        var user = await _db.Users.FindAsync(userId);
        if (ev == null || user == null) return new(false, "Event not found.");

        var failed = (await CheckEligibilityAsync(ev, userId)).Where(c => !c.Passed && c.Rule != "Seat availability").ToList();
        if (failed.Any())
            return new(false, "Registration not allowed: " + string.Join("; ", failed.Select(f => $"{f.Rule} - {f.Detail}")));

        Registration reg;
        RegistrationStatus status;
        bool reused;

        // Serializable transaction: two users cannot grab the last seat at the same time
        await using (var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            var existing = await _db.Registrations.FirstOrDefaultAsync(r => r.EventId == eventId && r.UserId == userId);
            if (existing != null && existing.Status != RegistrationStatus.Cancelled)
                return new(false, $"You already have a registration for this event (status: {existing.Status}).");

            var taken = await SeatsTakenAsync(eventId);
            status = taken >= ev.Capacity ? RegistrationStatus.Waitlisted
                   : ev.IsPaid ? RegistrationStatus.PendingPayment : RegistrationStatus.Registered;

            reused = existing != null;
            if (existing != null)      // re-registering after a drop re-uses the same row (keeps history)
            {
                reg = existing;
                reg.Status = status;
                reg.Remarks = remarks;
                reg.RegisteredAt = DateTime.Now;
                reg.UpdatedAt = DateTime.Now;
            }
            else
            {
                reg = new Registration { EventId = eventId, UserId = userId, Status = status, Remarks = remarks };
                _db.Registrations.Add(reg);
            }
            await _db.SaveChangesAsync();

            _db.RegistrationLogs.Add(new RegistrationLog
            {
                RegistrationId = reg.Id, PerformedByUserId = userId,
                Action = reused ? "Re-registered" : (status == RegistrationStatus.Waitlisted ? "Waitlisted" : "Registered"),
                Details = status switch
                {
                    RegistrationStatus.Waitlisted => "Event full - added to waitlist",
                    RegistrationStatus.PendingPayment => $"Seat held ({taken + 1}/{ev.Capacity}) - awaiting payment",
                    _ => $"Seat confirmed ({taken + 1}/{ev.Capacity})"
                }
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        switch (status)
        {
            case RegistrationStatus.PendingPayment:
                var inv = await _payments.CreateInvoiceAsync(reg, ev.Fee);
                await _notify.NotifyAsync(user, $"Invoice {inv.InvoiceNo}: {ev.Title}",
                    $"A seat for \"{ev.Title}\" is being held for you. Please pay RM {ev.Fee:0.00} by {inv.DueDate:dd MMM yyyy h:mm tt} to confirm it.", ev.Id);
                return new(true, $"Seat held! Please complete payment of RM {ev.Fee:0.00} to confirm.", inv.Id);

            case RegistrationStatus.Registered:
                await _notify.NotifyAsync(user, $"Registration confirmed: {ev.Title}",
                    $"Your seat for \"{ev.Title}\" is confirmed.\nDate: {ev.StartDateTime:dddd, dd MMM yyyy h:mm tt}\nVenue: {ev.Venue}\n" +
                    "A calendar file is attached so you can add it to your calendar.",
                    ev.Id, "event.ics", IcsHelper.Build(ev));
                return new(true, "You are registered! A confirmation has been sent to you.");

            default:
                var position = await WaitlistPositionAsync(reg);
                await _notify.NotifyAsync(user, $"Added to waitlist: {ev.Title}",
                    $"\"{ev.Title}\" is currently full. You are #{position} on the waitlist. " +
                    "You will be moved up automatically and notified if a seat becomes available.", ev.Id);
                return new(true, $"The event is full. You have been added to the waitlist (position #{position}).");
        }
    }

    public Task<int> WaitlistPositionAsync(Registration reg) =>
        _db.Registrations.CountAsync(r => r.EventId == reg.EventId && r.Status == RegistrationStatus.Waitlisted
                                          && r.RegisteredAt <= reg.RegisteredAt);

    // ------------------------------------------------------------------ CANCEL (DROP)
    public async Task<ServiceResult> CancelAsync(int registrationId, int actingUserId, bool actingIsOrganizer)
    {
        var reg = await _db.Registrations.Include(r => r.Event).Include(r => r.User)
                                         .FirstOrDefaultAsync(r => r.Id == registrationId);
        if (reg == null) return new(false, "Registration not found.");
        if (reg.UserId != actingUserId && !actingIsOrganizer) return new(false, "You cannot cancel this registration.");
        if (reg.Status is RegistrationStatus.Cancelled or RegistrationStatus.Attended)
            return new(false, $"A registration that is {reg.Status.ToString().ToLower()} cannot be cancelled.");
        if (reg.Event!.StartDateTime <= DateTime.Now) return new(false, "The event has already started.");

        var oldStatus = reg.Status;
        reg.Status = RegistrationStatus.Cancelled;
        reg.UpdatedAt = DateTime.Now;
        _db.RegistrationLogs.Add(new RegistrationLog
        {
            RegistrationId = reg.Id, Action = "Cancelled", PerformedByUserId = actingUserId,
            Details = $"Status {oldStatus} -> Cancelled" + (reg.UserId != actingUserId ? " (by organizer)" : " (dropped by user)")
        });
        await _db.SaveChangesAsync();

        var billing = await _payments.HandleCancellationAsync(reg, reg.Event, reg.User!);

        await _notify.NotifyAsync(reg.User!, $"Registration cancelled: {reg.Event.Title}",
            $"Your registration for \"{reg.Event.Title}\" on {reg.Event.StartDateTime:dd MMM yyyy} has been cancelled." +
            (billing != null ? "\n" + billing : ""), reg.EventId);

        // A seat was released -> promote the first person on the waitlist
        if (oldStatus is RegistrationStatus.Registered or RegistrationStatus.PendingPayment)
            await PromoteFromWaitlistAsync(reg.Event);

        return new(true, "Your registration has been cancelled." + (billing != null ? " " + billing : ""));
    }

    public async Task PromoteFromWaitlistAsync(Event ev)
    {
        var taken = await SeatsTakenAsync(ev.Id);
        while (taken < ev.Capacity)
        {
            var next = await _db.Registrations.Include(r => r.User)
                .Where(r => r.EventId == ev.Id && r.Status == RegistrationStatus.Waitlisted)
                .OrderBy(r => r.RegisteredAt).FirstOrDefaultAsync();
            if (next == null) break;

            next.Status = ev.IsPaid ? RegistrationStatus.PendingPayment : RegistrationStatus.Registered;
            next.UpdatedAt = DateTime.Now;
            _db.RegistrationLogs.Add(new RegistrationLog
            {
                RegistrationId = next.Id, Action = "Promoted",
                Details = $"Seat became available - moved from waitlist to {next.Status}"
            });
            await _db.SaveChangesAsync();
            taken++;

            if (ev.IsPaid)
            {
                var inv = await _payments.CreateInvoiceAsync(next, ev.Fee);
                await _notify.NotifyAsync(next.User!, $"Seat available: {ev.Title}",
                    $"A seat became available for \"{ev.Title}\". Please pay invoice {inv.InvoiceNo} (RM {ev.Fee:0.00}) " +
                    $"by {inv.DueDate:dd MMM yyyy} to confirm it.", ev.Id);
            }
            else
            {
                await _notify.NotifyAsync(next.User!, $"Good news! Seat confirmed: {ev.Title}",
                    $"A seat became available and your registration for \"{ev.Title}\" is now CONFIRMED.\n" +
                    $"Date: {ev.StartDateTime:dddd, dd MMM yyyy h:mm tt}\nVenue: {ev.Venue}",
                    ev.Id, "event.ics", IcsHelper.Build(ev));
            }
        }
    }

    // ------------------------------------------------------------------ UPDATE
    public async Task<ServiceResult> UpdateAsync(int registrationId, int userId, string? newRemarks, string? newContact)
    {
        var reg = await _db.Registrations.Include(r => r.Event).Include(r => r.User)
                                         .FirstOrDefaultAsync(r => r.Id == registrationId && r.UserId == userId);
        if (reg == null) return new(false, "Registration not found.");
        if (reg.Status is RegistrationStatus.Cancelled or RegistrationStatus.Attended)
            return new(false, "This registration can no longer be changed.");
        if (reg.Event!.StartDateTime <= DateTime.Now) return new(false, "The event has already started.");

        var changes = new List<string>();
        newRemarks = string.IsNullOrWhiteSpace(newRemarks) ? null : newRemarks.Trim();
        if (newRemarks != reg.Remarks)
        {
            changes.Add($"Remarks: \"{reg.Remarks ?? "-"}\" -> \"{newRemarks ?? "-"}\"");
            reg.Remarks = newRemarks;
        }
        newContact = string.IsNullOrWhiteSpace(newContact) ? null : newContact.Trim();
        if (newContact != reg.User!.ContactNumber)
        {
            changes.Add($"Contact number: \"{reg.User.ContactNumber ?? "-"}\" -> \"{newContact ?? "-"}\"");
            reg.User.ContactNumber = newContact;
        }

        if (changes.Count == 0) return new(false, "No changes were made.");

        reg.UpdatedAt = DateTime.Now;
        _db.RegistrationLogs.Add(new RegistrationLog
        {
            RegistrationId = reg.Id, Action = "Updated", Details = string.Join("; ", changes), PerformedByUserId = userId
        });
        await _db.SaveChangesAsync();

        await _notify.NotifyAsync(reg.User, $"Registration updated: {reg.Event.Title}",
            "Your registration details were updated:\n" + string.Join("\n", changes), reg.EventId);
        return new(true, "Registration updated.");
    }

    // ------------------------------------------------------------------ ATTENDANCE
    public async Task<int> SaveAttendanceAsync(int eventId, ICollection<int> attendedRegistrationIds, int organizerId)
    {
        var regs = await _db.Registrations.Where(r => r.EventId == eventId &&
            (r.Status == RegistrationStatus.Registered || r.Status == RegistrationStatus.Attended)).ToListAsync();
        int changed = 0;
        foreach (var r in regs)
        {
            var shouldAttend = attendedRegistrationIds.Contains(r.Id);
            var newStatus = shouldAttend ? RegistrationStatus.Attended : RegistrationStatus.Registered;
            if (r.Status == newStatus) continue;
            r.Status = newStatus;
            r.UpdatedAt = DateTime.Now;
            _db.RegistrationLogs.Add(new RegistrationLog
            {
                RegistrationId = r.Id, PerformedByUserId = organizerId,
                Action = shouldAttend ? "Attended" : "Attendance removed",
                Details = shouldAttend ? "Marked present by organizer" : "Attendance mark removed by organizer"
            });
            changed++;
        }
        await _db.SaveChangesAsync();
        return changed;
    }
}
