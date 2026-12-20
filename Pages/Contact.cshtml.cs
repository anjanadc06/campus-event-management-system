using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages;

/// <summary>"Contact Us" form. Enquiries about a specific event go to its organizer, general ones to the admins.</summary>
public class ContactModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public ContactModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    [BindProperty] public InputModel Input { get; set; } = new();
    public SelectList EventOptions { get; set; } = null!;

    public class InputModel
    {
        [Display(Name = "Related event")] public int? EventId { get; set; }
        [Required, StringLength(150)] public string Subject { get; set; } = "";
        [Required, StringLength(2000)] public string Message { get; set; } = "";
    }

    private async Task LoadAsync() =>
        EventOptions = new SelectList(await _db.Events.Where(e => e.EndDateTime >= DateTime.Now.AddDays(-30))
            .OrderBy(e => e.StartDateTime).ToListAsync(), "Id", "Title");

    public async Task OnGetAsync(int? eventId)
    {
        Input.EventId = eventId;
        await LoadAsync();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        if (!ModelState.IsValid) { await LoadAsync(); return Page(); }

        var enq = new Enquiry { EventId = Input.EventId, UserId = User.GetUserId(), Subject = Input.Subject.Trim(), Message = Input.Message.Trim() };
        _db.Enquiries.Add(enq);
        await _db.SaveChangesAsync();

        // Route to the organizer of the event, or to every admin for general enquiries
        List<User> recipients;
        if (Input.EventId != null)
        {
            var ev = await _db.Events.Include(e => e.Organizer).FirstAsync(e => e.Id == Input.EventId);
            recipients = new() { ev.Organizer! };
        }
        else recipients = await _db.Users.Where(u => u.Role == UserRole.Admin && u.IsActive).ToListAsync();

        foreach (var r in recipients)
            await _notify.NotifyAsync(r, $"New enquiry: {enq.Subject}", $"From {User.Identity!.Name}:\n{enq.Message}", enq.EventId);

        TempData["Success"] = "Thank you! Your enquiry has been sent. You'll be notified when we reply.";
        return RedirectToPage("/Enquiries/Index", new { tab = "sent" });
    }
}
