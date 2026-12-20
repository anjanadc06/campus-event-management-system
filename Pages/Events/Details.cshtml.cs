using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Events;

public class DetailsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly RegistrationService _reg;
    private readonly NotificationService _notify;
    private readonly IWebHostEnvironment _env;

    public DetailsModel(AppDbContext db, RegistrationService reg, NotificationService notify, IWebHostEnvironment env)
    {
        _db = db; _reg = reg; _notify = notify; _env = env;
    }

    public Event Event { get; set; } = null!;
    public int SeatsTaken { get; set; }
    public int WaitlistCount { get; set; }
    public Registration? MyRegistration { get; set; }
    public Invoice? MyOpenInvoice { get; set; }
    public int? MyWaitlistPosition { get; set; }
    public List<EligibilityCheck> Checks { get; set; } = new();
    public double? AvgRating { get; set; }
    public int FeedbackCount { get; set; }
    public bool CanGiveFeedback { get; set; }
    public bool CanManage { get; set; }
    public List<Event> RecentlyViewed { get; set; } = new();

    [BindProperty, StringLength(500)] public string? Remarks { get; set; }
    [BindProperty] public EnquiryInput Enquiry { get; set; } = new();

    public class EnquiryInput
    {
        [Required, StringLength(150)] public string Subject { get; set; } = "";
        [Required, StringLength(2000)] public string Message { get; set; } = "";
    }

    private async Task<bool> LoadAsync(int id)
    {
        var ev = await _db.Events.Include(e => e.Category).Include(e => e.Organizer)
                                 .Include(e => e.Resources).Include(e => e.PrerequisiteEvent)
                                 .FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return false;
        Event = ev;
        SeatsTaken = await _reg.SeatsTakenAsync(id);
        WaitlistCount = await _db.Registrations.CountAsync(r => r.EventId == id && r.Status == RegistrationStatus.Waitlisted);
        FeedbackCount = await _db.Feedbacks.CountAsync(f => f.EventId == id);
        if (FeedbackCount > 0) AvgRating = await _db.Feedbacks.Where(f => f.EventId == id).AverageAsync(f => f.OverallRating);

        if (User.Identity?.IsAuthenticated == true)
        {
            var uid = User.GetUserId();
            CanManage = User.IsAdmin() || (User.IsOrganizer() && ev.OrganizerId == uid);
            MyRegistration = await _db.Registrations.FirstOrDefaultAsync(r => r.EventId == id && r.UserId == uid);
            if (MyRegistration?.Status == RegistrationStatus.Waitlisted)
                MyWaitlistPosition = await _reg.WaitlistPositionAsync(MyRegistration);
            if (MyRegistration?.Status == RegistrationStatus.PendingPayment)
                MyOpenInvoice = await _db.Invoices.FirstOrDefaultAsync(i => i.RegistrationId == MyRegistration.Id && i.Status == InvoiceStatus.Unpaid);
            if (MyRegistration == null || MyRegistration.Status == RegistrationStatus.Cancelled)
                Checks = await _reg.CheckEligibilityAsync(ev, uid);
            CanGiveFeedback = ev.IsPast && MyRegistration?.Status == RegistrationStatus.Attended
                              && !await _db.Feedbacks.AnyAsync(f => f.EventId == id && f.UserId == uid);
        }
        return true;
    }

    /// <summary>Remembers the last 5 events viewed in this session.</summary>
    private async Task TrackRecentlyViewedAsync(int id)
    {
        var ids = (HttpContext.Session.GetString(SessionKeys.RecentEvents) ?? "")
                  .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
        var others = ids.Where(x => x != id).Take(4).ToList();
        RecentlyViewed = await _db.Events.Where(e => others.Contains(e.Id)).ToListAsync();
        RecentlyViewed = others.Select(o => RecentlyViewed.FirstOrDefault(e => e.Id == o)).Where(e => e != null).ToList()!;
        HttpContext.Session.SetString(SessionKeys.RecentEvents, string.Join(",", new[] { id }.Concat(others)));
    }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!await LoadAsync(id)) return NotFound();
        await TrackRecentlyViewedAsync(id);
        return Page();
    }

    // ---------- REAL-TIME SEATS (polled by JavaScript every 10 seconds) ----------
    public async Task<IActionResult> OnGetSeatsAsync(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();
        var taken = await _reg.SeatsTakenAsync(id);
        var wait = await _db.Registrations.CountAsync(r => r.EventId == id && r.Status == RegistrationStatus.Waitlisted);
        return new JsonResult(new { capacity = ev.Capacity, taken, left = Math.Max(0, ev.Capacity - taken), waitlist = wait,
                                    updated = DateTime.Now.ToString("h:mm:ss tt") });
    }

    // ---------- REGISTER ----------
    public async Task<IActionResult> OnPostRegisterAsync(int id)
    {
        // Handler-level [Authorize] is not supported in Razor Pages, so check manually
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        var result = await _reg.RegisterAsync(id, User.GetUserId(), Remarks);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        if (result.Success && result.InvoiceId != null)
            return RedirectToPage("/Payments/Checkout", new { invoiceId = result.InvoiceId });
        return RedirectToPage(new { id });
    }

    // ---------- CANCEL (DROP) ----------
    public async Task<IActionResult> OnPostCancelAsync(int id, int registrationId)
    {
        // Handler-level [Authorize] is not supported in Razor Pages, so check manually
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        var result = await _reg.CancelAsync(registrationId, User.GetUserId(), false);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToPage(new { id });
    }

    // ---------- CONTACT ORGANIZER ----------
    public async Task<IActionResult> OnPostEnquiryAsync(int id)
    {
        // Handler-level [Authorize] is not supported in Razor Pages, so check manually
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        ModelState.Remove(nameof(Remarks));
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Please enter both a subject and a message.";
            return RedirectToPage(new { id });
        }
        var ev = await _db.Events.Include(e => e.Organizer).FirstOrDefaultAsync(e => e.Id == id);
        if (ev == null) return NotFound();

        _db.Enquiries.Add(new Models.Enquiry
        {
            EventId = id, UserId = User.GetUserId(), Subject = Enquiry.Subject.Trim(), Message = Enquiry.Message.Trim()
        });
        await _db.SaveChangesAsync();

        await _notify.NotifyAsync(ev.Organizer!, $"New enquiry: {ev.Title}",
            $"{User.Identity!.Name} asked: \"{Enquiry.Subject}\"\n{Enquiry.Message}\nReply from the Enquiries page.", ev.Id);

        TempData["Success"] = "Your enquiry was sent to the organizer. You'll be notified when they reply.";
        return RedirectToPage(new { id });
    }

    // ---------- ADD TO CALENDAR (.ics) ----------
    public async Task<IActionResult> OnGetIcsAsync(int id)
    {
        var ev = await _db.Events.FindAsync(id);
        if (ev == null) return NotFound();
        var bytes = System.Text.Encoding.UTF8.GetBytes(IcsHelper.Build(ev));
        return File(bytes, "text/calendar", $"event-{id}.ics");
    }

    // ---------- DOWNLOAD RESOURCE ----------
    public async Task<IActionResult> OnGetDownloadAsync(int id, int resourceId)
    {
        var res = await _db.EventResources.FirstOrDefaultAsync(r => r.Id == resourceId && r.EventId == id);
        if (res == null) return NotFound();
        var path = Path.Combine(_env.ContentRootPath, "App_Data", "uploads", res.StoredFileName);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, res.ContentType, res.OriginalFileName);
    }
}
