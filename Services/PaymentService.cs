using CampusEvents.Data;
using CampusEvents.Helpers;
using CampusEvents.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Services;

/// <summary>
/// DUMMY payment gateway + billing. No real money moves.
///  - Invoice is issued when a user takes a seat at a paid event
///  - The gateway page posts card / FPX / e-wallet details here
///  - Success  -> Payment row + receipt, invoice Paid, seat confirmed
///  - Failure  -> Payment row with status Failed (shown in history)
///  - Cancellation -> Adjustment (credit) note: void or refund
///
/// Test cards:  4242 4242 4242 4242 = approved
///              4000 0000 0000 0002 = declined (insufficient funds)
/// </summary>
public class PaymentService
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notify;

    public PaymentService(AppDbContext db, NotificationService notify) { _db = db; _notify = notify; }

    public const string ApprovedTestCard = "4242424242424242";
    public const string DeclinedTestCard = "4000000000000002";

    // Refund policy: full refund if cancelled 3+ days before the event, otherwise 50%.
    public const int FullRefundDays = 3;

    private async Task<string> NextNumberAsync(string prefix)
    {
        int count = prefix switch
        {
            "INV" => await _db.Invoices.CountAsync(),
            "RCP" => await _db.Payments.CountAsync(),
            _ => await _db.AdjustmentNotes.CountAsync()
        };
        string no;
        do { no = $"{prefix}-{DateTime.Now:yyyy}-{++count:D5}"; }
        while (await ExistsAsync(prefix, no));
        return no;
    }

    private Task<bool> ExistsAsync(string prefix, string no) => prefix switch
    {
        "INV" => _db.Invoices.AnyAsync(i => i.InvoiceNo == no),
        "RCP" => _db.Payments.AnyAsync(p => p.ReceiptNo == no),
        _ => _db.AdjustmentNotes.AnyAsync(n => n.NoteNo == no)
    };

    public async Task<Invoice> CreateInvoiceAsync(Registration reg, decimal amount)
    {
        var inv = new Invoice
        {
            InvoiceNo = await NextNumberAsync("INV"), RegistrationId = reg.Id, UserId = reg.UserId,
            Amount = amount, DueDate = DateTime.Now.AddDays(2), Status = InvoiceStatus.Unpaid
        };
        _db.Invoices.Add(inv);
        _db.RegistrationLogs.Add(new RegistrationLog
        {
            RegistrationId = reg.Id, Action = "Invoiced", PerformedByUserId = reg.UserId,
            Details = $"Invoice {inv.InvoiceNo} issued for RM {amount:0.00}"
        });
        await _db.SaveChangesAsync();
        return inv;
    }

    public record PaymentResult(bool Success, string Message, int? PaymentId = null);

    public async Task<PaymentResult> PayAsync(int invoiceId, int userId, string method, string? cardNumber,
                                              string? cardName, string? expiry, string? cvv, string? bank)
    {
        var inv = await _db.Invoices.Include(i => i.Registration).ThenInclude(r => r!.Event)
                                    .Include(i => i.User)
                                    .FirstOrDefaultAsync(i => i.Id == invoiceId && i.UserId == userId);
        if (inv == null) return new(false, "Invoice not found.");
        if (inv.Status != InvoiceStatus.Unpaid) return new(false, $"This invoice is already {inv.Status.ToString().ToLower()}.");

        // ---- simulate the bank / gateway response ----
        bool approved; string gatewayMsg; string? last4 = null;
        switch (method)
        {
            case "Card":
                var digits = new string((cardNumber ?? "").Where(char.IsDigit).ToArray());
                if (digits.Length < 13 || !LuhnValid(digits)) return new(false, "Invalid card number.");
                if (string.IsNullOrWhiteSpace(cardName)) return new(false, "Name on card is required.");
                if (!ExpiryValid(expiry)) return new(false, "Card expiry date is invalid or in the past (use MM/YY).");
                if (cvv == null || cvv.Length is < 3 or > 4 || !cvv.All(char.IsDigit)) return new(false, "Invalid CVV.");
                last4 = digits[^4..];
                approved = digits != DeclinedTestCard;
                gatewayMsg = approved ? "Approved (sandbox)" : "Declined: insufficient funds (sandbox)";
                break;
            case "FPX Online Banking":
                if (string.IsNullOrWhiteSpace(bank)) return new(false, "Please choose your bank.");
                approved = true; gatewayMsg = $"Approved via {bank} (sandbox)";
                break;
            case "E-Wallet":
                approved = true; gatewayMsg = "Approved via e-wallet (sandbox)";
                break;
            default:
                return new(false, "Unknown payment method.");
        }

        var payment = new Payment
        {
            InvoiceId = inv.Id, ReceiptNo = await NextNumberAsync("RCP"),
            TransactionRef = "TXN" + DateTime.Now.ToString("yyyyMMddHHmmss") + Random.Shared.Next(100, 999),
            Amount = inv.Amount, Method = method, CardLast4 = last4,
            Status = approved ? PaymentStatus.Success : PaymentStatus.Failed, GatewayMessage = gatewayMsg
        };
        _db.Payments.Add(payment);

        var reg = inv.Registration!;
        var ev = reg.Event!;
        if (approved)
        {
            inv.Status = InvoiceStatus.Paid;
            if (reg.Status == RegistrationStatus.PendingPayment) reg.Status = RegistrationStatus.Registered;
            reg.UpdatedAt = DateTime.Now;
        }
        _db.RegistrationLogs.Add(new RegistrationLog
        {
            RegistrationId = reg.Id, PerformedByUserId = userId,
            Action = approved ? "Paid" : "Payment failed",
            Details = $"{method} RM {inv.Amount:0.00} - {gatewayMsg}"
        });
        await _db.SaveChangesAsync();

        if (!approved) return new(false, "Payment was declined by the bank. Please try another card or method.", payment.Id);

        await _notify.NotifyAsync(inv.User!, $"Payment received - Seat confirmed: {ev.Title}",
            $"We received RM {inv.Amount:0.00} for invoice {inv.InvoiceNo}.\nReceipt no: {payment.ReceiptNo}\n" +
            $"Your seat for \"{ev.Title}\" on {ev.StartDateTime:dddd, dd MMM yyyy h:mm tt} at {ev.Venue} is confirmed.",
            ev.Id, "event.ics", IcsHelper.Build(ev));

        return new(true, "Payment successful! Your seat is confirmed.", payment.Id);
    }

    /// <summary>Called when a registration is cancelled: voids unpaid invoices or refunds paid ones.</summary>
    public async Task<string?> HandleCancellationAsync(Registration reg, Event ev, User user, bool eventCancelledByOrganizer = false)
    {
        var inv = await _db.Invoices.Where(i => i.RegistrationId == reg.Id &&
                        (i.Status == InvoiceStatus.Unpaid || i.Status == InvoiceStatus.Paid))
                        .OrderByDescending(i => i.IssuedAt).FirstOrDefaultAsync();
        if (inv == null) return null;

        var note = new AdjustmentNote { InvoiceId = inv.Id, NoteNo = await NextNumberAsync("CN"), NoteType = "Credit" };
        string msg;
        if (inv.Status == InvoiceStatus.Unpaid)
        {
            inv.Status = InvoiceStatus.Cancelled;
            note.Amount = inv.Amount;
            note.Reason = "Invoice voided - registration cancelled before payment";
            note.RefundStatus = "Not applicable (unpaid)";
            msg = $"Invoice {inv.InvoiceNo} has been voided.";
        }
        else
        {
            var fullRefund = eventCancelledByOrganizer || (ev.StartDateTime - DateTime.Now).TotalDays >= FullRefundDays;
            note.Amount = fullRefund ? inv.Amount : Math.Round(inv.Amount / 2, 2);
            note.Reason = eventCancelledByOrganizer ? "Full refund - event cancelled by organizer"
                : fullRefund
                ? $"Full refund - cancelled {FullRefundDays}+ days before the event"
                : $"50% refund - cancelled less than {FullRefundDays} days before the event";
            note.RefundStatus = string.IsNullOrWhiteSpace(user.BankAccountNumber)
                ? "Pending - add bank details in your profile"
                : $"Processed to {user.BankName} ****{user.BankAccountNumber[^4..]}";
            inv.Status = InvoiceStatus.Refunded;
            msg = $"Credit note {note.NoteNo}: RM {note.Amount:0.00} refund ({note.RefundStatus}).";
        }
        _db.AdjustmentNotes.Add(note);
        _db.RegistrationLogs.Add(new RegistrationLog
        {
            RegistrationId = reg.Id, Action = "Adjustment", Details = $"{note.NoteNo}: {note.Reason} (RM {note.Amount:0.00})"
        });
        await _db.SaveChangesAsync();
        return msg;
    }

    // Luhn checksum - the standard check digit test used by all bank cards
    public static bool LuhnValid(string digits)
    {
        int sum = 0; bool dbl = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int d = digits[i] - '0';
            if (dbl) { d *= 2; if (d > 9) d -= 9; }
            sum += d; dbl = !dbl;
        }
        return sum % 10 == 0;
    }

    private static bool ExpiryValid(string? mmyy)
    {
        if (string.IsNullOrWhiteSpace(mmyy)) return false;
        var parts = mmyy.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var m) || !int.TryParse(parts[1], out var y)) return false;
        if (m is < 1 or > 12) return false;
        var lastDay = new DateTime(2000 + y, m, 1).AddMonths(1).AddDays(-1);
        return lastDay >= DateTime.Today;
    }
}
