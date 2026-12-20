using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using CampusEvents.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Pages.Payments;

/// <summary>DUMMY payment gateway page (sandbox) - no real money is charged.</summary>
public class CheckoutModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly PaymentService _payments;
    public CheckoutModel(AppDbContext db, PaymentService payments) { _db = db; _payments = payments; }

    public Invoice Invoice { get; set; } = null!;
    public string? Error { get; set; }

    [BindProperty] public string Method { get; set; } = "Card";
    [BindProperty] public string? CardNumber { get; set; }
    [BindProperty] public string? CardName { get; set; }
    [BindProperty] public string? Expiry { get; set; }
    [BindProperty] public string? Cvv { get; set; }
    [BindProperty] public string? Bank { get; set; }

    public static readonly string[] FpxBanks = { "Maybank2u", "CIMB Clicks", "Public Bank", "RHB Now", "Hong Leong Connect", "Bank Islam" };

    private async Task<bool> LoadAsync(int invoiceId)
    {
        var inv = await _db.Invoices.Include(i => i.Registration).ThenInclude(r => r!.Event)
            .Include(i => i.User).FirstOrDefaultAsync(i => i.Id == invoiceId && i.UserId == User.GetUserId());
        if (inv == null) return false;
        Invoice = inv;
        return true;
    }

    public async Task<IActionResult> OnGetAsync(int invoiceId)
    {
        if (!await LoadAsync(invoiceId)) return NotFound();
        if (Invoice.Status != InvoiceStatus.Unpaid)
        {
            TempData["Error"] = $"Invoice {Invoice.InvoiceNo} is {Invoice.Status.ToString().ToLower()}.";
            return RedirectToPage("/Payments/Index");
        }
        // Remember which invoice this checkout session is for
        HttpContext.Session.SetInt32(SessionKeys.CheckoutInvoice, invoiceId);
        CardName = Invoice.User!.FullName;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int invoiceId)
    {
        if (!await LoadAsync(invoiceId)) return NotFound();

        // Session check: the form must come from the checkout page opened in this session
        if (HttpContext.Session.GetInt32(SessionKeys.CheckoutInvoice) != invoiceId)
        {
            TempData["Error"] = "Your checkout session expired. Please start the payment again.";
            return RedirectToPage(new { invoiceId });
        }

        var result = await _payments.PayAsync(invoiceId, User.GetUserId(), Method, CardNumber, CardName, Expiry, Cvv, Bank);
        if (!result.Success)
        {
            Error = result.Message;
            return Page();
        }
        HttpContext.Session.Remove(SessionKeys.CheckoutInvoice);
        TempData["Success"] = result.Message;
        return RedirectToPage("/Payments/Document", new { type = "receipt", id = result.PaymentId });
    }
}
