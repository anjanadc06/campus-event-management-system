using System.ComponentModel.DataAnnotations;
using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Enquiries;

/// <summary>My enquiries (sent) and, for organizers/admin, the inbox to reply to.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;
    public IndexModel(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    public List<Enquiry> Sent { get; set; } = new();
    public List<Enquiry> Inbox { get; set; } = new();
    [BindProperty(SupportsGet = true)] public string? Tab { get; set; }

    [BindProperty, Required, StringLength(2000)] public string Reply { get; set; } = "";

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        Sent = await _db.Enquiries.Include(q => q.Event).Where(q => q.UserId == uid)
                                  .OrderByDescending(q => q.CreatedAt).ToListAsync();
        if (User.IsOrganizer())
        {
            var q = _db.Enquiries.Include(x => x.Event).Include(x => x.User).AsQueryable();
            // Admin sees everything incl. general "Contact Us" messages; staff see enquiries on their events
            q = User.IsAdmin() ? q : q.Where(x => x.Event != null && x.Event.OrganizerId == uid);
            Inbox = await q.OrderByDescending(x => x.Status).ThenByDescending(x => x.CreatedAt).ToListAsync();
            if (string.IsNullOrEmpty(Tab)) Tab = "inbox";
        }
        if (string.IsNullOrEmpty(Tab)) Tab = "sent";
    }

    public async Task<IActionResult> OnPostReplyAsync(int enquiryId)
    {
        if (!User.IsOrganizer()) return Forbid();
        var enq = await _db.Enquiries.Include(x => x.Event).Include(x => x.User).FirstOrDefaultAsync(x => x.Id == enquiryId);
        if (enq == null) return NotFound();
        if (!User.IsAdmin() && enq.Event?.OrganizerId != User.GetUserId()) return Forbid();
        if (!ModelState.IsValid) { TempData["Error"] = "Reply cannot be empty."; return RedirectToPage(new { tab = "inbox" }); }

        enq.Reply = Reply.Trim();
        enq.Status = EnquiryStatus.Answered;
        enq.RepliedAt = DateTime.Now;
        await _db.SaveChangesAsync();

        await _notify.NotifyAsync(enq.User!, $"Reply to your enquiry: {enq.Subject}",
            $"Your question: {enq.Message}\n\nReply from {User.Identity!.Name}:\n{enq.Reply}", enq.EventId);
        TempData["Success"] = "Reply sent. The participant has been notified.";
        return RedirectToPage(new { tab = "inbox" });
    }
}
