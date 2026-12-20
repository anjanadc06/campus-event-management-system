using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Payments;

/// <summary>Printable invoice, official receipt or adjustment (credit) note.</summary>
public class DocumentModel : PageModel
{
    private readonly AppDbContext _db;
    public DocumentModel(AppDbContext db) => _db = db;

    public string Type { get; set; } = "invoice";
    public Invoice Invoice { get; set; } = null!;
    public Payment? Payment { get; set; }
    public AdjustmentNote? Note { get; set; }

    public async Task<IActionResult> OnGetAsync(string type, int id)
    {
        Type = type.ToLower();
        int invoiceId;
        switch (Type)
        {
            case "receipt":
                Payment = await _db.Payments.FirstOrDefaultAsync(p => p.Id == id && p.Status == PaymentStatus.Success);
                if (Payment == null) return NotFound();
                invoiceId = Payment.InvoiceId;
                break;
            case "note":
                Note = await _db.AdjustmentNotes.FindAsync(id);
                if (Note == null) return NotFound();
                invoiceId = Note.InvoiceId;
                break;
            case "invoice":
                invoiceId = id;
                break;
            default:
                return NotFound();
        }

        var inv = await _db.Invoices.Include(i => i.User).Include(i => i.Payments).Include(i => i.AdjustmentNotes)
            .Include(i => i.Registration).ThenInclude(r => r!.Event).ThenInclude(e => e!.Organizer)
            .FirstOrDefaultAsync(i => i.Id == invoiceId);
        if (inv == null) return NotFound();

        // Only the owner, the event organizer or an admin may see the document
        var uid = User.GetUserId();
        if (inv.UserId != uid && !User.IsAdmin() && inv.Registration!.Event!.OrganizerId != uid) return Forbid();

        Invoice = inv;
        return Page();
    }
}
