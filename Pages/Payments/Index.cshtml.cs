using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Payments;

/// <summary>Payment history: invoices, payments/receipts and adjustment notes for the logged-in user.</summary>
public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public List<Invoice> Invoices { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    public List<AdjustmentNote> Notes { get; set; } = new();
    public decimal TotalPaid { get; set; }
    public decimal TotalRefunded { get; set; }
    public decimal Outstanding { get; set; }

    public async Task OnGetAsync()
    {
        var uid = User.GetUserId();
        Invoices = await _db.Invoices.Include(i => i.Registration).ThenInclude(r => r!.Event)
            .Where(i => i.UserId == uid).OrderByDescending(i => i.IssuedAt).ToListAsync();
        Payments = await _db.Payments.Include(p => p.Invoice).ThenInclude(i => i!.Registration).ThenInclude(r => r!.Event)
            .Where(p => p.Invoice!.UserId == uid).OrderByDescending(p => p.PaidAt).ToListAsync();
        Notes = await _db.AdjustmentNotes.Include(n => n.Invoice)
            .Where(n => n.Invoice!.UserId == uid).OrderByDescending(n => n.CreatedAt).ToListAsync();

        TotalPaid = Payments.Where(p => p.Status == PaymentStatus.Success).Sum(p => p.Amount);
        TotalRefunded = Notes.Where(n => n.Invoice!.Status == InvoiceStatus.Refunded).Sum(n => n.Amount);
        Outstanding = Invoices.Where(i => i.Status == InvoiceStatus.Unpaid).Sum(i => i.Amount);
    }
}
